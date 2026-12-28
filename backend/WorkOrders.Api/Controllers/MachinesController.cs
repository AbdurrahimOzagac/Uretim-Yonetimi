using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

// Controller yalnızca HTTP ile ilgilenir; iş kuralları MachineService içindedir.
// [ApiController], geçersiz isteği metoda hiç girmeden 400 ile reddeder.
[ApiController]
[RequirePermission(Permission.View)]
[Route("api/machines")]
public class MachinesController(MachineService machines) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<MachineResponse>> List([FromQuery] MachineQuery query, CancellationToken ct) =>
        machines.ListAsync(query, ct);

    /// <summary>Makinelerde kullanılan konumlar.</summary>
    [HttpGet("locations")]
    public Task<List<string>> ListLocations(CancellationToken ct) => machines.ListLocationsAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<MachineResponse> Get(int id, CancellationToken ct) => machines.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permission.ManageMachines)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MachineResponse>> Create(CreateMachineRequest request, CancellationToken ct)
    {
        var machine = await machines.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = machine.Id }, machine);
    }

    [HttpPut("{id:int}/status")]
    [RequirePermission(Permission.StopMachines)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<MachineResponse> UpdateStatus(int id, UpdateMachineStatusRequest request, CancellationToken ct) =>
        machines.UpdateStatusAsync(id, request, ct);

    [HttpPut("{id:int}")]
    [RequirePermission(Permission.ManageMachines)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<MachineResponse> Update(int id, SaveMachineRequest request, CancellationToken ct) =>
        machines.UpdateAsync(id, request, ct);

    [HttpGet("{id:int}/status-changes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<PagedResult<MachineStatusChangeResponse>> ListStatusChanges(
        int id, [FromQuery] StatusChangeQuery query, CancellationToken ct) => machines.ListStatusChangesAsync(id, query, ct);

    [HttpGet("{id:int}/status-summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<MachineStatusSummaryResponse> GetStatusSummary(int id, CancellationToken ct) =>
        machines.GetStatusSummaryAsync(id, ct);
}
