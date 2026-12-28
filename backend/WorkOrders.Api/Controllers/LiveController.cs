using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[RequirePermission(Permission.Monitor)]
[Route("api/live")]
public class LiveController(LiveService live) : ControllerBase
{
    /// <summary>Cihaz bağlı bütün makinelerin son ölçümü.</summary>
    [HttpGet]
    public Task<LiveResponse> Get(CancellationToken ct) => live.GetAsync(ct);

    /// <summary>Tek makinenin son ölçümü ve son 24 saati.</summary>
    [HttpGet("{machineId:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<LiveDetailResponse> GetMachine(int machineId, CancellationToken ct) => live.GetMachineAsync(machineId, ct);
}
