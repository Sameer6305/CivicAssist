using CivicAssist.Api.Auth;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CivicAssist.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class LookupsController(LookupService lookups) : ControllerBase
{
    [HttpGet("categories")]
    public Task<List<CategoryDto>> Categories(CancellationToken ct) => lookups.GetCategoriesAsync(ct);

    [HttpGet("departments")]
    public Task<List<DepartmentDto>> Departments(CancellationToken ct) => lookups.GetDepartmentsAsync(ct);

    [HttpGet("staff")]
    [Authorize(Roles = Roles.Staff)]
    public Task<List<StaffUserDto>> Staff([FromQuery] int? departmentId, CancellationToken ct) =>
        lookups.GetStaffAsync(departmentId, ct);
}
