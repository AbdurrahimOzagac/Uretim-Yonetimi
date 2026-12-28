namespace WorkOrders.Api.Entities;

public enum AuditSubject
{
    WorkOrder,
    Machine,
    Product,
    User,
    MachineType,
    ProductCategory
}

public enum AuditAction
{
    Created,
    Updated,
    Started,
    Paused,
    FaultReported,
    ShortClosed,
    Cancelled,
    Assigned,
    ProductionVoided,
    StatusChanged,
    PasswordReset,
    PasswordChanged,
    Deleted
}

/// <summary>Kim, neyi, ne zaman değiştirdi. Yalnızca eklenir; değiştiren veya silen bir adres yoktur.</summary>
public class AuditEntry
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public int UserId { get; set; }

    /// <summary>İşlem anındaki ad; hesap adı sonradan değişse de geçmiş aynı kalır.</summary>
    public required string UserName { get; set; }

    public AuditAction Action { get; set; }
    public AuditSubject Subject { get; set; }
    public long SubjectId { get; set; }
    public required string SubjectLabel { get; set; }

    /// <summary>Değişen alanlar: {"priority": {"old": "Normal", "new": "Urgent"}}</summary>
    public string? Changes { get; set; }
}
