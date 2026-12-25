using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using RelayLot.Contracts.V1;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application.Authentication;

namespace RelayLot.Engine.Services;

public sealed class AuthGrpcService(
    CredentialAuthenticator authenticator,
    JwtTokenGenerator tokenGenerator)
    : AuthService.AuthServiceBase
{
    [AllowAnonymous]
    public override async Task<LoginResponse> Login(
        LoginRequest request,
        ServerCallContext context)
    {
        if (!context.GetHttpContext().Request.IsHttps)
        {
            throw new RpcException(new Status(
                StatusCode.FailedPrecondition,
                "Login requires HTTPS."));
        }

        var user = await authenticator.AuthenticateAsync(
            request.Email,
            request.Password,
            context.CancellationToken);

        if (user is null)
        {
            // Don't reveal whether an account exists.
            throw new RpcException(new Status(
                StatusCode.Unauthenticated,
                "Invalid email or password."));
        }

        var role = user.Role switch
        {
            UserRole.Bidder => AccountRole.Bidder,
            UserRole.Administrator => AccountRole.Administrator,

            _ => throw new RpcException(new Status(
                StatusCode.Internal,
                "Unsupported account role."))
        };

        var accessToken = tokenGenerator.Generate(user);

        return new LoginResponse
        {
            AccessToken = accessToken.Token,
            ExpiresAt = Timestamp.FromDateTimeOffset(
                accessToken.ExpiresAt),

            User = new UserProfile
            {
                UserId = user.Id.ToString(),
                Email = user.Email,
                DisplayName = user.DisplayName,
                Role = role
            }
        };
    }
}
