using System.Linq.Expressions;
using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Services;

public sealed class RequestService(CivicDbContext db)
{
    /// <summary>Server-side projection: EF translates this into a single SELECT with JOINs.</summary>
    public static readonly Expression<Func<ServiceRequest, RequestDto>> ToDto = r => new RequestDto(
        r.Id, r.Title, r.Description, r.Location, r.Status, r.Priority, r.TriageStatus,
        r.CategoryId, r.Category != null ? r.Category.Name : null,
        r.DepartmentId, r.Department != null ? r.Department.Name : null,
        r.CitizenId, r.Citizen.FullName,
        r.AssignedToUserId, r.AssignedTo != null ? r.AssignedTo.FullName : null,
        r.CreatedAt, r.UpdatedAt, r.ResolvedAt);

    public async Task<RequestDto> CreateAsync(int citizenId, CreateRequestDto dto, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var request = new ServiceRequest
        {
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Location = dto.Location.Trim(),
            CitizenId = citizenId,
            Status = RequestStatus.Open,
            TriageStatus = TriageStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
        request.History.Add(new RequestHistory
        {
            Action = "Created",
            NewValue = nameof(RequestStatus.Open),
            ChangedByUserId = citizenId,
            CreatedAt = now
        });

        db.ServiceRequests.Add(request);
        await db.SaveChangesAsync(ct);

        return await GetDtoAsync(request.Id, ct);
    }

    public async Task<PagedResult<RequestDto>> ListAsync(RequestQuery q, int userId, bool isStaff, CancellationToken ct)
    {
        var query = db.ServiceRequests.AsNoTracking();

        if (!isStaff)
            query = query.Where(r => r.CitizenId == userId);
        if (q.Status is { } status)
            query = query.Where(r => r.Status == status);
        if (q.DepartmentId is { } departmentId)
            query = query.Where(r => r.DepartmentId == departmentId);
        if (q.Priority is { } priority)
            query = query.Where(r => r.Priority == priority);
        if (q.AssignedToUserId is { } assigneeId)
            query = query.Where(r => r.AssignedToUserId == assigneeId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .Select(ToDto)
            .ToListAsync(ct);

        return new PagedResult<RequestDto>(items, total, q.Page, q.PageSize);
    }

    public async Task<RequestDetailDto> GetDetailAsync(int id, int userId, bool isStaff, CancellationToken ct)
    {
        var dto = await db.ServiceRequests.AsNoTracking()
            .Where(r => r.Id == id && (isStaff || r.CitizenId == userId))
            .Select(ToDto)
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Service request {id} was not found.");

        var history = await db.RequestHistory.AsNoTracking()
            .Where(h => h.RequestId == id)
            .OrderBy(h => h.Id) // identity order = insert order; app and DB clocks can differ

            .Select(h => new HistoryDto(h.Id, h.Action, h.OldValue, h.NewValue,
                h.ChangedByUserId, h.ChangedBy != null ? h.ChangedBy.FullName : null, h.Note, h.CreatedAt))
            .ToListAsync(ct);

        return new RequestDetailDto(dto, history);
    }

    public async Task<RequestDto> UpdateStatusAsync(int id, UpdateStatusDto dto, int staffId, CancellationToken ct)
    {
        var request = await FindAsync(id, ct);
        var target = dto.Status!.Value;

        if (request.Status == target)
            throw new ConflictException($"Request is already {target}.");
        if (!RequestWorkflow.CanTransition(request.Status, target))
            throw new BusinessRuleException($"Cannot change status from {request.Status} to {target}.");

        var now = DateTime.UtcNow;
        request.History.Add(new RequestHistory
        {
            Action = "StatusChanged",
            OldValue = request.Status.ToString(),
            NewValue = target.ToString(),
            ChangedByUserId = staffId,
            Note = dto.Note,
            CreatedAt = now
        });

        request.Status = target;
        request.UpdatedAt = now;
        request.ResolvedAt = target switch
        {
            RequestStatus.Resolved => now,
            RequestStatus.Closed => request.ResolvedAt ?? now,
            _ => null
        };

        await db.SaveChangesAsync(ct);
        return await GetDtoAsync(id, ct);
    }

    /// <summary>Assignment goes through the usp_AssignRequest stored procedure (transaction + audit row).</summary>
    public async Task<RequestDto> AssignAsync(int id, AssignRequestDto dto, int staffId, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlAsync(
                $"EXEC dbo.usp_AssignRequest @RequestId = {id}, @AssigneeUserId = {dto.AssigneeUserId!.Value}, @ChangedByUserId = {staffId}, @Note = {dto.Note}",
                ct);
        }
        catch (SqlException ex) when (ex.Number is 50001 or 50002 or 50003)
        {
            throw ex.Number switch
            {
                50001 => new NotFoundException(ex.Message),
                50002 => new ConflictException(ex.Message),
                _ => new BusinessRuleException(ex.Message)
            };
        }

        return await GetDtoAsync(id, ct);
    }

    /// <summary>Staff sets (or overrides) category, priority and department.</summary>
    public async Task<RequestDto> ClassifyAsync(int id, ClassificationDto dto, int staffId, CancellationToken ct)
    {
        var request = await FindAsync(id, ct);
        var categoryId = dto.CategoryId!.Value;
        var departmentId = dto.DepartmentId!.Value;
        var priority = dto.Priority!.Value;

        if (!await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            throw new BusinessRuleException($"Category {categoryId} does not exist.");
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId, ct))
            throw new BusinessRuleException($"Department {departmentId} does not exist.");

        var now = DateTime.UtcNow;
        void Audit(string action, object? oldValue, object newValue)
        {
            if (Equals(oldValue, newValue)) return;
            request.History.Add(new RequestHistory
            {
                Action = action,
                OldValue = oldValue?.ToString(),
                NewValue = newValue.ToString(),
                ChangedByUserId = staffId,
                Note = dto.Note,
                CreatedAt = now
            });
        }

        Audit("CategoryChanged", request.CategoryId, categoryId);
        Audit("PriorityChanged", request.Priority, priority);
        Audit("DepartmentChanged", request.DepartmentId, departmentId);

        request.CategoryId = categoryId;
        request.Priority = priority;
        request.DepartmentId = departmentId;
        request.TriageStatus = TriageStatus.Manual;
        request.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        return await GetDtoAsync(id, ct);
    }

    private async Task<ServiceRequest> FindAsync(int id, CancellationToken ct) =>
        await db.ServiceRequests.SingleOrDefaultAsync(r => r.Id == id, ct)
        ?? throw new NotFoundException($"Service request {id} was not found.");

    private Task<RequestDto> GetDtoAsync(int id, CancellationToken ct) =>
        db.ServiceRequests.AsNoTracking().Where(r => r.Id == id).Select(ToDto).SingleAsync(ct);
}
