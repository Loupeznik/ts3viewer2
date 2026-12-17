using System.Security.Claims;
using DZarsky.TS3Viewer2.Api.Infrastructure.Security.Configuration;
using DZarsky.TS3Viewer2.Domain.Infrastructure.General;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DZarsky.TS3Viewer2.Api.Infrastructure.Security;

public sealed class TokenProvider
{
    private readonly JwtConfig _config;
    private readonly SigningCredentials _signingCredentials;
    private readonly JsonWebTokenHandler _tokenHandler = new();

    public TokenProvider(JwtConfig config)
    {
        _config = config;
        _signingCredentials = new SigningCredentials(config.GetSigningKey(), SecurityAlgorithms.RsaSha256);
    }

    public TokenResult GenerateToken(string userId, string role, IEnumerable<string> permissions)
    {
        var claims = new List<Claim>
        {
            new(CustomClaims.Sub, userId),
            new(CustomClaims.Role, role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        claims.AddRange(permissions.Select(permission => new Claim(CustomClaims.Permissions, permission)));

        var now = DateTime.UtcNow;

        var token = _tokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _config.Issuer,
            Audience = _config.Audience.FirstOrDefault(),
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddHours(_config.Expiration),
            SigningCredentials = _signingCredentials
        });

        return new TokenResult(token, _config.Expiration);
    }
}
