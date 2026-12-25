using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Infrastructure.Persistence;

namespace RelayLot.Engine.Application.Authentication;

public sealed record AuthenticatedUser(
    Guid Id,
    string Email,
    string DisplayName,
    UserRole Role);

public sealed class CredentialAuthenticator(AuctionDbContext db)
{
    private readonly PasswordHasher<string> _passwordHasher = new();

    private static readonly string DummyPasswordHash =
        new PasswordHasher<string>().HashPassword(
            "unknown-user",
            Guid.NewGuid().ToString("N"));

    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string? email,
        string? password,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password) ||
            email.Length > 320 ||
            password.Length > 1024)
        {
            return null;
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Email == normalizedEmail,
                cancellationToken);

        // Still verify a hash for unknown accounts to reduce
        // timing differences between failed login attempts.
        var verificationResult = _passwordHasher.VerifyHashedPassword(
            normalizedEmail,
            user?.PasswordHash ?? DummyPasswordHash,
            password);

        if (user is null ||
            verificationResult == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return new AuthenticatedUser(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role);
    }
}