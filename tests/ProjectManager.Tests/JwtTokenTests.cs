using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;
using Xunit;

namespace ProjectManager.Tests;

public sealed class JwtTokenTests
{
    private static IConfiguration Config(string? key = null) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "ProjectManager.Test",
            ["Jwt:Audience"] = "ProjectManager.Test.Client",
            ["Jwt:LifetimeMinutes"] = "5",
            ["Jwt:Key"] = key ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }).Build();

    [Fact]
    public void Issued_token_identifies_user_and_scoped_role_for_configured_audience()
    {
        var configuration = Config();
        var user = new ApplicationUser { Id = "test-user-1", DisplayName = "Тестовий профіль" };
        var now = DateTimeOffset.UtcNow.AddSeconds(-1);
        var issued = new JwtTokenService(configuration, new FixedClock(now)).Issue(user, ["Partner"]);
        var validator = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = validator.ValidateToken(issued.AccessToken, JwtTokenService.GetValidationParameters(configuration), out _);

        Assert.Equal("test-user-1", principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.True(principal.IsInRole("Partner"));
        Assert.False(principal.IsInRole("Admin"));
        Assert.Equal(now.AddMinutes(5), issued.ExpiresAt);
    }

    [Fact]
    public void Token_issued_in_the_past_is_not_accepted_after_expiration()
    {
        var configuration = Config();
        var issued = new JwtTokenService(configuration, new FixedClock(DateTimeOffset.UtcNow.AddHours(-1)))
            .Issue(new ApplicationUser { Id = "test-user-2" }, ["Team Member"]);
        var validator = new JwtSecurityTokenHandler { MapInboundClaims = false };

        Assert.Throws<SecurityTokenExpiredException>(() =>
            validator.ValidateToken(issued.AccessToken, JwtTokenService.GetValidationParameters(configuration), out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public void Missing_or_short_signing_key_fails_configuration_validation(string key) =>
        Assert.Throws<InvalidOperationException>(() => JwtTokenService.GetValidationParameters(Config(key)));

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
