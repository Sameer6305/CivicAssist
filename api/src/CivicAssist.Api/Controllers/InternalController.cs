using System.Text.RegularExpressions;
using CivicAssist.Api.Auth;
using CivicAssist.Api.Data;
using CivicAssist.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Controllers;

/// <summary>
/// Read-only lookups for the AI triage agent's tools. Not for browsers: no JWT, only the service key.
/// </summary>
[ApiController]
[Route("api/internal")]
[AllowAnonymous]
[RequireServiceKey]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed partial class InternalController(CivicDbContext db) : ControllerBase
{
    [GeneratedRegex(@"[a-z0-9]{4,}")]
    private static partial Regex Word();

    private static readonly HashSet<string> StopWords =
        ["that", "this", "with", "from", "have", "been", "near", "there", "their", "since", "about", "please", "road"];

    [HttpGet("categories")]
    public Task<List<AgentCategoryDto>> Categories(CancellationToken ct) =>
        db.Categories.AsNoTracking().OrderBy(c => c.Id)
            .Select(c => new AgentCategoryDto(c.Id, c.Name, c.DefaultDepartmentId, c.DefaultDepartment.Name))
            .ToListAsync(ct);

    [HttpGet("departments")]
    public Task<List<DepartmentDto>> Departments(CancellationToken ct) =>
        db.Departments.AsNoTracking().OrderBy(d => d.Id)
            .Select(d => new DepartmentDto(d.Id, d.Name))
            .ToListAsync(ct);

    /// <summary>
    /// Already-classified requests that share words with the text. Simple keyword overlap over recent requests:
    /// good enough for an MVP; a production system would use full-text search or embeddings.
    /// </summary>
    [HttpGet("requests/similar")]
    public async Task<List<SimilarRequestDto>> Similar([FromQuery] string text, [FromQuery] int limit = 5, CancellationToken ct = default)
    {
        var words = Word().Matches(text.ToLowerInvariant()).Select(m => m.Value).Where(w => !StopWords.Contains(w)).ToHashSet();
        if (words.Count == 0) return [];

        var candidates = await db.ServiceRequests.AsNoTracking()
            .Where(r => r.CategoryId != null)
            .OrderByDescending(r => r.CreatedAt)
            .Take(300)
            .Select(r => new SimilarRequestDto(r.Id, r.Title, r.CategoryId!.Value, r.Category!.Name, r.Priority,
                r.DepartmentId, r.Department != null ? r.Department.Name : null))
            .ToListAsync(ct);

        return candidates
            .Select(c => (Request: c, Score: Word().Matches(c.Title.ToLowerInvariant()).Count(m => words.Contains(m.Value))))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(Math.Clamp(limit, 1, 10))
            .Select(x => x.Request)
            .ToList();
    }
}
