using CivicAssist.Api.Auth;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CivicAssist.Api.Controllers;

[ApiController]
[Route("api/requests")]
[Authorize]
public sealed class RequestsController(RequestService requests) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = Roles.Citizen)]
    [ProducesResponseType<RequestDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RequestDto>> Create(CreateRequestDto dto, CancellationToken ct)
    {
        var created = await requests.CreateAsync(User.GetUserId(), dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet]
    public Task<PagedResult<RequestDto>> List([FromQuery] RequestQuery query, CancellationToken ct) =>
        requests.ListAsync(query, User.GetUserId(), User.IsStaff(), ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<RequestDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RequestDetailDto> GetById(int id, CancellationToken ct) =>
        requests.GetDetailAsync(id, User.GetUserId(), User.IsStaff(), ct);

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<RequestDto> UpdateStatus(int id, UpdateStatusDto dto, CancellationToken ct) =>
        requests.UpdateStatusAsync(id, dto, User.GetUserId(), ct);

    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<RequestDto> Assign(int id, AssignRequestDto dto, CancellationToken ct) =>
        requests.AssignAsync(id, dto, User.GetUserId(), ct);

    [HttpPost("{id:int}/triage")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<RequestDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RequestDto>> RequeueTriage(int id, CancellationToken ct) =>
        Accepted(await requests.RequeueTriageAsync(id, User.GetUserId(), ct));

    [HttpPut("{id:int}/classification")]
    [Authorize(Roles = Roles.Staff)]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<RequestDto> Classify(int id, ClassificationDto dto, CancellationToken ct) =>
        requests.ClassifyAsync(id, dto, User.GetUserId(), ct);
}
