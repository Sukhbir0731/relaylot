using RelayLot.Contracts.V1;

namespace RelayLot.Web.Services;

public sealed class UserSession
{
    private string? _token;
    private UserProfile? _user;
    private DateTimeOffset _expiresAt;

    public event Action? Changed;

    public bool IsAuthenticated =>
        _token is not null &&
        _user is not null &&
        _expiresAt > DateTimeOffset.UtcNow;

    public UserProfile? CurrentUser =>
        IsAuthenticated ? _user : null;

    public string? AccessToken =>
        IsAuthenticated ? _token : null;

    public void SignIn(LoginResponse response)
    {
        if (string.IsNullOrWhiteSpace(response.AccessToken) ||
            response.User is null ||
            response.ExpiresAt is null)
        {
            throw new InvalidOperationException(
                "The engine returned an incomplete login response.");
        }

        _token = response.AccessToken;
        _user = response.User.Clone();
        _expiresAt = response.ExpiresAt.ToDateTimeOffset();

        Changed?.Invoke();
    }

    public void SignOut()
    {
        _token = null;
        _user = null;
        _expiresAt = default;

        Changed?.Invoke();
    }
}