using HotelOps.Application.Features.Audit;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

[Authorize(Roles = Roles.Groups.Management)]
public sealed class AuditLogsController(IAuditService audit) : Controller
{
    public async Task<IActionResult> Index([FromQuery] AuditLogQuery query, CancellationToken ct) =>
        View((await audit.GetListAsync(query, ct), query));
}
