using Pulumi;
using Pulumi.Keycloak;
using Pulumi.Keycloak.OpenId;

public static class ClientFactory
{
    public static Client CreatePublicCodeClient(Realm realm, string clientId, string[] redirectUris)
        => new(clientId, new ClientArgs
        {
            RealmId = realm.Id,
            ClientId = clientId,
            Name = clientId,
            Enabled = true,
            AccessType = "PUBLIC",
            StandardFlowEnabled = true,
            ServiceAccountsEnabled = false,
            DirectAccessGrantsEnabled = false,
            ValidRedirectUris = redirectUris,
            PkceCodeChallengeMethod = "S256"
        });

    public static Client CreateConfidentialM2MClient(Realm realm, string clientId, Input<string> secret)
        => new(clientId, new ClientArgs
        {
            RealmId = realm.Id,
            ClientId = clientId,
            Name = clientId,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            ServiceAccountsEnabled = true,
            DirectAccessGrantsEnabled = false,
            ClientSecret = secret
        });
}
