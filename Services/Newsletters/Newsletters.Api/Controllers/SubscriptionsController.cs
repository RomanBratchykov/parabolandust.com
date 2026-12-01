using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Newsletters.Bll.Contracts;
using Newsletters.Bll.Services;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Authorization;

namespace Newsletters.Api.Controllers;

[ApiController]
[Route("api/subscriptions")]
public sealed class SubscriptionsController(
    ISubscriptionService service, CallerAccountResolver resolver, BusinessMetrics metrics) : ControllerBase
{
    [HttpGet("{id:long}")]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(SubscriptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionDto>> GetById(long id, CancellationToken cancellationToken)
    {
        var subscription = await service.GetByIdAsync(id, cancellationToken);
        if (!await resolver.CanAccessUserAsync(HttpContext, subscription.UserId, cancellationToken))
            return Forbid();
        return Ok(subscription);
    }

    [HttpPost]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(SubscriptionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubscriptionDto>> Create(
        CreateSubscriptionRequest request,
        [FromServices] IValidator<CreateSubscriptionRequest> validator,
        CancellationToken cancellationToken)
    {
        if (!await resolver.CanAccessUserAsync(HttpContext, request.UserId, cancellationToken))
            return Forbid();
        using var operation = metrics.Start("subscription.create");
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(new ValidationProblemDetails(validation.ToErrorDictionary()));

        var created = await service.CreateAsync(request, cancellationToken);
        operation.Succeed();
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
