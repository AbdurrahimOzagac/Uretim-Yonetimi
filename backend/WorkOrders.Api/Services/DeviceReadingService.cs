using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public enum ReadingResult { Saved, Duplicate, Invalid, WrongClock, UnknownDevice }

/// <summary>
/// Cihaz mesajını kontrol edip yazar. Aynı mesaj kaç kez, hangi sırayla gelirse gelsin sonuç aynıdır:
/// ölçüm (makine, zaman) anahtarıyla bir kez yazılır, canlı durum yalnızca daha yeni ölçümle değişir.
/// İkisi tek SQL komutunda olduğu için yarım yazılamaz.
/// </summary>
public partial class DeviceReadingService(IDbContextFactory<AppDbContext> contexts, TimeProvider time)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(1);

    /// <summary>Cihazlarla anlaştığımız mesaj biçimi; değişirse Surum artar.</summary>
    private record Message(
        int? Surum, DateTimeOffset? Zaman, string? Durum, long? Sayac, string? ArizaKodu, float? Sicaklik, float? Akim);

    private record Saved(int Machines, int Readings);

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,20}$")]
    private static partial Regex FaultCodePattern();

    public async Task<ReadingResult> SaveAsync(string deviceId, ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        if (Parse(payload) is not { } reading) return ReadingResult.Invalid;
        var device = CodeFormat.Normalize(deviceId);
        var now = time.GetUtcNow();
        await using var db = await contexts.CreateDbContextAsync(ct);

        // Sunucu saatiyle düzeltilmez: aynı mesaj ikinci gelişinde başka saat alır ve yeni ölçüm sanılırdı.
        // Reddedilen ölçümün adedi kaybolmaz; saat düzelince sayaç farkı onu da içerir.
        if (reading.At > now + ClockTolerance || reading.At < now - Retention)
        {
            var known = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO machine_live (machine_id, received_at, clock_error)
                SELECT id, {now}, true FROM machines WHERE device_id = {device}
                ON CONFLICT (machine_id) DO UPDATE SET received_at = excluded.received_at, clock_error = true
                """, ct);
            return known == 0 ? ReadingResult.UnknownDevice : ReadingResult.WrongClock;
        }

        var saved = (await db.Database.SqlQuery<Saved>($"""
            WITH machine AS (SELECT id FROM machines WHERE device_id = {device}),
            reading AS (
                INSERT INTO device_readings (machine_id, at, device_id, state, counter, fault_code, temperature, current)
                SELECT id, {reading.At}, {device}, {(short)reading.State}, {reading.Counter}, {reading.FaultCode}, {reading.Temperature}, {reading.Current}
                FROM machine
                ON CONFLICT DO NOTHING RETURNING 1),
            live AS (
                INSERT INTO machine_live AS l (machine_id, received_at, clock_error, at, state, state_since, counter, fault_code, temperature, current)
                SELECT id, {now}, false, {reading.At}, {(short)reading.State}, {reading.At}, {reading.Counter}, {reading.FaultCode}, {reading.Temperature}, {reading.Current}
                FROM machine
                ON CONFLICT (machine_id) DO UPDATE SET
                    received_at = excluded.received_at, clock_error = false, at = excluded.at, state = excluded.state,
                    state_since = CASE WHEN l.state = excluded.state THEN l.state_since ELSE excluded.at END,
                    counter = excluded.counter, fault_code = excluded.fault_code, temperature = excluded.temperature, current = excluded.current
                WHERE l.at IS NULL OR excluded.at > l.at)
            SELECT (SELECT count(*) FROM machine)::int AS machines, (SELECT count(*) FROM reading)::int AS readings
            """).ToListAsync(ct)).Single();
        return saved.Machines == 0 ? ReadingResult.UnknownDevice : saved.Readings == 0 ? ReadingResult.Duplicate : ReadingResult.Saved;
    }

    private static DeviceReading? Parse(ReadOnlyMemory<byte> payload)
    {
        Message? message;
        try { message = JsonSerializer.Deserialize<Message>(payload.Span, JsonSerializerOptions.Web); }
        catch (JsonException) { return null; }

        DeviceState? state = message?.Durum switch
        {
            "calisiyor" => DeviceState.Running,
            "bosta" => DeviceState.Idle,
            "ariza" => DeviceState.Fault,
            _ => null
        };
        // Sınırlar bozuk sensör değerlerini ayıklar; sonsuz gibi sayılar ekrana hiç ulaşmaz.
        if (message is not { Surum: 1, Zaman: { } at, Sayac: >= 0 and { } counter, Sicaklik: >= -100 and <= 3000 and { } temperature, Akim: >= 0 and <= 100_000 and { } current }
            || state is not { } known
            || (message.ArizaKodu is { } code && !FaultCodePattern().IsMatch(code)))
            return null;

        return new DeviceReading
        {
            DeviceId = "", At = at.ToUniversalTime(), State = known, Counter = counter, Temperature = temperature, Current = current,
            FaultCode = known == DeviceState.Fault ? message.ArizaKodu : null
        };
    }

    /// <summary>Saklama süresi dolan ölçümleri parça parça siler; uzun bir aradan sonra da zaman aşımına uğramaz.</summary>
    public async Task DeleteExpiredAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var limit = time.GetUtcNow() - Retention;
        while (await db.Database.ExecuteSqlAsync($"""
            DELETE FROM device_readings WHERE ctid = ANY (ARRAY(SELECT ctid FROM device_readings WHERE at < {limit} LIMIT 50000))
            """, ct) > 0) ;
    }
}
