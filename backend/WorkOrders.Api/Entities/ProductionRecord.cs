namespace WorkOrders.Api.Entities;

public enum ScrapReason
{
    Material,
    MachineFault,
    Setup,
    OperatorError,
    OutOfTolerance,
    Other
}

public class ProductionRecord
{
    public long Id { get; set; }

    public long WorkOrderId { get; set; }
    public WorkOrder WorkOrder { get; set; } = null!;

    /// <summary>Sağlam üretim. Yalnızca fire bildiriliyorsa 0 olabilir.</summary>
    public int Quantity { get; set; }

    public int ScrapQuantity { get; set; }
    public ScrapReason? ScrapReason { get; set; }

    /// <summary>Girişi yapan hesap. Hesaplardan önceki kayıtlarda boştur, yalnızca elle yazılan ad vardır.</summary>
    public int? RecordedById { get; set; }
    public string? OperatorName { get; set; }

    public DateTimeOffset RecordedAt { get; set; }

    /// <summary>Girildiği andaki vardiya günü ve numarası; ayar sonradan değişse de aynı kalır.</summary>
    public DateOnly Day { get; set; }
    public short Shift { get; set; }

    /// <summary>Yanlış giriş silinmez, geri alınır; kayıt geçmişte görünür ama toplamlara katılmaz.</summary>
    public DateTimeOffset? VoidedAt { get; set; }

    /// <summary>İstemcinin ürettiği numara; aynı istek tekrar gelirse ikinci kez sayılmaz.</summary>
    public Guid? RequestId { get; set; }
}
