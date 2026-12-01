using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Platform.ServiceDefaults.Authentication;

namespace Platform.ServiceDefaults.Authorization;

public static class PlatformAuthorization
{
    public const string AdminOnly = "AdminOnly";

    public const string OrdersRead = "orders:read";
    public const string OrdersCreate = "orders:create";
    public const string OrdersUpdate = "orders:update";
    public const string OrdersDelete = "orders:delete";
    public const string OrdersApprove = "orders:approve";

    public const string ProductsRead = "products:read";
    public const string ProductsCreate = "products:create";
    public const string ProductsUpdate = "products:update";
    public const string ProductsDelete = "products:delete";
    public const string ProductsPublish = "products:publish";

    public const string PaymentsRead = "payments:read";
    public const string PaymentsProcess = "payments:process";
    public const string PaymentsRefund = "payments:refund";

    private sealed record PolicySpec(
        string Name,
        string Resource,
        bool IdentityUserAllowed,
        string[] DuendeScopes);

    private static readonly PolicySpec[] Matrix =
    [
        new(OrdersRead, "orders-api", true, ["orders.read", "orders_api"]),
        new(OrdersCreate, "orders-api", true, ["orders.write", "orders_api"]),
        new(OrdersUpdate, "orders-api", false, ["orders.write", "orders_api"]),
        new(OrdersDelete, "orders-api", false, ["orders.write", "orders_api"]),
        new(OrdersApprove, "orders-api", false, ["orders.write", "orders_api"]),

        new(ProductsRead, "products-api", true, ["products.read", "products_api"]),
        new(ProductsCreate, "products-api", false, ["products.write", "products_api"]),
        new(ProductsUpdate, "products-api", false, ["products.write", "products_api"]),
        new(ProductsDelete, "products-api", false, ["products.write", "products_api"]),
        new(ProductsPublish, "products-api", false, ["products.write", "products_api"]),

        new(PaymentsRead, "payments-api", false, ["payments.read", "payments_api"]),
        new(PaymentsProcess, "payments-api", false, ["payments.write", "payments_api"]),
        new(PaymentsRefund, "payments-api", false, ["payments.write", "payments_api"])
    ];

    public static IServiceCollection AddPlatformAuthorization(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Authentication:Provider"];
        if (provider is not ("IdentityJwt" or "IdentityServer" or "Keycloak"))
            throw new InvalidOperationException("Authentication:Provider must be IdentityJwt, IdentityServer or Keycloak.");

        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddHttpClient(CallerAccountResolver.ClientName, client =>
        {
            client.BaseAddress = new Uri(configuration["Services:AccountsIdentityBaseUrl"] ?? "https+http://accounts-api");
            client.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddScoped<CallerAccountResolver>();
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AdminOnly, policy =>
            {
                policy.AddAuthenticationSchemes(PlatformAuthentication.Scheme).RequireAuthenticatedUser();
                policy.RequireAssertion(ctx => CallerIdentity.IsAdmin(ctx.User, provider));
            });

            foreach (var spec in Matrix)
            {
                options.AddPolicy(spec.Name, policy =>
                {
                    policy.AddAuthenticationSchemes(PlatformAuthentication.Scheme).RequireAuthenticatedUser();
                    if (provider == "Keycloak")
                    {
                        policy.AddRequirements(new PermissionRequirement(spec.Resource, spec.Name));
                    }
                    else if (provider == "IdentityServer")
                    {
                        policy.RequireAssertion(ctx => CallerIdentity.HasScope(ctx.User, spec.DuendeScopes));
                    }
                    else if (!spec.IdentityUserAllowed)
                    {
                        policy.RequireRole("Admin");
                    }
                });
            }
        });
        return services;
    }
}
