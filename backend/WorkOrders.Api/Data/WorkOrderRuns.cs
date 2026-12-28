using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data;

/// <summary>
/// İş emri ve makine işlemlerinin ortak parçaları. Çağıran, ilgili satırları önceden kilitlemiş
/// ve bir transaction açmış olmalıdır.
/// </summary>
public static class WorkOrderRuns
{
    public static Task<long?> RunningOrderIdAsync(this AppDbContext db, int machineId, CancellationToken ct) =>
        db.WorkOrders
            .Where(w => w.MachineId == machineId && w.Status == WorkOrderStatus.InProgress)
            .Select(w => (long?)w.Id)
            .SingleOrDefaultAsync(ct);

    /// <summary>İşin açık çalışma aralığını kapatır; açık aralık yoksa bir şey yapmaz.</summary>
    public static Task EndRunAsync(this AppDbContext db, long workOrderId, RunEndReason reason, DateTimeOffset now, CancellationToken ct) =>
        db.WorkOrderRuns
            .Where(r => r.WorkOrderId == workOrderId && r.EndedAt == null)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.EndedAt, now).SetProperty(x => x.EndReason, reason), ct);

    public static Task PauseAsync(this AppDbContext db, WorkOrder order, RunEndReason reason, DateTimeOffset now, CancellationToken ct)
    {
        order.Status = WorkOrderStatus.Pending;
        return db.EndRunAsync(order.Id, reason, now, ct);
    }

    /// <summary>Makinenin durumunu değiştirir ve geçmişine yeni bir dönem açar.</summary>
    public static async Task SetMachineStatusAsync(this AppDbContext db, Machine machine, MachineStatus status,
        StopCategory? category, string? reason, DateTimeOffset now, CancellationToken ct)
    {
        await db.MachineStatusChanges
            .Where(c => c.MachineId == machine.Id && c.EndedAt == null)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.EndedAt, now), ct);
        machine.Status = status;
        db.MachineStatusChanges.Add(new MachineStatusChange
        {
            MachineId = machine.Id, Status = status, Category = category, Reason = reason, StartedAt = now
        });
    }

    /// <summary>Üretim girebilen, açık hesaplar. İş emri yalnızca bunlara atanabilir.</summary>
    public static IQueryable<User> Producers(this AppDbContext db) => db.Users.Where(u => u.IsActive && db.UserRoles
        .Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && Permissions.ProducerRoles.Contains(r.Name))));
}
