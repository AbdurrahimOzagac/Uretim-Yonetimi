namespace WorkOrders.Api.Entities;

public enum WorkOrderStatus
{
    Pending,
    InProgress,
    Completed,
    Cancelled
}

public class WorkOrder
{
    public long Id { get; set; }

    public int MachineId { get; set; }
    public Machine Machine { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int TargetQuantity { get; set; }

    /// <summary>
    /// Üretim kayıtlarının toplamı. Her listelemede kayıtları yeniden toplamamak için
    /// burada da tutulur; yalnızca üretim kaydıyla aynı transaction içinde değişmelidir.
    /// </summary>
    public int ProducedQuantity { get; set; }

    public WorkOrderStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
}
