using Microsoft.AspNetCore.Identity;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application.Authentication;

namespace RelayLot.IntegrationTests;

public sealed class CredentialAuthenticatorTests(
    PostgreSqlFixture fixture)
    : IClassFixture<PostgreSqlFixture>
{
    private const string TestPassword = "IntegrationTest!2026";

    [Theory]
    [InlineData(UserRole.Bidder)]
    [InlineData(UserRole.Administrator)]
    public async Task ValidCredentials_ReturnAuthenticatedUser(
        UserRole role)
    {
        var user = await SeedUserAsync(role);

        await using var db = fixture.CreateDbContext();

        var authenticator = new CredentialAuthenticator(db);

        // Login should work regardless of email casing.
        var result = await authenticator.AuthenticateAsync(
            $"  {user.Email.ToUpperInvariant()}  ",
            TestPassword,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
        Assert.Equal(user.Email, result.Email);
        Assert.Equal(user.DisplayName, result.DisplayName);
        Assert.Equal(role, result.Role);
    }

    [Fact]
    public async Task IncorrectPassword_ReturnsNull()
    {
        var user = await SeedUserAsync(UserRole.Bidder);

        await using var db = fixture.CreateDbContext();

        var authenticator = new CredentialAuthenticator(db);

        var result = await authenticator.AuthenticateAsync(
            user.Email,
            "incorrect-password",
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task UnknownEmail_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        var authenticator = new CredentialAuthenticator(db);

        var result = await authenticator.AuthenticateAsync(
            $"missing-{Guid.NewGuid():N}@relaylot.test",
            TestPassword,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(null, "password")]
    [InlineData("", "password")]
    [InlineData("bidder@relaylot.test", "")]
    public async Task InvalidInput_ReturnsNull(
        string? email,
        string? password)
    {
        await using var db = fixture.CreateDbContext();

        var authenticator = new CredentialAuthenticator(db);

        var result = await authenticator.AuthenticateAsync(
            email,
            password,
            CancellationToken.None);

        Assert.Null(result);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        await using var db = fixture.CreateDbContext();

        var email = $"user-{Guid.NewGuid():N}@relaylot.test";

        var passwordHasher = new PasswordHasher<string>();

        var passwordHash = passwordHasher.HashPassword(
            email,
            TestPassword);

        var user = new User(
            email,
            "Integration Test User",
            passwordHash,
            role,
            DateTimeOffset.UtcNow);

        db.Users.Add(user);

        await db.SaveChangesAsync();

        return user;
    }
}