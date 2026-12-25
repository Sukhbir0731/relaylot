using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application.Authentication;

namespace RelayLot.IntegrationTests;

public sealed class JwtTokenTests
{
    [Theory]
    [InlineData(UserRole.Bidder)]
    [InlineData(UserRole.Administrator)]
    public void ValidToken_ReturnsExpectedIdentityAndRole(
        UserRole role)
    {
        var settings = CreateSettings();
        var user = CreateUser(role);

        var generator = new JwtTokenGenerator(
            settings,
            TimeProvider.System);

        var issued = generator.Generate(user);

        var principal = Validate(issued.Token, settings);

        Assert.Equal(
            user.Id.ToString(),
            principal.FindFirst("sub")?.Value);

        Assert.True(principal.IsInRole(role.ToString()));
    }

    [Fact]
    public void TamperedToken_IsRejected()
    {
        var settings = CreateSettings();

        var generator = new JwtTokenGenerator(
            settings,
            TimeProvider.System);

        var issued = generator.Generate(CreateUser());

        var parts = issued.Token.Split('.');

        // Modify the signature without changing the payload.
        parts[2] = (parts[2][0] == 'A' ? "B" : "A")
            + parts[2][1..];

        var tamperedToken = string.Join(".", parts);

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(tamperedToken, settings));
    }

    [Fact]
    public void ExpiredToken_IsRejected()
    {
        var settings = CreateSettings();

        // Generate an expired token without waiting for expiry.
        var clock = new FixedTimeProvider(
            DateTimeOffset.UtcNow.AddHours(-2));

        var generator = new JwtTokenGenerator(
            settings,
            clock);

        var issued = generator.Generate(CreateUser());

        Assert.Throws<SecurityTokenExpiredException>(
            () => Validate(issued.Token, settings));
    }

    [Fact]
    public void InvalidIssuer_IsRejected()
    {
        var settings = CreateSettings();

        var issuerSettings = CreateSettings(
            issuer: "UntrustedIssuer",
            signingKey: settings.SigningKey);

        var generator = new JwtTokenGenerator(
            issuerSettings,
            TimeProvider.System);

        var issued = generator.Generate(CreateUser());

        Assert.Throws<SecurityTokenInvalidIssuerException>(
            () => Validate(issued.Token, settings));
    }

    [Fact]
    public void InvalidAudience_IsRejected()
    {
        var settings = CreateSettings();

        var audienceSettings = CreateSettings(
            audience: "AnotherApi",
            signingKey: settings.SigningKey);

        var generator = new JwtTokenGenerator(
            audienceSettings,
            TimeProvider.System);

        var issued = generator.Generate(CreateUser());

        Assert.Throws<SecurityTokenInvalidAudienceException>(
            () => Validate(issued.Token, settings));
    }

    [Fact]
    public void TokenSignedWithDifferentKey_IsRejected()
    {
        var settings = CreateSettings();
        var otherSettings = CreateSettings();

        var generator = new JwtTokenGenerator(
            otherSettings,
            TimeProvider.System);

        var issued = generator.Generate(CreateUser());

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(issued.Token, settings));
    }

    private static ClaimsPrincipal Validate(
        string token,
        JwtSettings settings)
    {
        var handler = new JwtSecurityTokenHandler
        {
            MapInboundClaims = false
        };

        return handler.ValidateToken(
            token,
            settings.CreateValidationParameters(),
            out _);
    }

    private static JwtSettings CreateSettings(
        string issuer = "RelayLot.Engine",
        string audience = "RelayLot.Api",
        SymmetricSecurityKey? signingKey = null)
    {
        return new JwtSettings
        {
            Issuer = issuer,
            Audience = audience,
            LifetimeMinutes = 30,

            SigningKey = signingKey ??
                new SymmetricSecurityKey(
                    RandomNumberGenerator.GetBytes(32))
        };
    }

    private static AuthenticatedUser CreateUser(
        UserRole role = UserRole.Bidder)
    {
        return new AuthenticatedUser(
            Guid.NewGuid(),
            "test@relaylot.test",
            "Test User",
            role);
    }

    private sealed class FixedTimeProvider(
        DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }
    }
}