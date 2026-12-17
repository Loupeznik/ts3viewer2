using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using DZarsky.TS3Viewer2.Api.Common;
using DZarsky.TS3Viewer2.Api.Infrastructure.Middleware;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security.Configuration;
using DZarsky.TS3Viewer2.Core.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Core.Users.Services;
using DZarsky.TS3Viewer2.Data.Infrastructure;
using DZarsky.TS3Viewer2.Data.Infrastructure.Extensions;
using DZarsky.TS3Viewer2.Domain.Infrastructure.Configuration;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using DZarsky.TS3Viewer2.Domain.Users.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
const string allowedOriginsPolicy = "_allowedOriginsPolicy";

var sentryConfig = builder.Configuration.GetSection("Sentry").Get<SentryConfig>();
var jwtConfig = builder.Configuration.GetSection("Security:Jwt").Get<JwtConfig>() ?? new JwtConfig();

if (!EF.IsDesignTime)
{
    ValidateJwtConfig(jwtConfig);
}

var loggerConfiguration = new LoggerConfiguration()
    .MinimumLevel.Warning()
    .WriteTo.Console()
    .WriteTo.File("logs/log.txt", rollingInterval: RollingInterval.Day);

if (sentryConfig is { IsEnabled: true })
{
    builder.WebHost.UseSentry(options =>
    {
        options.Dsn = sentryConfig.Endpoint;
        options.AttachStacktrace = true;
        options.ServerName = Environment.MachineName;
    });

    loggerConfiguration.WriteTo.Sentry(options =>
    {
        options.MinimumBreadcrumbLevel = LogEventLevel.Warning;
        options.MinimumEventLevel = LogEventLevel.Error;
    });
}

Log.Logger = loggerConfiguration.CreateLogger();

builder.Services.AddSerilog();
builder.Services.AddSingleton(Log.Logger);
builder.Services.AddMemoryCache();

builder.Services.AddControllers().AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalErrorHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services.AddTeamSpeakApi(builder.Configuration);
builder.Services.AddFiles(builder.Configuration);
builder.Services.AddAudioBot(builder.Configuration);
builder.Services.AddData(builder.Configuration);

builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddSingleton(jwtConfig);
builder.Services.AddSingleton<TokenProvider>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var signingKey = jwtConfig.GetSigningKey();

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtConfig.Issuer,
            ValidAudiences = jwtConfig.Audience,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            IssuerSigningKey = new RsaSecurityKey(new RSAParameters
            {
                Modulus = Base64UrlEncoder.DecodeBytes(signingKey.N),
                Exponent = Base64UrlEncoder.DecodeBytes(signingKey.E)
            })
            {
                KeyId = signingKey.Kid
            }
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = SyncPermissionsWithDatabase
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.RegisterPolicies();
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

var rateLimits = builder.Configuration.GetSection("Security:RateLimits");

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        FixedWindowPerClient(context, rateLimits.GetValue("RequestsPerMinute", 600), TimeSpan.FromMinutes(1)));
    options.AddPolicy(EndpointPolicyConstants.AuthRateLimitPolicy,
        context => FixedWindowPerClient(context, rateLimits.GetValue("AuthPerMinute", 10), TimeSpan.FromMinutes(1)));
    options.AddPolicy(EndpointPolicyConstants.RegistrationRateLimitPolicy,
        context => FixedWindowPerClient(context, rateLimits.GetValue("RegistrationPer10Minutes", 5), TimeSpan.FromMinutes(10)));
    options.AddPolicy(EndpointPolicyConstants.UploadRateLimitPolicy,
        context => FixedWindowPerClient(context, rateLimits.GetValue("UploadPerMinute", 10), TimeSpan.FromMinutes(1)));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    foreach (var proxy in builder.Configuration.GetSection("Security:KnownProxies").Get<string[]>() ?? [])
    {
        options.KnownProxies.Add(IPAddress.Parse(proxy));
    }

    foreach (var network in builder.Configuration.GetSection("Security:KnownNetworks").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

var allowedOrigins = builder.Configuration.GetSection("Security:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(allowedOriginsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

if (string.Equals(Environment.GetEnvironmentVariable("RUN_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DataContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

if (app.Configuration.GetValue("Security:EnforceHttps", true))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(allowedOriginsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

await app.RunAsync();
return;

// The OpenAPI document is generated from the HTTP JSON options, so both option sets must agree.
static void ConfigureJson(JsonSerializerOptions options)
{
    options.Converters.Add(new JsonStringEnumConverter());
    options.NumberHandling = JsonNumberHandling.Strict;
}

static RateLimitPartition<string> FixedWindowPerClient(HttpContext context, int permitLimit, TimeSpan window) =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 });

// Permissions are re-read on every request, so revoked roles and deactivated accounts take effect immediately.
static async Task SyncPermissionsWithDatabase(TokenValidatedContext context)
{
    var login = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Principal?.FindFirstValue(CustomClaims.Sub);
    var identity = context.Principal?.Identity as ClaimsIdentity;

    if (login is null || identity is null)
    {
        context.Fail("Missing subject");
        return;
    }

    var userService = context.HttpContext.RequestServices.GetRequiredService<IUserService>();
    var user = await userService.GetActiveUser(login, context.HttpContext.RequestAborted);

    if (user is null)
    {
        context.Fail("User is not active");
        return;
    }

    foreach (var claim in identity.FindAll(CustomClaims.Permissions).ToList())
    {
        identity.RemoveClaim(claim);
    }

    identity.AddClaims(user.Roles.Select(role => new Claim(CustomClaims.Permissions, role.Permission.ToString())));
}

static void ValidateJwtConfig(JwtConfig jwtConfig)
{
    if (string.IsNullOrWhiteSpace(jwtConfig.Issuer) || string.IsNullOrWhiteSpace(jwtConfig.Key) || jwtConfig.Audience.Count == 0)
    {
        throw new InvalidOperationException("Security:Jwt Issuer, Audience and Key must be configured");
    }

    try
    {
        new TokenProvider(jwtConfig).GenerateToken("startup-key-check", ApiRole.None, []);
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException("Security:Jwt:Key must be a base64 encoded RSA private key in JWK format", ex);
    }
}

public partial class Program;
