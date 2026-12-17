using Microsoft.IdentityModel.Tokens;

namespace DZarsky.TS3Viewer2.Api.Infrastructure.Security.Configuration;

public sealed class JwtConfig
{
    public string? Issuer { get; set; }

    public IList<string> Audience { get; set; } = new List<string>();

    /// <summary>
    /// Base64 encoded RSA private key in JWK format
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// Token lifetime in hours
    /// </summary>
    public int Expiration { get; set; } = 12;

    public JsonWebKey GetSigningKey() => new(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(Key!)));
}
