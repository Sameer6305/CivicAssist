using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using CivicAssist.Api.Services;
using CivicAssist.Api.Services.Triage;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Tests.Unit;

/// <summary>
/// Business logic tests on EF Core's in-memory provider (no SQL Server needed).
/// Stored-procedure paths (assign) are covered by the integration tests instead.
/// </summary>
public class RequestServiceTests : IDisposable
{
    private readonly CivicDbContext _db;
    private readonly RequestService _service;
    private readonly FakeQueue _queue = new();
    private readonly User _citizen, _otherCitizen, _staff;
    private readonly Category _category;
    private readonly Department _department;

    public RequestServiceTests()
    {
        var options = new DbContextOptionsBuilder<CivicDbContext>()
            .UseInMemoryDatabase($"requests-{Guid.NewGuid()}")
            .Options;
        _db = new CivicDbContext(options);

        _department = new Department { Name = "Public Works" };
        _category = new Category { Name = "Streetlight Outage", DefaultDepartment = _department };
        _citizen = new User { Email = "c1@test", FullName = "Citizen One", Role = UserRole.Citizen };
        _otherCitizen = new User { Email = "c2@test", FullName = "Citizen Two", Role = UserRole.Citizen };
        _staff = new User { Email = "s@test", FullName = "Staff", Role = UserRole.Staff, Department = _department };
        _db.AddRange(_department, _category, _citizen, _otherCitizen, _staff);
        _db.SaveChanges();

        _service = new RequestService(_db, _queue);
    }

    public void Dispose() => _db.Dispose();

    private sealed class FakeQueue : ITriageQueue
    {
        public List<int> Items { get; } = [];
        public void Enqueue(int requestId) => Items.Add(requestId);
        public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private static readonly CancellationToken Ct = CancellationToken.None;

    private Task<RequestDto> CreateAsync(User? citizen = null, string title = "Streetlight broken") =>
        _service.CreateAsync((citizen ?? _citizen).Id,
            new CreateRequestDto($"  {title}  ", "The light has been off for days.", "Main Street"), Ct);

    [Fact]
    public async Task Create_trims_input_starts_open_and_pending_and_writes_history()
    {
        var dto = await CreateAsync();

        Assert.Equal("Streetlight broken", dto.Title);
        Assert.Equal(RequestStatus.Open, dto.Status);
        Assert.Equal(TriageStatus.Pending, dto.TriageStatus);
        Assert.Equal("Citizen One", dto.CitizenName);

        var detail = await _service.GetDetailAsync(dto.Id, _citizen.Id, isStaff: false, Ct);
        var history = Assert.Single(detail.History);
        Assert.Equal("Created", history.Action);
    }

    [Fact]
    public async Task Create_queues_the_request_for_ai_triage()
    {
        var dto = await CreateAsync();
        Assert.Equal([dto.Id], _queue.Items);
    }

    [Fact]
    public async Task Requeue_sets_pending_audits_and_queues_but_not_twice()
    {
        var dto = await CreateAsync();
        var request = await _db.ServiceRequests.FindAsync([dto.Id], Ct);
        request!.TriageStatus = TriageStatus.Failed;
        await _db.SaveChangesAsync(Ct);

        var requeued = await _service.RequeueTriageAsync(dto.Id, _staff.Id, Ct);

        Assert.Equal(TriageStatus.Pending, requeued.TriageStatus);
        Assert.Equal([dto.Id, dto.Id], _queue.Items);
        await Assert.ThrowsAsync<ConflictException>(() => _service.RequeueTriageAsync(dto.Id, _staff.Id, Ct));
    }

