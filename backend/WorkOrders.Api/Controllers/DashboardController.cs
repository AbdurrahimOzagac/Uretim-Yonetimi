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

    /// <summary>Bütün makinelerin şu anki durumu ve üzerindeki iş.</summary>
    [HttpGet("machines")]
    public Task<List<MachineBoardResponse>> GetMachines(CancellationToken ct) => dashboard.GetMachineBoardAsync(ct);
}

[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService reports, FactoryClock clock) : ControllerBase
{
    /// <summary>Tanımlı vardiyalar; rapor filtresi için.</summary>
    [HttpGet("shifts")]
    [RequirePermission(Permission.ViewReports)]
    public IEnumerable<ShiftSetting> GetShifts() => clock.Shifts;

    /// <summary>Üretim, fire, duruş ve OEE; önceki aynı uzunluktaki dönemle birlikte.</summary>
    [HttpGet]
    [RequirePermission(Permission.ViewReports)]
    public Task<ReportResponse> Get([FromQuery] ReportQuery query, CancellationToken ct) => reports.GetAsync(query, ct);

    /// <summary>Operatörler, farklı ürünler adil karşılaştırılsın diye standart süreyle ölçülür.</summary>
    [HttpGet("operators")]
    [RequirePermission(Permission.CompareOperators)]
    public Task<List<OperatorReportResponse>> GetOperators([FromQuery] ReportQuery query, CancellationToken ct) =>
        reports.GetOperatorsAsync(query, ct);
}
