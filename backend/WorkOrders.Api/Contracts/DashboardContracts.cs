using WorkOrders.Api.Common;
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

public class ProductionReportQuery
{
    /// <summary>İlk gün (dahil). Boşsa son 30 gün.</summary>
    [DateInRange]
    public DateOnly? From { get; set; }

    /// <summary>Son gün (dahil). Boşsa bugün.</summary>
    [DateInRange]
    public DateOnly? To { get; set; }
}

/// <summary>Seçilen günlerde sahada yapılan bütün üretim; sonradan iptal edilen işlerinki de dahildir.</summary>
public record ProductionReportResponse(
    DateOnly From, DateOnly To, long Quantity, long ScrapQuantity,
    IReadOnlyList<DailyProductionResponse> Days, IReadOnlyList<ScrapReasonResponse> ScrapReasons);

public record DailyProductionResponse(DateOnly Date, long Quantity, long ScrapQuantity);
public record ScrapReasonResponse(ScrapReason Reason, long Quantity);
