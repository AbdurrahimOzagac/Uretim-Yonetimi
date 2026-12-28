using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class DashboardService(AppDbContext db, WorkOrderService orders, FactoryClock clock)
{
    private const int TopMachineCount = 10;
    private const int DefaultReportDays = 30;
    private const int MaxReportDays = 366;

    public async Task<DashboardResponse> GetAsync(CancellationToken ct)
    {
        // Tablo tek kez okunur. Sonuç en fazla makine sayısı x 4 satırdır;
        // bütün göstergeler aynı sonuçtan hesaplandığı için birbiriyle tutarlıdır.
        var groups = await db.WorkOrders
            .GroupBy(w => new { w.MachineId, w.Status })
            .Select(g => new
            {
                g.Key.MachineId,
                g.Key.Status,
                Count = g.Count(),
                Target = g.Sum(w => (long)w.TargetQuantity),
                Produced = g.Sum(w => (long)w.ProducedQuantity)
            })
            .ToListAsync(ct);

        int CountOf(WorkOrderStatus status) => groups.Where(g => g.Status == status).Sum(g => g.Count);

        var valid = groups.Where(g => g.Status != WorkOrderStatus.Cancelled).ToList();
        var top = valid
            .GroupBy(g => g.MachineId)
            .Select(g => new { MachineId = g.Key, Target = g.Sum(x => x.Target), Produced = g.Sum(x => x.Produced) })
            .Where(m => m.Produced > 0)
            .OrderByDescending(m => m.Produced).ThenBy(m => m.MachineId)
            .Take(TopMachineCount)
            .ToList();

        var topIds = top.Select(m => m.MachineId).ToList();
        var machines = await db.Machines.AsNoTracking()
            .Where(m => topIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct);

        return new DashboardResponse(
            groups.Sum(g => g.Count),
            CountOf(WorkOrderStatus.Pending),
            CountOf(WorkOrderStatus.InProgress),
            CountOf(WorkOrderStatus.Completed),
            CountOf(WorkOrderStatus.Cancelled),
            await orders.CountOverdueAsync(ct),
            await db.Machines.CountAsync(MachineService.IsMaintenanceDue(clock.Today), ct),
            valid.Sum(g => g.Target),
            valid.Sum(g => g.Produced),
            top.Select(m => new MachineProductionResponse(
                m.MachineId, machines[m.MachineId].Code, machines[m.MachineId].Name, m.Target, m.Produced)).ToList());
    }

    public async Task<ProductionReportResponse> GetProductionAsync(ProductionReportQuery query, CancellationToken ct)
    {
        var to = query.To ?? clock.Today;
        var from = query.From ?? to.AddDays(-(DefaultReportDays - 1));
        if (from > to)
            throw new InvalidFieldException(nameof(query.From), "Başlangıç tarihi bitişten sonra olamaz.");
        if (to.DayNumber - from.DayNumber >= MaxReportDays)
            throw new InvalidFieldException(nameof(query.From), $"En fazla {MaxReportDays} günlük rapor alınabilir.");

        var start = clock.StartOf(from);
        var end = clock.StartOf(to.AddDays(1));
        var rows = await db.Database.SqlQuery<ReportRow>($"""
            SELECT (recorded_at AT TIME ZONE {clock.TimeZoneId})::date AS day,
                   scrap_reason AS reason,
                   sum(quantity)::bigint AS quantity,
                   sum(scrap_quantity)::bigint AS scrap
            FROM production_records
            WHERE voided_at IS NULL AND recorded_at >= {start} AND recorded_at < {end}
            GROUP BY 1, 2
            """).ToListAsync(ct);

        // Üretim olmayan günler de grafikte 0 olarak görünür.
        var byDay = rows.ToLookup(r => r.Day);
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(from.AddDays)
            .Select(day => new DailyProductionResponse(day, byDay[day].Sum(r => r.Quantity), byDay[day].Sum(r => r.Scrap)))
            .ToList();
        var reasons = rows
            .Where(r => r.Reason is not null)
            .GroupBy(r => Enum.Parse<ScrapReason>(r.Reason!))
            .Select(g => new ScrapReasonResponse(g.Key, g.Sum(r => r.Scrap)))
            .OrderByDescending(r => r.Quantity)
            .ToList();

        return new ProductionReportResponse(from, to, days.Sum(d => d.Quantity), days.Sum(d => d.ScrapQuantity), days, reasons);
    }

    private record ReportRow(DateOnly Day, string? Reason, long Quantity, long Scrap);
}
