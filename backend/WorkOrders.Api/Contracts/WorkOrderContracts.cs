using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public enum WorkOrderSort { Id, Machine, Product, Status, Progress, CreatedAt }

public class WorkOrderQuery : PageQuery
{
    // Varsayılan: en yeni iş emri en üstte.
    public WorkOrderSort Sort { get; set; } = WorkOrderSort.Id;
    public bool Desc { get; set; } = true;

    /// <summary>İş emri numarası, makine veya ürün (kod ya da ad).</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public WorkOrderStatus? Status { get; set; }
    public int? MachineId { get; set; }
    public int? ProductId { get; set; }
}

public class CreateWorkOrderRequest
{
    [Required(ErrorMessage = "Makine seçilmelidir.")]
    public int? MachineId { get; set; }

    [Required(ErrorMessage = "Ürün seçilmelidir.")]
    public int? ProductId { get; set; }

    [Required(ErrorMessage = "Hedef miktar zorunludur.")]
    [Range(1, 1_000_000_000, ErrorMessage = "Hedef miktar 1 ile 1.000.000.000 arasında olmalıdır.")]
    public int? TargetQuantity { get; set; }
}

public class AddProductionRequest
{
    [Required(ErrorMessage = "Üretim miktarı zorunludur.")]
    [Range(1, 1_000_000_000, ErrorMessage = "Üretim miktarı 1 veya daha büyük olmalıdır.")]
    public int? Quantity { get; set; }

    /// <summary>İsteğe bağlı. Bağlantı kopup aynı istek tekrar gönderilirse çift kaydı önler.</summary>
    public Guid? RequestId { get; set; }
}

public record WorkOrderResponse(
    long Id,
    int MachineId, string MachineCode, string MachineName,
    int ProductId, string ProductStockCode, string ProductName, decimal UnitProductionSeconds,
    int TargetQuantity, int ProducedQuantity, WorkOrderStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, DateTimeOffset? CancelledAt);

public record ProductionRecordResponse(long Id, int Quantity, DateTimeOffset RecordedAt);
