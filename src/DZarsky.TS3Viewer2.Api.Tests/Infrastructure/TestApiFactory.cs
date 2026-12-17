using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security;
using DZarsky.TS3Viewer2.Core.Infrastructure.TeamSpeak;
using DZarsky.TS3Viewer2.Data.Infrastructure;
using DZarsky.TS3Viewer2.Domain.AudioBot.Services;
using DZarsky.TS3Viewer2.Domain.Server.Services;
using DZarsky.TS3Viewer2.Domain.Users.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace DZarsky.TS3Viewer2.Api.Tests.Infrastructure;

/// <summary>
/// Hosts the real API against a throwaway SQLite database, with TeamSpeak and AudioBot replaced by substitutes
/// </summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "ts3viewer2-tests";
    public const string Audience = "ts3viewer2-tests";
    public const string AppLogin = "react-app";
    public const string AppSecret = "test-app-secret";

    private readonly string _workDirectory = Path.Combine(Path.GetTempPath(), "ts3viewer2-tests", Guid.NewGuid().ToString("N"));
    private readonly IReadOnlyDictionary<string, string> _settings;

    public TestApiFactory(IReadOnlyDictionary<string, string>? settings = null)
    {
        _settings = settings ?? new Dictionary<string, string>();
        SigningKey = CreateJsonWebKey();
    }

    /// <summary>
    /// The base64 encoded private JWK the API signs and validates tokens with
    /// </summary>
    public string SigningKey { get; }

    public ITeamSpeakClientService ClientService { get; } = Substitute.For<ITeamSpeakClientService>();

    public ITeamSpeakServerService ServerService { get; } = Substitute.For<ITeamSpeakServerService>();

    public ITeamSpeakChannelService ChannelService { get; } = Substitute.For<ITeamSpeakChannelService>();

    public IAudioBotService AudioBotService { get; } = Substitute.For<IAudioBotService>();

    public string FilesDirectory => Path.Combine(_workDirectory, "files");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(FilesDirectory);

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:db", $"Data Source={Path.Combine(_workDirectory, "test.db")}");
        builder.UseSetting("Files:BasePath", FilesDirectory);
        builder.UseSetting("Security:Jwt:Issuer", Issuer);
        builder.UseSetting("Security:Jwt:Audience:0", Audience);
        builder.UseSetting("Security:Jwt:Key", SigningKey);
        builder.UseSetting("Security:Jwt:Expiration", "1");
        builder.UseSetting("Security:EnforceHttps", "false");
        builder.UseSetting("TeamSpeakServer:Host", "127.0.0.1");
        builder.UseSetting("TeamSpeakServer:Port", "10011");
        builder.UseSetting("Security:RateLimits:AuthPerMinute", "10000");
        builder.UseSetting("Security:RateLimits:RegistrationPer10Minutes", "10000");

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IHostedService>();
            services.RemoveAll<TeamSpeakConnection>();
            services.Replace(ServiceDescriptor.Singleton(ClientService));
            services.Replace(ServiceDescriptor.Singleton(ServerService));
            services.Replace(ServiceDescriptor.Singleton(ChannelService));
            services.Replace(ServiceDescriptor.Singleton(AudioBotService));
        });
    }

    public async Task InitializeDatabase()
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        await context.Database.MigrateAsync();
        await context.Database.ExecuteSqlAsync($"UPDATE Users SET Secret = {AppSecret} WHERE Login = {AppLogin}");
    }

    public async Task<User> CreateUser(string login, string password = "password123", bool isActive = true, params Permission[] permissions)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        var user = new User
        {
            Login = login,
            Secret = BCrypt.Net.BCrypt.HashPassword(password, 4),
            Type = UserType.User,
            IsActive = isActive,
            Roles = permissions.Select(permission => new UserRole { Permission = permission }).ToList()
        };

        context.Add(user);
        await context.SaveChangesAsync();

        return user;
    }

    public async Task<User?> FindUser(string login)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        return await context.Users.Include(x => x.Roles).AsNoTracking().FirstOrDefaultAsync(x => x.Login == login);
    }

    public async Task DeleteUser(string login)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        await context.Users.Where(x => x.Login == login).ExecuteDeleteAsync();
    }

    public string CreateToken(string login, string role, params Permission[] permissions) =>
        Services.GetRequiredService<TokenProvider>()
            .GenerateToken(login, role, permissions.Select(x => x.ToString()))
            .Token;

    public HttpClient CreateClientWithToken(string? token)
    {
        var client = CreateClient();

        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    public HttpClient CreateAppClient() => CreateClientWithToken(CreateToken(AppLogin, nameof(UserType.App)));

    public async Task<HttpClient> CreateUserClient(string login, params Permission[] permissions)
    {
        await CreateUser(login, permissions: permissions);
        return CreateClientWithToken(CreateToken(login, nameof(UserType.User), permissions));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && Directory.Exists(_workDirectory))
        {
            Directory.Delete(_workDirectory, true);
        }
    }

    private static string CreateJsonWebKey()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(true);

        var jwk = new Dictionary<string, string>
        {
            ["kty"] = "RSA",
            ["kid"] = "tests",
            ["n"] = Base64UrlEncoder.Encode(parameters.Modulus),
            ["e"] = Base64UrlEncoder.Encode(parameters.Exponent),
            ["d"] = Base64UrlEncoder.Encode(parameters.D),
            ["p"] = Base64UrlEncoder.Encode(parameters.P),
            ["q"] = Base64UrlEncoder.Encode(parameters.Q),
            ["dp"] = Base64UrlEncoder.Encode(parameters.DP),
            ["dq"] = Base64UrlEncoder.Encode(parameters.DQ),
            ["qi"] = Base64UrlEncoder.Encode(parameters.InverseQ)
        };

        return Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(jwk)));
    }
}
