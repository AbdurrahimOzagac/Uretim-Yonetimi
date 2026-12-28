namespace WorkOrders.Api.Entities;

public enum RunEndReason
{
    Paused,
    Fault,
    MachineStopped,
    Completed,
    ShortClosed,
    Cancelled
}

/// <summary>İşin makinede gerçekten çalıştığı aralık. EndedAt boşsa iş şu anda çalışıyor.</summary>
public class WorkOrderRun
{
    public long Id { get; set; }
    public long WorkOrderId { get; set; }
    public int MachineId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public RunEndReason? EndReason { get; set; }
}
