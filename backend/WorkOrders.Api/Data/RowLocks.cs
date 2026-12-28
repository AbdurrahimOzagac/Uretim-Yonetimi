using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data;

/// <summary>
/// Satırı transaction bitene kadar kilitler; aynı satırı değiştirmek isteyen diğer istekler sırada bekler.
/// Kilit alındıktan sonra okunan değerler günceldir, bu yüzden kural kontrolü güvenle yapılabilir.
/// Birden fazla kilit gerekiyorsa sıra hep aynıdır: önce iş emri, sonra makine (deadlock olmaması için).
/// </summary>
public static class RowLocks
{
    public static async Task<WorkOrder?> LockWorkOrderAsync(this AppDbContext db, long id, CancellationToken ct) =>
        (await db.WorkOrders
            .FromSql($"SELECT * FROM work_orders WHERE id = {id} FOR NO KEY UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

    public static async Task<Machine?> LockMachineAsync(this AppDbContext db, int id, CancellationToken ct) =>
        (await db.Machines
            .FromSql($"SELECT * FROM machines WHERE id = {id} FOR NO KEY UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
}
