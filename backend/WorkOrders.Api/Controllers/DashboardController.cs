using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardResponse> Get(CancellationToken ct) => dashboard.GetAsync(ct);
}
