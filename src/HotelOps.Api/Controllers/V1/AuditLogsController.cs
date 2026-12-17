using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Audit;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

[ApiController]
[Route("api/v1/audit-logs")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.Management)]
public sealed class AuditLogsController(IAuditService audit) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditLogDto>> GetList([FromQuery] AuditLogQuery query, CancellationToken ct) => audit.GetListAsync(query, ct);
}
