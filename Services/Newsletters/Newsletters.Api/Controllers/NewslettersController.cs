using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newsletters.Bll.Contracts;
using Newsletters.Bll.Services;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Authorization;

namespace Newsletters.Api.Controllers;

[ApiController]
[Route("api/newsletters")]
[Route("products")]
public sealed class NewslettersController(INewsletterService service, BusinessMetrics metrics) : ControllerBase
{
    [HttpGet]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(PagedResult<NewsletterDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<NewsletterDto>>> GetList(
        [FromQuery] NewsletterQuery query,
        [FromServices] IValidator<NewsletterQuery> validator,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(new ValidationProblemDetails(validation.ToErrorDictionary()));

        return Ok(await service.GetListAsync(query, cancellationToken));
    }

    [HttpGet("{id:long}")]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(NewsletterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsletterDto>> GetById(long id, CancellationToken cancellationToken)
        => Ok(await service.GetByIdAsync(id, cancellationToken));

    [HttpGet("{id:long}/details")]
    [RequirePermission(PlatformAuthorization.ProductsRead)]
    [ProducesResponseType(typeof(NewsletterDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsletterDetailsDto>> GetWithDetails(long id, CancellationToken cancellationToken)
        => Ok(await service.GetWithDetailsAsync(id, cancellationToken));

    [HttpPost]
    [RequirePermission(PlatformAuthorization.ProductsCreate)]
    [ProducesResponseType(typeof(NewsletterDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsletterDto>> Create(
        CreateNewsletterRequest request,
        [FromServices] IValidator<CreateNewsletterRequest> validator,
        CancellationToken cancellationToken)
    {
        using var operation = metrics.Start("newsletter.create");
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(new ValidationProblemDetails(validation.ToErrorDictionary()));

        var created = await service.CreateAsync(request, cancellationToken);
        operation.Succeed();
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(PlatformAuthorization.ProductsUpdate)]
    [ProducesResponseType(typeof(NewsletterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NewsletterDto>> Update(
        long id, UpdateNewsletterRequest request, CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "api";
        var updated = await service.UpdateAsync(id, request with { UpdatedBy = actor }, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:long}")]
    [RequirePermission(PlatformAuthorization.ProductsDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "api";
        await service.DeleteAsync(id, actor, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:long}/publish")]
    [RequirePermission(PlatformAuthorization.ProductsPublish)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(
        long id,
        PublishNewsletterRequest request,
        [FromServices] IValidator<PublishNewsletterRequest> validator,
        CancellationToken cancellationToken)
    {
        using var operation = metrics.Start("newsletter.publish");
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(new ValidationProblemDetails(validation.ToErrorDictionary()));

        await service.PublishAsync(id, request, cancellationToken);
        operation.Succeed();
        return NoContent();
    }

    [HttpGet("{id:long}/subscribers")]
    [Authorize(Policy = PlatformAuthorization.AdminOnly)]
    [ProducesResponseType(typeof(IReadOnlyList<SubscriberDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SubscriberDto>>> GetSubscribers(
        long id, [FromQuery] DateTimeOffset? since, CancellationToken cancellationToken)
        => Ok(await service.GetActiveSubscribersAsync(id, since ?? DateTimeOffset.MinValue, cancellationToken));
}
