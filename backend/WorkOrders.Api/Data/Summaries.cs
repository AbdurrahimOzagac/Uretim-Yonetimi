using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data;

/// <summary>
/// Günlük özetleri asıl kayıtla aynı transaction içinde günceller. Vardiya hesabı yalnızca veritabanındaki
/// shift_windows fonksiyonundadır; giriş, rapor ve yeniden kurma aynı tanımı kullanır.
/// </summary>
public static class Summaries
{
    private record ShiftDay(DateOnly Day, short Shift);

    /// <summary>Ayardaki vardiyaları veritabanına kopyalar. Eski kayıtların vardiyası değişmez.</summary>
    public static async Task SyncShiftsAsync(this AppDbContext db, FactoryClock clock)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"LOCK TABLE shifts IN EXCLUSIVE MODE");
        await db.Shifts.ExecuteDeleteAsync();
        await db.FactorySettings.ExecuteDeleteAsync();
        db.Shifts.AddRange(clock.Shifts.Select(s => new Shift { No = s.No, Name = s.Name, StartTime = s.Start, EndTime = s.End }));
        db.FactorySettings.Add(new FactorySettings { Id = 1, TimeZone = clock.TimeZoneId, WorkingDays = clock.WorkingDays });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>Kaydın günü ve vardiyası. Gece yarısını aşan vardiya başladığı günün sayılır.</summary>
    public static async Task SetShiftAsync(this AppDbContext db, ProductionRecord record, CancellationToken ct)
    {
        var found = (await db.Database.SqlQuery<ShiftDay>($"SELECT day, shift FROM shift_at({record.RecordedAt})").ToListAsync(ct)).Single();
        record.Day = found.Day;
        record.Shift = found.Shift;
    }

    /// <param name="sign">Yeni kayıtta 1, geri almada -1.</param>
    public static async Task AddToSummaryAsync(this AppDbContext db, WorkOrder order, ProductionRecord record, int sign, CancellationToken ct)
    {
        var (quantity, scrap, userId) = ((long)record.Quantity * sign, (long)record.ScrapQuantity * sign, record.RecordedById ?? 0);
        var ideal = (quantity + scrap) * order.UnitProductionSeconds;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO production_daily AS p (day, shift, machine_id, product_id, user_id, quantity, scrap_quantity, ideal_seconds)
            VALUES ({record.Day}, {record.Shift}, {order.MachineId}, {order.ProductId}, {userId}, {quantity}, {scrap}, {ideal})
            ON CONFLICT (day, shift, machine_id, product_id, user_id) DO UPDATE SET
                quantity = p.quantity + excluded.quantity,
                scrap_quantity = p.scrap_quantity + excluded.scrap_quantity,
                ideal_seconds = p.ideal_seconds + excluded.ideal_seconds
            """, ct);
        if (record.ScrapReason is not { } reason) return;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO scrap_daily AS s (day, shift, machine_id, reason, quantity)
            VALUES ({record.Day}, {record.Shift}, {order.MachineId}, {reason.ToString()}, {scrap})
            ON CONFLICT (day, shift, machine_id, reason) DO UPDATE SET quantity = s.quantity + excluded.quantity
            """, ct);
    }

    /// <summary>İşin açık çalışma aralığını kapatır ve süresini vardiyalara dağıtır; açık aralık yoksa bir şey yapmaz.</summary>
    public static Task EndRunAsync(this AppDbContext db, long workOrderId, RunEndReason reason, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            WITH ended AS (
                UPDATE work_order_runs SET ended_at = greatest(started_at, {now}), end_reason = {reason.ToString()}
                WHERE work_order_id = {workOrderId} AND ended_at IS NULL
                RETURNING machine_id, started_at, ended_at)
            INSERT INTO machine_time_daily AS t (day, shift, machine_id, kind, seconds)
            SELECT s.day, s.shift, e.machine_id, {MachineTimeDaily.Run}, s.seconds
            FROM ended e CROSS JOIN LATERAL shift_seconds(e.started_at, e.ended_at) s
            ON CONFLICT (day, shift, machine_id, kind) DO UPDATE SET seconds = t.seconds + excluded.seconds
            """, ct);

    /// <summary>Makinenin açık durum dönemini kapatır; dönem bir duruşsa süresini vardiyalara dağıtır.</summary>
    public static Task EndMachineStatusAsync(this AppDbContext db, int machineId, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            WITH ended AS (
                UPDATE machine_status_changes SET ended_at = greatest(started_at, {now})
                WHERE machine_id = {machineId} AND ended_at IS NULL
                RETURNING machine_id, category, started_at, ended_at)
            INSERT INTO machine_time_daily AS t (day, shift, machine_id, kind, seconds)
            SELECT s.day, s.shift, e.machine_id, e.category, s.seconds
            FROM ended e CROSS JOIN LATERAL shift_seconds(e.started_at, e.ended_at) s
            WHERE e.category IS NOT NULL
            ON CONFLICT (day, shift, machine_id, kind) DO UPDATE SET seconds = t.seconds + excluded.seconds
            """, ct);
}
