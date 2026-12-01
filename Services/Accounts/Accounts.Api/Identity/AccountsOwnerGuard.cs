using System.Security.Claims;
using Accounts.Bll;
using Platform.ServiceDefaults.Authorization;

namespace Accounts.Api.Identity;

public sealed class AccountsOwnerGuard(IdentityLinkService links, IConfiguration configuration)
{
    private string Provider => configuration["Authentication:Provider"] ?? string.Empty;

    public bool IsAdmin(ClaimsPrincipal caller) => CallerIdentity.IsAdmin(caller, Provider);

    public bool IsManagerOrAdmin(ClaimsPrincipal caller) =>
        IsAdmin(caller) ||
        (Provider == "Keycloak" && (caller.IsInRole("manager") || CallerIdentity.HasKeycloakRealmRole(caller, "manager")));

    public async Task<long?> ResolveCallerUserIdAsync(ClaimsPrincipal caller, CancellationToken cancellationToken)
    {
        if (!CallerIdentity.TryGetIssuerAndSubject(caller, out var issuer, out var subject))
            return null;
        return await links.ResolveAsync(issuer, subject, cancellationToken);
    }

    public async Task<bool> CanAccessUserAsync(ClaimsPrincipal caller, long targetUserId, CancellationToken cancellationToken)
    {
        if (IsAdmin(caller))
            return true;
        if (CallerIdentity.IsServiceClient(caller))
            return false;
        var callerUserId = await ResolveCallerUserIdAsync(caller, cancellationToken);
        return callerUserId.HasValue && callerUserId.Value == targetUserId;
    }

    public async Task<bool> CanServiceOrOwnerReadAsync(ClaimsPrincipal caller, long targetUserId, CancellationToken cancellationToken)
    {
        if (CallerIdentity.IsServiceClient(caller))
            return true;
        return await CanAccessUserAsync(caller, targetUserId, cancellationToken);
    }
}
