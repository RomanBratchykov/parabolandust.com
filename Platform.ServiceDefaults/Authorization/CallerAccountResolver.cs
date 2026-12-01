using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Platform.ServiceDefaults.Authorization;

public sealed class CallerAccountResolver(IHttpClientFactory httpClientFactory, IConfiguration configuration)
{
    public const string ClientName = "accounts-identity";

    private string Provider => configuration["Authentication:Provider"] ?? string.Empty;

    public async Task<long?> ResolveCallerUserIdAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (httpContext.User.Identity?.IsAuthenticated != true || CallerIdentity.IsServiceClient(httpContext.User))
            return null;

        var header = httpContext.Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header) || !AuthenticationHeaderValue.TryParse(header, out var auth) ||
            !string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(auth.Parameter))
            return null;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/internal/identity/self");
        request.Headers.Authorization = auth;
        try
        {
            using var response = await httpClientFactory.CreateClient(ClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;
            var payload = await response.Content.ReadFromJsonAsync<ResolvedIdentity>(cancellationToken: cancellationToken);
            return payload?.UserId;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public async Task<bool> CanAccessUserAsync(HttpContext httpContext, long targetUserId, CancellationToken cancellationToken)
    {
        if (CallerIdentity.IsAdmin(httpContext.User, Provider))
            return true;
        if (CallerIdentity.IsServiceClient(httpContext.User))
            return false;
        var callerUserId = await ResolveCallerUserIdAsync(httpContext, cancellationToken);
        return callerUserId.HasValue && callerUserId.Value == targetUserId;
    }

    public async Task<bool> CanServiceOrOwnerReadAsync(HttpContext httpContext, long targetUserId, CancellationToken cancellationToken)
    {
        if (CallerIdentity.IsServiceClient(httpContext.User))
            return true;
        return await CanAccessUserAsync(httpContext, targetUserId, cancellationToken);
    }

    private sealed class ResolvedIdentity
    {
        [JsonPropertyName("userId")] public long UserId { get; init; }
    }
}
