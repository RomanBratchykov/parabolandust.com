using Pulumi;
using System.Collections.Immutable;
using Pulumi.Keycloak;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;

public sealed class RealmStack : Stack
{
    [Output] public Output<string> RealmUrl { get; private set; }
    [Output] public Output<string> AdminConsoleUrl { get; private set; }
    [Output] public Output<string[]> ClientIds { get; private set; }
    [Output] public Output<ImmutableDictionary<string, string>> ClientSecrets { get; private set; }

    public RealmStack()
    {
        var config = new Pulumi.Config();
        var baseUrl = config.Require("keycloakUrl").TrimEnd('/');
        var aggregatorSecret = config.RequireSecret("aggregatorClientSecret");
        var options = new CustomResourceOptions();
        var realm = new Realm("drivers-realm", new RealmArgs
        {
            RealmName = "DevRealmDrivers",
            Enabled = true,
            RegistrationAllowed = true,
            ResetPasswordAllowed = true,
            RememberMe = true,
            LoginTheme = "keycloak",
            AccountTheme = "keycloak"
        }, options);

        var roles = new Dictionary<string, Role>
        {
            ["guest"] = new Role("realm-guest", new RoleArgs { RealmId = realm.Id, Name = "guest" }),
            ["user"] = new Role("realm-user", new RoleArgs { RealmId = realm.Id, Name = "user" }),
            ["manager"] = new Role("realm-manager", new RoleArgs { RealmId = realm.Id, Name = "manager" })
        };
        // Admin composes manager and user; manager stays separate so it never inherits user's orders:create or admin's payments.
        roles["admin"] = new Role("realm-admin", new RoleArgs
        {
            RealmId = realm.Id,
            Name = "admin",
            CompositeRoles = { roles["manager"].Id, roles["user"].Id }
        });

        var resourceServers = new Dictionary<string, Dictionary<string, string[]>>
        {
            ["orders-api"] = new()
            {
                ["orders:read"] = ["admin", "manager", "user"],
                ["orders:create"] = ["admin", "user"],
                ["orders:update"] = ["admin", "manager"],
                ["orders:delete"] = ["admin"],
                ["orders:approve"] = ["admin", "manager"]
            },
            ["products-api"] = new()
            {
                ["products:read"] = ["admin", "manager", "user", "guest"],
                ["products:create"] = ["admin"],
                ["products:update"] = ["admin", "manager"],
                ["products:delete"] = ["admin"],
                ["products:publish"] = ["admin", "manager"]
            },
            ["payments-api"] = new()
            {
                ["payments:read"] = ["admin"],
                ["payments:process"] = ["admin"],
                ["payments:refund"] = ["admin"]
            }
        };
        var postman = ClientFactory.CreatePublicCodeClient(realm, "postman", ["https://oauth.pstmn.io/v1/callback"]);
        var swagger = ClientFactory.CreatePublicCodeClient(realm, "swagger", [config.Require("swaggerRedirectUri")]);
        var aggregator = ClientFactory.CreateConfidentialM2MClient(realm, "aggregator-service", aggregatorSecret);

        foreach (var (name, permissions) in resourceServers)
            CreateResourceServer(realm, name, permissions, roles, aggregator);

        foreach (var (clientName, client) in new[] { ("postman", postman), ("swagger", swagger), ("aggregator-service", aggregator) })
        {
            client.WithDefaultScopes(realm, clientName);
            foreach (var audience in resourceServers.Keys)
            {
                if (clientName == "aggregator-service" && audience == "payments-api")
                    continue;
                client.WithAudienceMapper(realm, clientName, audience);
            }
        }

        foreach (var roleName in roles.Keys)
        {
            var user = new User($"demo-{roleName}", new UserArgs
            {
                RealmId = realm.Id,
                Username = $"lab9.{roleName}",
                Email = $"lab9.{roleName}@example.invalid",
                EmailVerified = true,
                Enabled = true,
                InitialPassword = new Pulumi.Keycloak.Inputs.UserInitialPasswordArgs
                {
                    Value = config.RequireSecret($"{roleName}Password"),
                    Temporary = true
                }
            });
            new UserRoles($"demo-{roleName}-roles", new UserRolesArgs
            {
                RealmId = realm.Id, UserId = user.Id, RoleIds = { roles[roleName].Id }, Exhaustive = false
            });
        }

        RealmUrl = Output.Create($"{baseUrl}/realms/DevRealmDrivers");
        AdminConsoleUrl = Output.Create($"{baseUrl}/admin/master/console/");
        ClientIds = Output.Create(new[] { "postman", "swagger", "aggregator-service" });
        ClientSecrets = aggregatorSecret.Apply(secret =>
            ImmutableDictionary<string, string>.Empty.Add("aggregator-service", secret));
    }

