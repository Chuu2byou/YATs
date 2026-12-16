using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Yet_Another_Timesaver.Tests;

internal sealed class TestAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly Task<AuthenticationState> _authenticationState;

    public TestAuthenticationStateProvider(int userId = 1)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "test-user")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        _authenticationState = Task.FromResult(new AuthenticationState(principal));
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => _authenticationState;
}