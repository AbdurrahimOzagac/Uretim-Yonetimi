namespace WorkOrders.Api.Entities;

public enum WorkOrderStatus
{
    Pending,
    InProgress,
    Completed,
    Cancelled
}

public enum WorkOrderPriority
{
    Low,
    Normal,
    High,
    Urgent
}

public class WorkOrder
{
    public long Id { get; set; }

    public int MachineId { get; set; }
    public Machine Machine { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public WorkOrderPriority Priority { get; set; } = WorkOrderPriority.Normal;
    public DateOnly? DueDate { get; set; }
    public string? Note { get; set; }

    /// <summary>İşi yapması beklenen operatör. Yalnızca yönlendirir, başkasını engellemez.</summary>
    public int? AssignedToId { get; set; }
    public User? AssignedTo { get; set; }

    public int? CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    /// <summary>Oluşturulduğu andaki birim süre; ürün sonradan değişse de bu işin planı değişmez.</summary>
    public decimal UnitProductionSeconds { get; set; }

    public int TargetQuantity { get; set; }

    /// <summary>
    /// Sağlam üretim toplamı; fire dahil değildir. Her listelemede kayıtları yeniden toplamamak için
    /// burada da tutulur; yalnızca üretim kaydıyla aynı transaction içinde değişmelidir.
    /// </summary>
    public int ProducedQuantity { get; set; }

    /// <summary>Fire toplamı. Hedefe sayılmaz.</summary>
    public long ScrapQuantity { get; set; }

    public WorkOrderStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>İlk başlama anı. Bekleyen işte doluysa iş duraklatılmıştır.</summary>
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }

    /// <summary>İş hedefe ulaşmadan kapatıldıysa nedeni.</summary>
    public string? ShortCloseReason { get; set; }
}
