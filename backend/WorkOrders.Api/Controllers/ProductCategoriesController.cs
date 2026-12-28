using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[RequirePermission(Permission.View)]
[Route("api/product-categories")]
public class ProductCategoriesController(ProductCategoryService categories) : ControllerBase
{
    [HttpGet]
    public Task<List<DefinitionResponse>> List(CancellationToken ct) => categories.ListAsync(ct);

    [HttpPost]
    [RequirePermission(Permission.Plan)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DefinitionResponse> Create(SaveDefinitionRequest request, CancellationToken ct) => categories.CreateAsync(request, ct);

    [HttpPut("{id:int}")]
    [RequirePermission(Permission.Plan)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DefinitionResponse> Rename(int id, SaveDefinitionRequest request, CancellationToken ct) =>
        categories.RenameAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    [RequirePermission(Permission.Plan)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await categories.DeleteAsync(id, ct);
        return NoContent();
    }
}
