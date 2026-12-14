using CivicAssist.Api.Auth;
using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Services;
using HotChocolate.Authorization;
using HotChocolate.Data.Sorting;
using HotChocolate.Resolvers;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.GraphQL;

/// <summary>
/// Read-only GraphQL API for the staff dashboard. Writes stay in REST.
/// Hot Chocolate gives every query resolver its own scoped DbContext, so root fields can run in parallel.
/// </summary>
[Authorize(Roles = [Roles.Staff])]
public sealed class Query
{
    /// <summary>
    /// Service requests with cursor paging, projection, filtering and sorting. All of it is translated
    /// by EF Core into one SQL query that selects only the requested columns.
    /// Middleware order matters: paging > projection > filtering > sorting.
    /// </summary>
    [UsePaging(IncludeTotalCount = true, DefaultPageSize = 20, MaxPageSize = 100)]
    [UseProjection]
    [UseFiltering(typeof(ServiceRequestFilterType))]
    [UseSorting(typeof(ServiceRequestSortType))]
    public IQueryable<ServiceRequest> GetRequests(CivicDbContext db, IResolverContext context)
    {
        var query = db.ServiceRequests.AsNoTracking();
        var sorting = context.GetSortingContext();
        // Reading the sorting context marks sorting as "handled by the resolver"; hand it back to the middleware.
        sorting?.Handled(false);
        // The sorting middleware appends ThenBy to an existing OrderBy, so only add the default
        // (newest first) when the client sent no 'order' argument. Paging needs a stable order.
        return sorting is { IsDefined: true }
            ? query
            : query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id);
    }

    [UseFirstOrDefault]
    [UseProjection]
    public IQueryable<ServiceRequest> GetRequestById(int id, CivicDbContext db) =>
        db.ServiceRequests.AsNoTracking().Where(r => r.Id == id);

    public IQueryable<Department> GetDepartments(CivicDbContext db) =>
        db.Departments.AsNoTracking().OrderBy(d => d.Name);

    public IQueryable<Category> GetCategories(CivicDbContext db) =>
        db.Categories.AsNoTracking().OrderBy(c => c.Name);

    /// <summary>Same numbers as GET /api/dashboard/stats (calls usp_GetDashboardStats).</summary>
    public Task<DashboardStatsDto> GetDashboardStats(
        DashboardService dashboard, DateTime? from, DateTime? to, CancellationToken ct) =>
        dashboard.GetStatsAsync(from, to, ct);
}
