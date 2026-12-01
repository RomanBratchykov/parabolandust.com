using Accounts.Api.Identity;
using Accounts.Bll;
using Accounts.Bll.Contracts;
using Microsoft.AspNetCore.Mvc;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Authorization;

namespace Accounts.Api.Controllers;

[ApiController]
[Route("api/donations")]
[Route("orders")]
public sealed class DonationsController(IAccountsService accountsService, AccountsOwnerGuard guard, BusinessMetrics metrics) : ControllerBase
{
    [HttpGet]
    [RequirePermission(PlatformAuthorization.OrdersRead)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (!guard.IsManagerOrAdmin(User))
        {
            var callerId = await guard.ResolveCallerUserIdAsync(User, cancellationToken);
            return Ok(new { ownerUserId = callerId, items = Array.Empty<DonationResponse>() });
        }
        return Ok(new { items = Array.Empty<DonationResponse>() });
    }

    [HttpGet("{donationId:long}")]
    [RequirePermission(PlatformAuthorization.OrdersRead)]
    [ProducesResponseType<DonationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DonationResponse>> Get(long donationId, CancellationToken cancellationToken)
    {
        var donation = await accountsService.GetDonationAsync(donationId, cancellationToken);
        if (donation is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Resource not found", detail: $"Donation {donationId} was not found.");
        if (!guard.IsManagerOrAdmin(User))
        {
            var callerId = await guard.ResolveCallerUserIdAsync(User, cancellationToken);
            if (!callerId.HasValue || donation.UserId != callerId.Value)
                return Forbid();
        }
        return Ok(donation);
    }

    [HttpPost]
    [RequirePermission(PlatformAuthorization.OrdersCreate)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateDonationRequest request, CancellationToken cancellationToken)
    {
        if (!guard.IsManagerOrAdmin(User))
        {
            var callerId = await guard.ResolveCallerUserIdAsync(User, cancellationToken);
            if (!callerId.HasValue || (request.UserId.HasValue && request.UserId.Value != callerId.Value))
                return Forbid();
        }
        using var operation = metrics.Start("donation.create");
        var donationId = await accountsService.CreateDonationAsync(request, cancellationToken);
        operation.Succeed();
        return CreatedAtAction(nameof(Get), new { donationId }, new { donationId });
    }

    [HttpPut("{donationId:long}")]
    [RequirePermission(PlatformAuthorization.OrdersUpdate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(long donationId, UpdateDonationRequest request, CancellationToken cancellationToken)
    {
        if (!guard.IsManagerOrAdmin(User))
        {
            var existing = await accountsService.GetDonationAsync(donationId, cancellationToken);
            var callerId = await guard.ResolveCallerUserIdAsync(User, cancellationToken);
            if (existing is null || !callerId.HasValue || existing.UserId != callerId.Value)
                return Forbid();
        }
        await accountsService.UpdateDonationAsync(donationId, request, cancellationToken);
        return Ok(new { donationId, updated = true });
    }

    [HttpDelete("{donationId:long}")]
    [RequirePermission(PlatformAuthorization.OrdersDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long donationId, CancellationToken cancellationToken)
    {
        await accountsService.DeleteDonationAsync(donationId, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{donationId:long}/status")]
    [RequirePermission(PlatformAuthorization.OrdersApprove)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(long donationId, ChangeDonationStatusRequest request, CancellationToken cancellationToken)
    {
        using var operation = metrics.Start("donation.status.change");
        await accountsService.ChangeDonationStatusAsync(donationId, request, cancellationToken);
        operation.Succeed();
        return NoContent();
    }

    [HttpPost("{donationId:long}/approve")]
    [RequirePermission(PlatformAuthorization.OrdersApprove)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(long donationId, [FromQuery] long expectedRowVersion, CancellationToken cancellationToken)
    {
        using var operation = metrics.Start("donation.status.change");
        await accountsService.ChangeDonationStatusAsync(donationId,
            new ChangeDonationStatusRequest { Status = "approved", ExpectedRowVersion = expectedRowVersion }, cancellationToken);
        operation.Succeed();
        return Ok(new { donationId, status = "approved" });
    }
}
