using Microsoft.AspNetCore.Mvc;
using Newsletters.Bll.Contracts;
using Newsletters.Bll.Services;
using Platform.ServiceDefaults.Authorization;

namespace Newsletters.Api.Controllers;

[ApiController]
[Route("api/users-copy")]
public sealed class UserCopiesController(INewsletterService service, CallerAccountResolver resolver) : ControllerBase
{
    [HttpGet("{userId:long}/subscriptions")]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(UserSubscriptionsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserSubscriptionsDto>> GetSubscriptions(
        long userId, CancellationToken cancellationToken)
    {
        if (!await resolver.CanAccessUserAsync(HttpContext, userId, cancellationToken))
            return Forbid();
        return Ok(await service.GetUserSubscriptionsAsync(userId, cancellationToken));
    }
}
