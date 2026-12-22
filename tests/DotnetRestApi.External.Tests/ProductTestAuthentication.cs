using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using org.company.api.Authorization;

namespace org.company.external.Tests;

internal static class ProductTestAuthentication
{
    public static void AddProductTestAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        services.AddAuthorizationBuilder().AddProductWritePolicy();
    }

    public static void AuthenticateProductWriter(this HttpClient client, string email = "writer@example.com")
    {
        client.DefaultRequestHeaders.Add("X-Test-User", "writer");
        client.DefaultRequestHeaders.Add("X-Test-Email", email);
    }
}

internal sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.ContainsKey("X-Test-User"))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "test-user") };
        if (Request.Headers.TryGetValue("X-Test-Email", out var email))
        {
            var claimType = Request.Headers["X-Test-Email-Claim"] == "mapped" ? ClaimTypes.Email : "email";
            claims.Add(new Claim(claimType, email.ToString()));
        }
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
