using Microsoft.AspNetCore.Authorization;

namespace Platform.ServiceDefaults.Authorization;

public sealed record PermissionRequirement(string Resource, string Permission) : IAuthorizationRequirement;
