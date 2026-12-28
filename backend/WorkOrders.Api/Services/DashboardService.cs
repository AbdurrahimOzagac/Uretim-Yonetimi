using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class DashboardService(AppDbContext db, WorkOrderService orders, FactoryClock clock)
{
    public async Task<DashboardResponse> GetAsync(CancellationToken ct)
    {
        // Tablo tek kez okunur; bütün göstergeler aynı sonuçtan hesaplandığı için birbiriyle tutarlıdır.
        var groups = await db.WorkOrders
            .GroupBy(w => w.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count(),
                Target = g.Sum(w => (long)w.TargetQuantity),
                Produced = g.Sum(w => (long)w.ProducedQuantity)
            })
            .ToDictionaryAsync(g => g.Status, ct);

        int CountOf(WorkOrderStatus status) => groups.GetValueOrDefault(status)?.Count ?? 0;
        var valid = groups.Values.Where(g => g.Status != WorkOrderStatus.Cancelled).ToList();

        return new DashboardResponse(
            groups.Values.Sum(g => g.Count),
            CountOf(WorkOrderStatus.Pending),
            CountOf(WorkOrderStatus.InProgress),
            CountOf(WorkOrderStatus.Completed),
            CountOf(WorkOrderStatus.Cancelled),
            await orders.CountOverdueAsync(ct),
            await db.Machines.CountAsync(MachineService.IsMaintenanceDue(clock.Today), ct),
            valid.Sum(g => g.Target),
            valid.Sum(g => g.Produced));
    }

    /// <summary>Makinelerin şu anki hâli: canlı durum panosu.</summary>
    public async Task<List<MachineBoardResponse>> GetMachineBoardAsync(CancellationToken ct)
    {
        var running = await db.WorkOrders.AsNoTracking()
            .Where(w => w.Status == WorkOrderStatus.InProgress)
            .Select(w => new { w.MachineId, w.Id, Product = w.Product.Name, w.ProducedQuantity, w.TargetQuantity })
            .ToDictionaryAsync(w => w.MachineId, ct);
        var stops = await db.MachineStatusChanges.AsNoTracking()
            .Where(c => c.EndedAt == null && c.Category != null)
            .ToDictionaryAsync(c => c.MachineId, ct);
        var machines = await db.Machines.AsNoTracking().OrderBy(m => m.Code)
            .Select(m => new { m.Id, m.Code, m.Name, m.TypeId, m.Location, m.Status }).ToListAsync(ct);
        return machines.Select(m =>
        {
            var order = running.GetValueOrDefault(m.Id);
            var stop = stops.GetValueOrDefault(m.Id);
            return new MachineBoardResponse(m.Id, m.Code, m.Name, m.TypeId, m.Location, m.Status, stop?.Category, stop?.StartedAt,
                order?.Id, order?.Product, order?.ProducedQuantity, order?.TargetQuantity);
        }).ToList();
    }
}
