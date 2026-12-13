using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MobileBuyback.Api.Domain.Entities;

namespace MobileBuyback.Api.Auth;

public class JwtTokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _o = options.Value;

    public (string Token, DateTime ExpiresAtUtc) CreateToken(AdminUser admin)
    {
        var expires = DateTime.UtcNow.AddMinutes(_o.ExpiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = admin.Id.ToString(),
                [JwtRegisteredClaimNames.Email] = admin.Email,
                ["name"] = admin.DisplayName,
                ["role"] = admin.Role.ToString(),
                ["tv"] = admin.TokenVersion
            }
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}
