using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace org.company.api.Authorization;

public static class ProductAuthorization
{
    public const string WritePolicy = "ProductWrite";

    public static AuthorizationBuilder AddProductWritePolicy(this AuthorizationBuilder builder) =>
        builder.AddPolicy(WritePolicy, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => GetEmail(context.User) is not null));

    public static string GetRequiredEmail(ClaimsPrincipal user) =>
        GetEmail(user) ?? throw new InvalidOperationException("Product writes require an authenticated email claim.");

    private static string? GetEmail(ClaimsPrincipal user)
    {
        var email = user.FindFirstValue("email") ?? user.FindFirstValue(ClaimTypes.Email);
        return string.IsNullOrWhiteSpace(email) ? null : email;
    }
}
