using Microsoft.AspNetCore.Authorization;

namespace Platform.ServiceDefaults.Authorization;

public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(permission);
