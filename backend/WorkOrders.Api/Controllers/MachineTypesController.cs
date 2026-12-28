using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[RequirePermission(Permission.View)]
[Route("api/machine-types")]
public class MachineTypesController(MachineTypeService types) : ControllerBase
{
    [HttpGet]
    public Task<List<DefinitionResponse>> List(CancellationToken ct) => types.ListAsync(ct);

    [HttpPost]
    [RequirePermission(Permission.ManageMachines)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DefinitionResponse> Create(SaveDefinitionRequest request, CancellationToken ct) => types.CreateAsync(request, ct);

    [HttpPut("{id:int}")]
    [RequirePermission(Permission.ManageMachines)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DefinitionResponse> Rename(int id, SaveDefinitionRequest request, CancellationToken ct) =>
        types.RenameAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    [RequirePermission(Permission.ManageMachines)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await types.DeleteAsync(id, ct);
        return NoContent();
    }
}
