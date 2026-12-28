using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class DashboardService(AppDbContext db)
{
    private const int TopMachineCount = 10;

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
            valid.Sum(g => g.Target),
            valid.Sum(g => g.Produced),
            top.Select(m => new MachineProductionResponse(
                m.MachineId, machines[m.MachineId].Code, machines[m.MachineId].Name, m.Target, m.Produced)).ToList());
    }
}
