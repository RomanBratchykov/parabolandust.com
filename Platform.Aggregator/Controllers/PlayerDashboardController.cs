using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Platform.Aggregator.Contracts;
using Platform.Aggregator.Services;
using Platform.Aggregator.Caching;
using Platform.ServiceDefaults.Authorization;

namespace Platform.Aggregator.Controllers;

[ApiController]
[Route("api/aggregator/users")]
public sealed class PlayerDashboardController(
    PlayerDashboardCache dashboards, CallerAccountResolver resolver) : ControllerBase
{
    [HttpGet("{userId:long}/dashboard")]
    [RequirePermission(PlatformAuthorization.OrdersRead)]
    [ProducesResponseType<PlayerDashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<PlayerDashboardDto>> GetDashboard(
        [Range(1, long.MaxValue)] long userId, CancellationToken cancellationToken)
    {
        if (!await resolver.CanAccessUserAsync(HttpContext, userId, cancellationToken))
            return Forbid();
        try
        {
            var dashboard = await dashboards.GetDashboardAsync(userId, cancellationToken);
            return dashboard is null
                ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Player not found.")
                : Ok(dashboard);
        }
        catch (DashboardUnavailableException exception)
        {
            return Problem(statusCode: exception.TimedOut
                    ? StatusCodes.Status504GatewayTimeout : StatusCodes.Status503ServiceUnavailable,
                title: exception.Message);
        }
    }
}
