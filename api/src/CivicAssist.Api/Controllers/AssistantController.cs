using CivicAssist.Api.Auth;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using CivicAssist.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CivicAssist.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class AssistantController(AiServiceClient ai) : ControllerBase
{
    private const long MaxPdfBytes = 20 * 1024 * 1024;

    /// <summary>Ask a policy question; answered from uploaded PDFs with citations.</summary>
    [HttpPost("assistant/ask")]
    [ProducesResponseType<AskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<AskResponse> Ask(AskRequest request, CancellationToken ct) =>
        ai.AskAsync(request.Question.Trim(), ct);

    [HttpGet("documents")]
    [Authorize(Roles = Roles.Staff)]
    public Task<List<DocumentDto>> ListDocuments(CancellationToken ct) => ai.ListDocumentsAsync(ct);

    [HttpPost("documents")]
    [Authorize(Roles = Roles.Staff)]
    [RequestSizeLimit(MaxPdfBytes + 1024 * 1024)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DocumentDto>> UploadDocument(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0)
            throw new BusinessRuleException("The uploaded file is empty.");
        if (file.Length > MaxPdfBytes)
            throw new BusinessRuleException("PDF must be 20 MB or smaller.");
        if (!System.IO.Path.GetExtension(file.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Only PDF files can be uploaded.");

        await using var stream = file.OpenReadStream();
        var document = await ai.UploadDocumentAsync(stream, System.IO.Path.GetFileName(file.FileName), ct);
        return StatusCode(StatusCodes.Status201Created, document);
    }
}