    [Fact]
    public async Task Citizens_only_see_their_own_requests_staff_see_all()
    {
        await CreateAsync(_citizen, "Mine one");
        await CreateAsync(_citizen, "Mine two");
        await CreateAsync(_otherCitizen, "Someone else's");

        var mine = await _service.ListAsync(new RequestQuery(), _citizen.Id, isStaff: false, Ct);
        var all = await _service.ListAsync(new RequestQuery(), _staff.Id, isStaff: true, Ct);

        Assert.Equal(2, mine.Total);
        Assert.All(mine.Items, r => Assert.Equal(_citizen.Id, r.CitizenId));
        Assert.Equal(3, all.Total);
    }

    [Fact]
    public async Task List_pages_newest_first()
    {
        for (var i = 1; i <= 5; i++) await CreateAsync(title: $"Request number {i}");

        var page2 = await _service.ListAsync(new RequestQuery { Page = 2, PageSize = 2 }, _staff.Id, true, Ct);

        Assert.Equal(5, page2.Total);
        Assert.Equal(["Request number 3", "Request number 2"], page2.Items.Select(r => r.Title));
    }

    [Fact]
    public async Task Citizen_gets_not_found_for_someone_elses_request()
    {
        var other = await CreateAsync(_otherCitizen);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.GetDetailAsync(other.Id, _citizen.Id, isStaff: false, Ct));
    }

    [Fact]
    public async Task Resolving_sets_resolved_at_and_audits_the_change()
    {
        var dto = await CreateAsync();

        var resolved = await _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.Resolved, "Fixed"), _staff.Id, Ct);

        Assert.Equal(RequestStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ResolvedAt);
        var detail = await _service.GetDetailAsync(dto.Id, _staff.Id, true, Ct);
        var change = detail.History.Last();
        Assert.Equal(("StatusChanged", "Open", "Resolved", "Fixed"), (change.Action, change.OldValue, change.NewValue, change.Note));
    }

    [Fact]
    public async Task Reopening_clears_resolved_at()
    {
        var dto = await CreateAsync();
        await _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.Resolved, null), _staff.Id, Ct);

        var reopened = await _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.InProgress, null), _staff.Id, Ct);

        Assert.Null(reopened.ResolvedAt);
    }

    [Fact]
    public async Task Invalid_transition_is_a_business_rule_violation_and_same_status_is_a_conflict()
    {
        var dto = await CreateAsync();
        await _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.Closed, null), _staff.Id, Ct);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.InProgress, null), _staff.Id, Ct));
        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.UpdateStatusAsync(dto.Id, new UpdateStatusDto(RequestStatus.Closed, null), _staff.Id, Ct));
    }

    [Fact]
    public async Task Update_status_of_missing_request_is_not_found() =>
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.UpdateStatusAsync(999, new UpdateStatusDto(RequestStatus.Resolved, null), _staff.Id, Ct));

    [Fact]
    public async Task Classify_sets_fields_marks_manual_and_audits_only_changes()
    {
        var dto = await CreateAsync();

        var classified = await _service.ClassifyAsync(dto.Id,
            new ClassificationDto(_category.Id, Priority.High, _department.Id, "Checked on site"), _staff.Id, Ct);

        Assert.Equal(("Streetlight Outage", Priority.High, "Public Works", TriageStatus.Manual),
            (classified.CategoryName, classified.Priority, classified.DepartmentName, classified.TriageStatus));

        // Same values again: nothing new to audit
        await _service.ClassifyAsync(dto.Id, new ClassificationDto(_category.Id, Priority.High, _department.Id, null), _staff.Id, Ct);
        var actions = (await _service.GetDetailAsync(dto.Id, _staff.Id, true, Ct)).History.Select(h => h.Action);
        Assert.Equal(["Created", "CategoryChanged", "PriorityChanged", "DepartmentChanged"], actions);
    }

    [Fact]
    public async Task Classify_rejects_unknown_category_or_department()
    {
        var dto = await CreateAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.ClassifyAsync(dto.Id, new ClassificationDto(999, Priority.Low, _department.Id, null), _staff.Id, Ct));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.ClassifyAsync(dto.Id, new ClassificationDto(_category.Id, Priority.Low, 999, null), _staff.Id, Ct));
    }
}
