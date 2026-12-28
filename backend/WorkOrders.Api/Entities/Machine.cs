namespace WorkOrders.Api.Entities;

public enum MachineStatus
{
    Active,
    Passive,
    Maintenance
}

/// <summary>Makinenin neden durduğu; duruş raporu buna göre gruplanır.</summary>
public enum StopCategory
{
    Breakdown,
    PlannedMaintenance,
    Setup,
    Material,
    NoStaff,
    OutOfUse,
    Other
}

public class Machine
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int? TypeId { get; set; }
    public MachineType? Type { get; set; }
    public string? Location { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public DateOnly? NextMaintenanceDate { get; set; }

    /// <summary>Makineye takılı IoT cihazının numarası. Makine kodu değişse de cihazın bağı kopmaz.</summary>
    public string? DeviceId { get; set; }

    /// <summary>Güncel durum. Her değişiklik StatusChanges içinde nedeniyle birlikte saklanır.</summary>
    public MachineStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kod ve adın aramaya uygun hâli; veritabanı üretir.</summary>
    public string SearchText { get; private set; } = null!;

    public List<MachineStatusChange> StatusChanges { get; } = [];
}

/// <summary>Makinenin bir durumda kaldığı süre. EndedAt boşsa bu, şu anki durumdur.</summary>
public class MachineStatusChange
{
    public long Id { get; set; }
    public int MachineId { get; set; }
    public MachineStatus Status { get; set; }

    /// <summary>Makine çalışır durumda değilse doludur.</summary>
    public StopCategory? Category { get; set; }

    public string? Reason { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
}
