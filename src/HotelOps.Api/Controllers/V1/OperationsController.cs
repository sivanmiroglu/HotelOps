using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Operations;
using HotelOps.Application.Features.Reports;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

[ApiController]
[Route("api/v1/housekeeping/tasks")]
[Produces("application/json")]
[Authorize(Roles = $"{Roles.Admin},{Roles.HotelManager},{Roles.HousekeepingStaff},{Roles.Receptionist}")]
public sealed class HousekeepingController(IHousekeepingService housekeeping, IUserDirectory users, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<HousekeepingTaskDto>> GetList([FromQuery] HousekeepingTaskQuery query, CancellationToken ct) => housekeeping.GetListAsync(query, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<HousekeepingTaskDto> Create(CreateHousekeepingTaskRequest request, CancellationToken ct) => housekeeping.CreateAsync(request, ct);

    [HttpPost("{id:long}/assign")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<HousekeepingTaskDto> Assign(long id, AssignTaskRequest request, CancellationToken ct) => housekeeping.AssignAsync(id, request, ct);

    [HttpPost("{id:long}/start")]
    public Task<HousekeepingTaskDto> Start(long id, CancellationToken ct) => housekeeping.StartAsync(id, ct);

    [HttpPost("{id:long}/complete")]
    public Task<HousekeepingTaskDto> Complete(long id, CancellationToken ct) => housekeeping.CompleteAsync(id, ct);

    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<HousekeepingTaskDto> Cancel(long id, CancellationToken ct) => housekeeping.CancelAsync(id, ct);

    /// <summary>Atanabilir housekeeping personeli.</summary>
    [HttpGet("staff")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<IReadOnlyList<UserLookupDto>> Staff([FromQuery] long? hotelId, CancellationToken ct) =>
        users.GetHotelUsersInRoleAsync(hotelId ?? currentUser.HotelId ?? 0, Roles.HousekeepingStaff, ct);
}

[ApiController]
[Route("api/v1/maintenance/tickets")]
[Produces("application/json")]
[Authorize]
public sealed class MaintenanceController(IMaintenanceService maintenance) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<MaintenanceTicketDto>> GetList([FromQuery] MaintenanceTicketQuery query, CancellationToken ct) => maintenance.GetListAsync(query, ct);

    /// <summary>Arıza kaydını her personel açabilir.</summary>
    [HttpPost]
    public Task<MaintenanceTicketDto> Create(CreateMaintenanceTicketRequest request, CancellationToken ct) => maintenance.CreateAsync(request, ct);

    [HttpPost("{id:long}/start")]
    public Task<MaintenanceTicketDto> Start(long id, CancellationToken ct) => maintenance.StartAsync(id, ct);

    [HttpPost("{id:long}/resolve")]
    public Task<MaintenanceTicketDto> Resolve(long id, ResolveTicketRequest request, CancellationToken ct) => maintenance.ResolveAsync(id, request, ct);

    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<MaintenanceTicketDto> Cancel(long id, CancellationToken ct) => maintenance.CancelAsync(id, ct);
}

[ApiController]
[Route("api/v1/reports")]
[Produces("application/json")]
public sealed class ReportsController(IReportService reports) : ControllerBase
{
    [HttpGet("dashboard")]
    [Authorize(Roles = Roles.Groups.FrontOffice)]
    public Task<DashboardDto> Dashboard([FromQuery] long? hotelId, CancellationToken ct) => reports.GetDashboardAsync(hotelId, ct);

    /// <summary>Doluluk, ADR, RevPAR, iptal / no-show oranları ve günlük kırılım.</summary>
    [HttpGet("performance")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<ReportDto> Performance([FromQuery] ReportQuery query, CancellationToken ct) => reports.GetReportAsync(query, ct);
}
