using System.Net;
using System.Security.Claims;
using System.Text;
using DZarsky.TS3Viewer2.Api.Tests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DZarsky.TS3Viewer2.Api.Tests;

public sealed class TokenValidationTests : ApiTestBase
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> InvalidTokens => new()
    {
        "expired",
        "wrong-issuer",
        "wrong-audience",
        "unsigned",
        "unknown-user"
    };

    [Theory]
    [MemberData(nameof(InvalidTokens))]
    public async Task Invalid_tokens_are_rejected(string kind)
    {
        var token = kind == "unsigned" ? UnsignedToken() : SignedToken(kind);

        var response = await Factory.CreateClientWithToken(token).GetAsync("/api/v1/files", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_correctly_signed_token_is_accepted()
    {
        var response = await Factory.CreateClientWithToken(SignedToken("valid")).GetAsync("/api/v1/files", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private string SignedToken(string kind)
    {
        var key = new JsonWebKey(Encoding.UTF8.GetString(Convert.FromBase64String(Factory.SigningKey)));
        var now = DateTime.UtcNow;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = kind == "wrong-issuer" ? "someone-else" : TestApiFactory.Issuer,
            Audience = kind == "wrong-audience" ? "someone-else" : TestApiFactory.Audience,
            Subject = new ClaimsIdentity([
                new Claim("sub", kind == "unknown-user" ? "ghost" : TestApiFactory.AppLogin),
                new Claim("role", "App")
            ]),
            IssuedAt = kind == "expired" ? now.AddHours(-2) : now,
            NotBefore = kind == "expired" ? now.AddHours(-2) : now,
            Expires = kind == "expired" ? now.AddHours(-1) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        });
    }

    private static string UnsignedToken()
    {
        static string Encode(string json) => Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes(json));

        var exp = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
        return $"{Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}")}." +
               $"{Encode($"{{\"sub\":\"{TestApiFactory.AppLogin}\",\"role\":\"App\",\"iss\":\"{TestApiFactory.Issuer}\",\"aud\":\"{TestApiFactory.Audience}\",\"exp\":{exp}}}")}.";
    }
}
