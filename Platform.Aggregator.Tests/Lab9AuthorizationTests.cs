using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Platform.ServiceDefaults.Authorization;
using Xunit;

namespace Platform.Aggregator.Tests;

public sealed class Lab9AuthorizationTests
{
    [Fact]
    public async Task Permission_handler_grants_exact_resource_and_scope_and_denies_mismatches()
    {
        var handler = new PermissionAuthorizationHandler();
        var req = new PermissionRequirement("orders-api", "orders:update");

        var validJson = """{"permissions":[{"rsname":"orders-api","scopes":["orders:read","orders:update"]}]}""";
        var validUser = CreatePrincipal("Keycloak", new Claim("authorization", validJson));
        var validCtx = new AuthorizationHandlerContext([req], validUser, null);
        await handler.HandleAsync(validCtx);
        Assert.True(validCtx.HasSucceeded);

        string[] invalidPayloads =
        [
            """{"permissions":[{"rsname":"products-api","scopes":["orders:update"]}]}""",
            """{"permissions":[{"rsname":"orders-api","scopes":["orders:update2"]}]}""",
            """{"permissions":[{"rsname":"orders-api","scopes":[123,null]}]}""",
            """{"permissions":"not-an-array"}""",
            """{not valid json""",
            ""
        ];

        foreach (var payload in invalidPayloads)
        {
            var user = CreatePrincipal("Keycloak", new Claim("authorization", payload));
            var ctx = new AuthorizationHandlerContext([req], user, null);
            await handler.HandleAsync(ctx);
            Assert.False(ctx.HasSucceeded);
        }
    }

    [Fact]
    public async Task Permission_handler_denies_unauthenticated_and_oversized_claims()
    {
        var handler = new PermissionAuthorizationHandler();
        var req = new PermissionRequirement("payments-api", "payments:read");

        var anon = new ClaimsPrincipal(new ClaimsIdentity([new Claim("authorization", """{"permissions":[{"rsname":"payments-api","scopes":["payments:read"]}]}""")]));
        var anonCtx = new AuthorizationHandlerContext([req], anon, null);
        await handler.HandleAsync(anonCtx);
        Assert.False(anonCtx.HasSucceeded);

        var oversized = new string('a', 70000);
        var bigUser = CreatePrincipal("Keycloak", new Claim("authorization", oversized));
        var bigCtx = new AuthorizationHandlerContext([req], bigUser, null);
        await handler.HandleAsync(bigCtx);
        Assert.False(bigCtx.HasSucceeded);
    }

    [Theory]
    [InlineData("admin", "orders:delete", true)]
    [InlineData("manager", "orders:update", true)]
    [InlineData("manager", "orders:delete", false)]
    [InlineData("manager", "payments:read", false)]
    [InlineData("user", "orders:create", true)]
    [InlineData("user", "orders:update", false)]
    [InlineData("guest", "products:read", true)]
    [InlineData("guest", "orders:read", false)]
    [InlineData("guest", "payments:read", false)]
    public async Task Keycloak_policies_match_matrix_permissions(string role, string policy, bool expectedAllow)
    {
        var services = BuildAuthorization("Keycloak");
        var auth = services.GetRequiredService<IAuthorizationService>();
        var permissions = role switch
        {
            "admin" => """{"permissions":[{"rsname":"orders-api","scopes":["orders:read","orders:create","orders:update","orders:delete","orders:approve"]},{"rsname":"products-api","scopes":["products:read","products:create","products:update","products:delete","products:publish"]},{"rsname":"payments-api","scopes":["payments:read","payments:process","payments:refund"]}]}""",
            "manager" => """{"permissions":[{"rsname":"orders-api","scopes":["orders:read","orders:update","orders:approve"]},{"rsname":"products-api","scopes":["products:read","products:update","products:publish"]}]}""",
            "user" => """{"permissions":[{"rsname":"orders-api","scopes":["orders:read","orders:create"]},{"rsname":"products-api","scopes":["products:read"]}]}""",
            _ => """{"permissions":[{"rsname":"products-api","scopes":["products:read"]}]}"""
        };
        var user = CreatePrincipal("Keycloak", new Claim("role", role), new Claim("authorization", permissions));

        var result = await auth.AuthorizeAsync(user, null, policy);

        Assert.Equal(expectedAllow, result.Succeeded);
    }

    [Fact]
    public async Task IdentityServer_policies_enforce_granular_scopes_and_M2M_identity()
    {
        var services = BuildAuthorization("IdentityServer");
        var auth = services.GetRequiredService<IAuthorizationService>();

        var m2m = CreatePrincipal("IdentityServer", new Claim("client_id", "aggregator_service"), new Claim("scope", "orders.read products.read"));
        Assert.True(CallerIdentity.IsServiceClient(m2m));
        Assert.True((await auth.AuthorizeAsync(m2m, null, PlatformAuthorization.OrdersRead)).Succeeded);
        Assert.True((await auth.AuthorizeAsync(m2m, null, PlatformAuthorization.ProductsRead)).Succeeded);
        Assert.False((await auth.AuthorizeAsync(m2m, null, PlatformAuthorization.OrdersCreate)).Succeeded);
        Assert.False((await auth.AuthorizeAsync(m2m, null, PlatformAuthorization.ProductsPublish)).Succeeded);

        var human = CreatePrincipal("IdentityServer", new Claim("sub", "user-42"), new Claim("scope", "orders.read orders.write"));
        Assert.False(CallerIdentity.IsServiceClient(human));
    }

    [Fact]
    public async Task IdentityJwt_policies_restrict_admin_actions()
    {
        var services = BuildAuthorization("IdentityJwt");
        var auth = services.GetRequiredService<IAuthorizationService>();

        var regularUser = CreatePrincipal("IdentityJwt", new Claim("sub", "u1"), new Claim("role", "User"));
        Assert.True((await auth.AuthorizeAsync(regularUser, null, PlatformAuthorization.OrdersRead)).Succeeded);
        Assert.True((await auth.AuthorizeAsync(regularUser, null, PlatformAuthorization.OrdersCreate)).Succeeded);
        Assert.False((await auth.AuthorizeAsync(regularUser, null, PlatformAuthorization.OrdersUpdate)).Succeeded);
        Assert.False((await auth.AuthorizeAsync(regularUser, null, PlatformAuthorization.AdminOnly)).Succeeded);

        var admin = CreatePrincipal("IdentityJwt", new Claim("sub", "a1"), new Claim("role", "Admin"));
        Assert.True((await auth.AuthorizeAsync(admin, null, PlatformAuthorization.OrdersDelete)).Succeeded);
        Assert.True((await auth.AuthorizeAsync(admin, null, PlatformAuthorization.AdminOnly)).Succeeded);
    }

    private static IServiceProvider BuildAuthorization(string provider)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:Provider"] = provider })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPlatformAuthorization(config);
        return services.BuildServiceProvider();
    }

    private static ClaimsPrincipal CreatePrincipal(string authType, params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authType, "unique_name", "role"));
}
