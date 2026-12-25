using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace RelayLot.Engine.Application.Authentication;

public sealed record IssuedAccessToken(
    string Token,
    DateTimeOffset ExpiresAt);

public sealed class JwtTokenGenerator(
    JwtSettings settings,
    TimeProvider clock)
{
    public IssuedAccessToken Generate(AuthenticatedUser user)
    {
        // JWT timestamps use whole seconds.
        var now = DateTimeOffset.FromUnixTimeSeconds(
            clock.GetUtcNow().ToUnixTimeSeconds());

        var expiresAt = now.AddMinutes(settings.LifetimeMinutes);

        var claims = new[]
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                user.Id.ToString()),

            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new Claim(
                JwtRegisteredClaimNames.Iat,
                now.ToUnixTimeSeconds().ToString(
                    CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64),

            new Claim(
                "role",
                user.Role.ToString())
        };

        var credentials = new SigningCredentials(
            settings.SigningKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var encodedToken =
            new JwtSecurityTokenHandler().WriteToken(token);

        return new IssuedAccessToken(encodedToken, expiresAt);
    }
}