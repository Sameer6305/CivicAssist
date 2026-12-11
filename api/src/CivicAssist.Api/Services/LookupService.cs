using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Services;

public sealed class LookupService(CivicDbContext db)
{
    public Task<List<CategoryDto>> GetCategoriesAsync(CancellationToken ct) =>
        db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.DefaultDepartmentId))
            .ToListAsync(ct);

    public Task<List<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct) =>
        db.Departments.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Name))
            .ToListAsync(ct);

    public Task<List<StaffUserDto>> GetStaffAsync(int? departmentId, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Staff && (departmentId == null || u.DepartmentId == departmentId))
            .OrderBy(u => u.FullName)
            .Select(u => new StaffUserDto(u.Id, u.FullName, u.Email, u.DepartmentId,
                u.Department != null ? u.Department.Name : null))
            .ToListAsync(ct);
}
