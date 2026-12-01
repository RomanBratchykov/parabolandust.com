using Pulumi.Keycloak;
using Pulumi.Keycloak.OpenId;

public static class ClientExtensions
{
    public static Client WithDefaultScopes(this Client client, Realm realm, string clientName)
    {
        _ = new ClientDefaultScopes($"{clientName}-default-scopes", new ClientDefaultScopesArgs
        {
            RealmId = realm.Id,
            ClientId = client.Id,
            DefaultScopes = { "profile", "email", "roles", "web-origins" }
        });
        return client;
    }

    public static Client WithAudienceMapper(this Client client, Realm realm, string clientName, string audience)
    {
        _ = new AudienceProtocolMapper($"{clientName}-{audience}-audience", new AudienceProtocolMapperArgs
        {
            RealmId = realm.Id,
            ClientId = client.Id,
            Name = $"{audience}-audience",
            IncludedCustomAudience = audience,
            AddToAccessToken = true
        });
        return client;
    }
}