    private static void CreateResourceServer(Realm realm, string name,
        Dictionary<string, string[]> permissions, Dictionary<string, Role> roles, Client aggregator)
    {
        var server = new Client(name, new ClientArgs
        {
            RealmId = realm.Id, ClientId = name, Name = name, Enabled = true,
            AccessType = "CONFIDENTIAL", ServiceAccountsEnabled = true,
            StandardFlowEnabled = false, DirectAccessGrantsEnabled = false,
            Authorization = new ClientAuthorizationArgs { PolicyEnforcementMode = "ENFORCING", KeepDefaults = false }
        });
        var scopeObjects = permissions.Keys.ToDictionary(permission => permission, permission =>
            new ClientAuthorizationScope($"{name}-{permission.Replace(':', '-')}", new ClientAuthorizationScopeArgs
            {
                RealmId = realm.Id, ResourceServerId = server.ResourceServerId, Name = permission
            }));
        var resource = new ClientAuthorizationResource($"{name}-resource", new ClientAuthorizationResourceArgs
        {
            RealmId = realm.Id, ResourceServerId = server.ResourceServerId, Name = name,
            Scopes = scopeObjects.Values.Select(scope => scope.Name).ToArray()
        });
        Role? serviceReadRole = null;
        if (name is "orders-api" or "products-api")
        {
            serviceReadRole = new Role($"{name}-service-read", new RoleArgs
            {
                RealmId = realm.Id, ClientId = server.Id, Name = "service-read"
            });
            _ = new ClientServiceAccountRole($"{name}-aggregator-read", new ClientServiceAccountRoleArgs
            {
                RealmId = realm.Id, ClientId = server.Id, Role = serviceReadRole.Name,
                ServiceAccountUserId = aggregator.ServiceAccountUserId
            });
        }
        foreach (var (permission, allowedRoles) in permissions)
        {
            var suffix = permission.Replace(':', '-');
            var policyRoles = allowedRoles.Select(role => new ClientRolePolicyRoleArgs
            {
                Id = roles[role].Id, Required = false
            }).ToList();
            if (serviceReadRole is not null && permission.EndsWith(":read", StringComparison.Ordinal))
                policyRoles.Add(new ClientRolePolicyRoleArgs { Id = serviceReadRole.Id, Required = false });
            var policy = new ClientRolePolicy($"{name}-{suffix}-roles", new ClientRolePolicyArgs
            {
                RealmId = realm.Id, ResourceServerId = server.ResourceServerId,
                Name = $"{suffix}-roles", Type = "role", DecisionStrategy = "AFFIRMATIVE",
                Roles = policyRoles.ToArray()
            });
            new ClientAuthorizationPermission($"{name}-{suffix}-permission", new ClientAuthorizationPermissionArgs
            {
                RealmId = realm.Id, ResourceServerId = server.ResourceServerId,
                Name = $"{suffix}-permission", Type = "scope", DecisionStrategy = "UNANIMOUS",
                Policies = { policy.Id }, Resources = { resource.Id }, Scopes = { scopeObjects[permission].Id }
            });
        }
    }
}
