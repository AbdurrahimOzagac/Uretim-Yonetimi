using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[RequirePermission(Permission.ViewReports)]
[Route("api/dashboard")]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardResponse> Get(CancellationToken ct) => dashboard.GetAsync(ct);

    /// <summary>Tarih aralığındaki günlük üretim, fire ve fire nedenleri.</summary>
    [HttpGet("production")]
    public Task<ProductionReportResponse> GetProduction([FromQuery] ProductionReportQuery query, CancellationToken ct) =>
        dashboard.GetProductionAsync(query, ct);
}
