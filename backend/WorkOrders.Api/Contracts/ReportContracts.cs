using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public class ReportQuery
{
    /// <summary>İlk gün (dahil). Boşsa son 30 gün.</summary>
    [DateInRange]
    public DateOnly? From { get; set; }

    /// <summary>Son gün (dahil). Boşsa bugün.</summary>
    [DateInRange]
    public DateOnly? To { get; set; }

    /// <summary>Vardiya numarası; 0 vardiya dışıdır.</summary>
    public short? Shift { get; set; }

    public int? MachineId { get; set; }
    public int? TypeId { get; set; }

    [MaxLength(100, ErrorMessage = "Konum en fazla 100 karakter olabilir.")]
    public string? Location { get; set; }
}

/// <summary>
/// Üretim ve süre toplamları. OEE = kullanılabilirlik × performans × kalite; yalnızca vardiya saatleri sayılır.
/// Planlı bakım, kullanım dışı ve işi olmayan süre OEE'yi düşürmez, ayrıca gösterilir.
/// </summary>
public record MetricsResponse(
    long Quantity, long ScrapQuantity,
    double RunSeconds, double StopSeconds, double PlannedStopSeconds, double IdleSeconds,
    double? Availability, double? Performance, double? Quality, double? Oee);

public record ReportResponse(
    DateOnly From, DateOnly To, MetricsResponse Total, MetricsResponse Previous,
    IReadOnlyList<DayReportResponse> Days, IReadOnlyList<ShiftReportResponse> Shifts, IReadOnlyList<MachineReportResponse> Machines,
    IReadOnlyList<ProductReportResponse> Products, IReadOnlyList<ScrapReasonResponse> ScrapReasons, IReadOnlyList<StopResponse> Stops);

public record DayReportResponse(DateOnly Date, MetricsResponse Metrics);
public record ShiftReportResponse(int Shift, string Name, MetricsResponse Metrics);
public record MachineReportResponse(int Id, string Code, string Name, MetricsResponse Metrics);
public record ProductReportResponse(int Id, string StockCode, string Name, long Quantity, long ScrapQuantity);
public record ScrapReasonResponse(ScrapReason Reason, long Quantity);
public record StopResponse(StopCategory Category, double Seconds);

/// <param name="StandardHours">Ürettiklerinin standart süresi. Zor ve kolay ürün böyle karşılaştırılabilir.</param>
/// <param name="Shifts">Üretim girdiği vardiya sayısı.</param>
public record OperatorReportResponse(
    int UserId, string Name, long Quantity, long ScrapQuantity, double StandardHours, int Shifts, double StandardHoursPerShift);
