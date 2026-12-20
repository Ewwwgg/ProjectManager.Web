using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Services;

public sealed class JwtTokenService(IConfiguration configuration, TimeProvider clock)
{
    public static TokenValidationParameters GetValidationParameters(IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Встановіть захищений Jwt:Key (щонайменше 32 байти) через User Secrets або змінну середовища.");
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Вкажіть параметри Jwt:Issuer і Jwt:Audience.");

        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role
        };
    }

    public ApiTokenResponse Issue(ApplicationUser user, IEnumerable<string> roles)
    {
        var validation = GetValidationParameters(configuration);
        var now = clock.GetUtcNow();
        var minutes = Math.Clamp(configuration.GetValue("Jwt:LifetimeMinutes", 15), 1, 30);
        var expires = now.AddMinutes(minutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var token = new JwtSecurityToken(validation.ValidIssuer, validation.ValidAudience, claims, now.UtcDateTime,
            expires.UtcDateTime, new SigningCredentials(validation.IssuerSigningKey, SecurityAlgorithms.HmacSha256));
        return new ApiTokenResponse(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
