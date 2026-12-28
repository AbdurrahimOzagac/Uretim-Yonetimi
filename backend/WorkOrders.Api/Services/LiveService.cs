using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

/// <summary>Cihazlardan gelen ölçümleri okur. İş emirlerine ve raporlara dokunmaz.</summary>
public class LiveService(AppDbContext db, TimeProvider time, DeviceConnection connection)
{
    /// <summary>Cihaz 10 saniyede bir gönderir; üç mesaj üst üste gelmediyse bağlantı kopmuş sayılır.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    public async Task<LiveResponse> GetAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        return new LiveResponse(connection.IsOpen, now, await MachinesAsync(db.Machines, now, ct));
    }

    public async Task<LiveDetailResponse> GetMachineAsync(int machineId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var machine = (await MachinesAsync(db.Machines.Where(m => m.Id == machineId), now, ct)).SingleOrDefault()
            ?? throw new NotFoundException("Bu makineye bağlı bir cihaz yok.");
        var since = now.AddHours(-24);

        // Sayaç küçüldüyse cihaz sıfırlanmıştır; sıfırdan bu yana saydıkları eklenir, eksi adet çıkmaz.
        var counted = await db.Database.SqlQuery<long>($"""
            SELECT coalesce(sum(CASE WHEN previous IS NULL THEN 0 WHEN counter >= previous THEN counter - previous ELSE counter END), 0)::bigint AS "Value"
            FROM (SELECT counter, lag(counter) OVER (PARTITION BY device_id ORDER BY at) AS previous
                  FROM device_readings WHERE machine_id = {machineId} AND at >= {since}) r
            """).SingleAsync(ct);

        var points = await db.Database.SqlQuery<LivePointResponse>($"""
            SELECT t.at, avg(r.temperature) AS temperature, avg(r.current) AS current
            FROM generate_series(date_bin('5 minutes', {since}, 'epoch'), {now}, interval '5 minutes') t (at)
            LEFT JOIN device_readings r ON r.machine_id = {machineId} AND r.at >= t.at AND r.at < t.at + interval '5 minutes'
            GROUP BY t.at ORDER BY t.at
            """).ToListAsync(ct);
        return new LiveDetailResponse(now, machine, counted, points);
    }

    private async Task<List<LiveMachineResponse>> MachinesAsync(IQueryable<Machine> source, DateTimeOffset now, CancellationToken ct)
    {
        var machines = await source.AsNoTracking().Where(m => m.DeviceId != null).OrderBy(m => m.Code)
            .Select(m => new { m.Id, m.Code, m.Name, m.TypeId, Type = m.Type!.Name, m.Location, DeviceId = m.DeviceId!, m.Status }).ToListAsync(ct);
        var ids = machines.Select(m => m.Id).ToList();
        var live = await db.MachineLive.AsNoTracking().Where(l => ids.Contains(l.MachineId)).ToDictionaryAsync(l => l.MachineId, ct);
        var orders = await db.WorkOrders.Where(w => w.Status == WorkOrderStatus.InProgress && ids.Contains(w.MachineId))
            .Select(w => new { w.MachineId, w.Id }).ToDictionaryAsync(w => w.MachineId, w => (long?)w.Id, ct);
        return machines.Select(m =>
        {
            var l = live.GetValueOrDefault(m.Id);
            return new LiveMachineResponse(m.Id, m.Code, m.Name, m.TypeId, m.Type, m.Location, m.DeviceId, m.Status, orders.GetValueOrDefault(m.Id),
                l is not null && l.ReceivedAt >= now - Silence, l?.ClockError ?? false, l?.ReceivedAt, l?.At, l?.State, l?.StateSince,
                l?.Counter, l?.FaultCode, l?.Temperature, l?.Current);
        }).ToList();
    }
}
