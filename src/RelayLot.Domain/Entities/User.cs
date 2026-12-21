using RelayLot.Domain.Enums;

namespace RelayLot.Domain.Entities;

public sealed class User
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // Required by EF Core when loading existing users.
    private User() { }

    public User(
        string email,
        string displayName,
        string passwordHash,
        UserRole role,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        Id = Guid.NewGuid();

        // Keep email lookup and uniqueness case-insensitive.
        Email = email.Trim().ToLowerInvariant();

        DisplayName = displayName.Trim();
        PasswordHash = passwordHash;
        Role = role;
        CreatedAt = createdAt.ToUniversalTime();
    }
}