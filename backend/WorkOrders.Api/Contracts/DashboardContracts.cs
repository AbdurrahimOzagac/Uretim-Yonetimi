namespace WorkOrders.Api.Contracts;

/// <summary>Miktarlara iptal edilen iş emirleri dahil değildir; yoksa ilerleme oranı yanıltıcı olur.</summary>
public record DashboardResponse(
    int TotalOrders, int PendingOrders, int ActiveOrders, int CompletedOrders, int CancelledOrders,
    long TargetQuantity, long ProducedQuantity,
    IReadOnlyList<MachineProductionResponse> TopMachines);

public record MachineProductionResponse(
    int MachineId, string MachineCode, string MachineName, long TargetQuantity, long ProducedQuantity);
