using Microsoft.IdentityModel.Tokens;

namespace RelayLot.Engine.Application.Authentication;

public sealed class JwtSettings
{
    public required string Issuer { get; init; }

    public required string Audience { get; init; }

    public required int LifetimeMinutes { get; init; }

    public required SymmetricSecurityKey SigningKey { get; init; }

    public TokenValidationParameters CreateValidationParameters()
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateLifetime = true,
            RequireExpirationTime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningKey,

            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            NameClaimType = "sub",
            RoleClaimType = "role",

            ClockSkew = TimeSpan.FromSeconds(30)
        };
    }
    public static JwtSettings Load(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection("Jwt");

        var issuer = section["Issuer"];
        var audience = section["Audience"];
        var encodedKey = section["SigningKey"];

        if (string.IsNullOrWhiteSpace(issuer) ||
            string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "JWT issuer and audience must be configured.");
        }

        if (!int.TryParse(
                section["LifetimeMinutes"], out var lifetime) ||
            lifetime is < 5 or > 60)
        {
            throw new InvalidOperationException(
                "JWT lifetime must be between 5 and 60 minutes.");
        }

        if (string.IsNullOrWhiteSpace(encodedKey))
        {
            throw new InvalidOperationException(
                "JWT signing key is missing.");
        }

        byte[] keyBytes;

        try
        {
            keyBytes = Convert.FromBase64String(encodedKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "JWT signing key must be Base64 encoded.");
        }

        // Reject weak signing keys before the engine starts.
        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT signing key must contain at least 32 bytes.");
        }

        return new JwtSettings
        {
            Issuer = issuer,
            Audience = audience,
            LifetimeMinutes = lifetime,
            SigningKey = new SymmetricSecurityKey(keyBytes)
        };
    }
}