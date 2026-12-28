using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

/// <summary>Miktarlara iptal edilen iş emirleri dahil değildir; yoksa ilerleme oranı yanıltıcı olur.</summary>
public record DashboardResponse(
    int TotalOrders, int PendingOrders, int ActiveOrders, int CompletedOrders, int CancelledOrders,
    int OverdueOrders, int MachinesDueForMaintenance,
    long TargetQuantity, long ProducedQuantity,
    IReadOnlyList<MachineProductionResponse> TopMachines);

public record MachineProductionResponse(
    int MachineId, string MachineCode, string MachineName, long TargetQuantity, long ProducedQuantity);

/// <param name="StoppedAt">Makine duruyorsa ne zamandan beri.</param>
public record MachineBoardResponse(
    int Id, string Code, string Name, MachineStatus Status, StopCategory? StopCategory, DateTimeOffset? StoppedAt,
    long? WorkOrderId, string? ProductName, int? ProducedQuantity, int? TargetQuantity);
