using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[Route("api/work-orders")]
public class WorkOrdersController(WorkOrderService orders) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<WorkOrderResponse>> List([FromQuery] WorkOrderQuery query, CancellationToken ct) =>
        orders.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<WorkOrderResponse> Get(long id, CancellationToken ct) => orders.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<WorkOrderResponse>> Create(CreateWorkOrderRequest request, CancellationToken ct)
    {
        var order = await orders.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    /// <summary>Öncelik, termin ve notu değiştirir.</summary>
    [HttpPut("{id:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<WorkOrderResponse> Update(long id, UpdateWorkOrderRequest request, CancellationToken ct) =>
        orders.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/start")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<WorkOrderResponse> Start(long id, CancellationToken ct) => orders.StartAsync(id, ct);

    [HttpPost("{id:long}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<WorkOrderResponse> Cancel(long id, CancellationToken ct) => orders.CancelAsync(id, ct);

    [HttpGet("{id:long}/production-records")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<PagedResult<ProductionRecordResponse>> ListProduction(
        long id, [FromQuery] PageQuery query, CancellationToken ct) => orders.ListProductionAsync(id, query, ct);

    /// <summary>Üretim girer ve iş emrinin güncel hâlini döner. Tekrarlanan istekte 201 yerine 200 döner.</summary>
    [HttpPost("{id:long}/production-records")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderResponse>> AddProduction(
        long id, AddProductionRequest request, CancellationToken ct)
    {
        var (order, created) = await orders.AddProductionAsync(id, request, ct);
        return created ? CreatedAtAction(nameof(ListProduction), new { id }, order) : Ok(order);
    }

    /// <summary>Yanlış girilen üretimi geri alır; kayıt geçmişte görünmeye devam eder.</summary>
    [HttpPost("{id:long}/production-records/{recordId:long}/void")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<WorkOrderResponse> VoidProduction(long id, long recordId, CancellationToken ct) =>
        orders.VoidProductionAsync(id, recordId, ct);
}
