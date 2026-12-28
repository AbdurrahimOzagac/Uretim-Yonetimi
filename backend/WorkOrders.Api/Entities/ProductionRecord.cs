namespace WorkOrders.Api.Entities;

public class ProductionRecord
{
    public long Id { get; set; }

    public long WorkOrderId { get; set; }
    public WorkOrder WorkOrder { get; set; } = null!;

    public int Quantity { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    /// <summary>İstemcinin ürettiği numara; aynı istek tekrar gelirse ikinci kez sayılmaz.</summary>
    public Guid? RequestId { get; set; }
}
