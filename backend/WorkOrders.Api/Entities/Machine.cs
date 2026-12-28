namespace WorkOrders.Api.Entities;

public enum MachineStatus
{
    Active,
    Passive,
    Maintenance
}

public class Machine
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public MachineStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kod ve adın aramaya uygun hâli; veritabanı üretir.</summary>
    public string SearchText { get; private set; } = null!;
}
