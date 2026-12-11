using CivicAssist.Api.Auth;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CivicAssist.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.Staff)]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet("stats")]
    [ProducesResponseType<DashboardStatsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DashboardStatsDto>> Stats(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        if (from is not null && to is not null && from >= to)
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Business rule violated", detail: "'from' must be earlier than 'to'.");

        return await dashboard.GetStatsAsync(from, to, ct);
    }
}
