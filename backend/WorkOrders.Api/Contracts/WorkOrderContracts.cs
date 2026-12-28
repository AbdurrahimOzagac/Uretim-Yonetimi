using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public enum WorkOrderSort { Id, Machine, Product, Priority, DueDate, Status, Progress, CreatedAt }

public class WorkOrderQuery : PageQuery
{
    // Varsayılan: en yeni iş emri en üstte.
    public WorkOrderSort Sort { get; set; } = WorkOrderSort.Id;
    public bool Desc { get; set; } = true;

    /// <summary>İş emri numarası, makine veya ürün (kod ya da ad).</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public WorkOrderStatus? Status { get; set; }
    public WorkOrderPriority? Priority { get; set; }
    public int? MachineId { get; set; }
    public int? ProductId { get; set; }

    /// <summary>Bu gün ve sonrasında açılan işler.</summary>
    [DateInRange]
    public DateOnly? CreatedFrom { get; set; }

    /// <summary>Bu gün ve öncesinde açılan işler.</summary>
    [DateInRange]
    public DateOnly? CreatedTo { get; set; }

    // Sütun filtreleri: metinler kod veya adda geçeni arar.
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Machine { get; set; }

    public int? TypeId { get; set; }

    [MaxLength(100, ErrorMessage = "Konum en fazla 100 karakter olabilir.")]
    public string? Location { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Product { get; set; }

    public int? CategoryId { get; set; }

    /// <summary>Atanan operatörün adı veya kullanıcı adı.</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Operator { get; set; }

    [DateInRange]
    public DateOnly? DueFrom { get; set; }

    [DateInRange]
    public DateOnly? DueTo { get; set; }

    /// <summary>true ise yalnızca başlayıp duraklatılmış işler.</summary>
    public bool Paused { get; set; }

    /// <summary>true ise yalnızca operatörü atanmamış açık işler.</summary>
    public bool Unassigned { get; set; }

    /// <summary>true ise yalnızca termini geçmiş açık işler.</summary>
    public bool Overdue { get; set; }

    /// <summary>true ise yalnızca bekleyen, duraklatılmış ve devam eden işler.</summary>
    public bool Open { get; set; }

    /// <summary>true ise yalnızca bana atanan işler.</summary>
    public bool AssignedToMe { get; set; }

    /// <summary>true ise yalnızca benim açtığım işler.</summary>
    public bool CreatedByMe { get; set; }
}

/// <summary>Açık işte sonradan da değiştirilebilen planlama bilgileri.</summary>
public class UpdateWorkOrderRequest
{
    public WorkOrderPriority Priority { get; set; } = WorkOrderPriority.Normal;

    [DateInRange]
    public DateOnly? DueDate { get; set; }

    [MaxLength(1000, ErrorMessage = "Not en fazla 1000 karakter olabilir.")]
    public string? Note { get; set; }
}

public class CreateWorkOrderRequest : UpdateWorkOrderRequest
{
    [Required(ErrorMessage = "Makine seçilmelidir.")]
    public int? MachineId { get; set; }

    [Required(ErrorMessage = "Ürün seçilmelidir.")]
    public int? ProductId { get; set; }

    [Required(ErrorMessage = "Hedef miktar zorunludur.")]
    [Range(1, 1_000_000_000, ErrorMessage = "Hedef miktar 1 ile 1.000.000.000 arasında olmalıdır.")]
    public int? TargetQuantity { get; set; }
}

public class AddProductionRequest : IValidatableObject
{
    /// <summary>Sağlam üretim. Yalnızca fire bildiriliyorsa 0 gönderilir.</summary>
    [Required(ErrorMessage = "Üretim miktarı zorunludur.")]
    [Range(0, 1_000_000_000, ErrorMessage = "Üretim miktarı negatif olamaz.")]
    public int? Quantity { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Fire miktarı negatif olamaz.")]
    public int ScrapQuantity { get; set; }

    public ScrapReason? ScrapReason { get; set; }

    /// <summary>İsteğe bağlı. Bağlantı kopup aynı istek tekrar gönderilirse çift kaydı önler.</summary>
    public Guid? RequestId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Quantity == 0 && ScrapQuantity == 0)
            yield return new ValidationResult("Üretim veya fire miktarı 0'dan büyük olmalıdır.", [nameof(Quantity)]);
        if (ScrapQuantity > 0 && ScrapReason is null)
            yield return new ValidationResult("Fire nedeni seçilmelidir.", [nameof(ScrapReason)]);
    }
}

public class ReportFaultRequest
{
    [Required(ErrorMessage = "Arızayı kısaca yazın.")]
    [MaxLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    public string? Note { get; set; }
}

public class ShortCloseRequest
{
    [Required(ErrorMessage = "Eksik kapatma nedeni yazılmalıdır.")]
    [MaxLength(500, ErrorMessage = "Neden en fazla 500 karakter olabilir.")]
    public string? Reason { get; set; }
}

public class AssignRequest
{
    /// <summary>Boşsa atama kaldırılır.</summary>
    public int? UserId { get; set; }
}

/// <param name="IsPaused">Bekleyen iş daha önce başlamışsa true: listede "Duraklatıldı" görünür.</param>
public record WorkOrderResponse(
    long Id,
    int MachineId, string MachineCode, string MachineName,
    int ProductId, string ProductStockCode, string ProductName, ProductUnit ProductUnit, decimal UnitProductionSeconds,
    WorkOrderPriority Priority, DateOnly? DueDate, bool IsOverdue, string? Note,
    int TargetQuantity, int ProducedQuantity, long ScrapQuantity, WorkOrderStatus Status, bool IsPaused,
    string? ShortCloseReason, int? AssignedToId, string? AssignedToName, string? CreatedByName,
    DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, DateTimeOffset? CancelledAt);

public record WorkOrderRunResponse(long Id, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, RunEndReason? EndReason);

/// <param name="CanVoid">İsteği yapan kişi bu kaydı şu anda geri alabilir mi?</param>
public record ProductionRecordResponse(
    long Id, int Quantity, int ScrapQuantity, ScrapReason? ScrapReason, string? OperatorName,
    DateTimeOffset RecordedAt, DateTimeOffset? VoidedAt, bool CanVoid);
