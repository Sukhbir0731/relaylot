using Google.Protobuf.WellKnownTypes;
using RelayLot.Contracts.V1;
using RelayLot.Web.Services;
using Xunit;

namespace RelayLot.WebTests;

public sealed class UserSessionTests
{
    [Fact]
    public void SignIn_StoresAuthenticatedIdentity()
    {
        var session = new UserSession();

        session.SignIn(CreateResponse(
            "Alice",
            AccountRole.Bidder));

        Assert.True(session.IsAuthenticated);

        Assert.Equal(
            "Alice",
            session.CurrentUser?.DisplayName);

        Assert.Equal(
            "test-access-token",
            session.AccessToken);
    }

    [Fact]
    public void SignOut_RemovesIdentityAndToken()
    {
        var session = new UserSession();

        session.SignIn(CreateResponse(
            "Alice",
            AccountRole.Bidder));

        session.SignOut();

        Assert.False(session.IsAuthenticated);
        Assert.Null(session.CurrentUser);
        Assert.Null(session.AccessToken);
    }

    [Fact]
    public void ExpiredToken_DoesNotAuthenticateUser()
    {
        var session = new UserSession();

        var response = CreateResponse(
            "Alice",
            AccountRole.Bidder);

        response.ExpiresAt = Timestamp.FromDateTimeOffset(
            DateTimeOffset.UtcNow.AddMinutes(-5));

        session.SignIn(response);

        Assert.False(session.IsAuthenticated);
        Assert.Null(session.AccessToken);
    }

    [Fact]
    public void SeparateSessions_DoNotShareIdentity()
    {
        var firstSession = new UserSession();
        var secondSession = new UserSession();

        firstSession.SignIn(CreateResponse(
            "Alice",
            AccountRole.Bidder));

        Assert.False(secondSession.IsAuthenticated);

        secondSession.SignIn(CreateResponse(
            "Administrator",
            AccountRole.Administrator));

        Assert.Equal(
            "Alice",
            firstSession.CurrentUser?.DisplayName);

        Assert.Equal(
            "Administrator",
            secondSession.CurrentUser?.DisplayName);

        firstSession.SignOut();

        Assert.True(secondSession.IsAuthenticated);
    }

    private static LoginResponse CreateResponse(
        string displayName,
        AccountRole role)
    {
        return new LoginResponse
        {
            AccessToken = "test-access-token",

            ExpiresAt = Timestamp.FromDateTimeOffset(
                DateTimeOffset.UtcNow.AddMinutes(30)),

            User = new UserProfile
            {
                UserId = Guid.NewGuid().ToString(),
                Email = "test@relaylot.test",
                DisplayName = displayName,
                Role = role
            }
        };
    }
}