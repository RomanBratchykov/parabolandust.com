using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Platform.ServiceDefaults.Authorization;

public static class CallerIdentity
{
    public static bool TryGetIssuerAndSubject(ClaimsPrincipal user, out string issuer, out string subject)
    {
        issuer = SingleClaim(user, "iss") ?? string.Empty;
        subject = SingleClaim(user, "sub") ?? string.Empty;
        return !string.IsNullOrWhiteSpace(issuer) && !string.IsNullOrWhiteSpace(subject) &&
            Encoding.UTF8.GetByteCount(issuer) <= 1024 && Encoding.UTF8.GetByteCount(subject) <= 512;
    }

    public static bool IsServiceClient(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return false;
        var hasSub = user.FindAll("sub").Any(c => !string.IsNullOrWhiteSpace(c.Value));
        if (hasSub)
            return false;
        return user.FindAll("client_id").Any(c => !string.IsNullOrWhiteSpace(c.Value)) ||
               user.FindAll("azp").Any(c => !string.IsNullOrWhiteSpace(c.Value));
    }

    public static bool IsAdmin(ClaimsPrincipal user, string? provider)
    {
        if (user.Identity?.IsAuthenticated != true)
            return false;
        if (string.Equals(provider, "Keycloak", StringComparison.Ordinal))
            return user.IsInRole("admin") || HasKeycloakRealmRole(user, "admin");
        return user.IsInRole("Admin");
    }

    public static bool HasScope(ClaimsPrincipal user, params string[] acceptedScopes)
    {
        if (user.Identity?.IsAuthenticated != true)
            return false;
        foreach (var claim in user.FindAll("scope"))
        {
            foreach (var part in claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (acceptedScopes.Contains(part, StringComparer.Ordinal))
                    return true;
            }
        }
        return false;
    }

    public static bool HasKeycloakRealmRole(ClaimsPrincipal user, string role)
    {
        foreach (var claim in user.FindAll("realm_access"))
        {
            if (claim.Value.Length > 16384)
                continue;
            try
            {
                using var doc = JsonDocument.Parse(claim.Value);
                if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                    !doc.RootElement.TryGetProperty("roles", out var roles) ||
                    roles.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var entry in roles.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.String &&
                        string.Equals(entry.GetString(), role, StringComparison.Ordinal))
                        return true;
                }
            }
            catch (JsonException)
            {
                // Ignore malformed realm_access claims; fail closed.
            }
        }
        return false;
    }

    private static string? SingleClaim(ClaimsPrincipal user, string type)
    {
        var claims = user.FindAll(type).Take(2).ToArray();
        return claims.Length == 1 ? claims[0].Value : null;
    }
}
