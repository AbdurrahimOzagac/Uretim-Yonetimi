using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

/// <summary>
/// Raporlar yalnızca günlük özetleri okur; ham kayıt sayısı arttıkça yavaşlamazlar.
/// Birbirini beklemesi gerekmeyen sorgular ayrı bağlantılarda aynı anda çalışır.
/// </summary>
public class ReportService(AppDbContext db, IDbContextFactory<AppDbContext> contexts, FactoryClock clock, TimeProvider time)
{
    private const int DefaultDays = 30;
    private const int MaxDays = 366;
    private const int TopProducts = 15;

    /// <summary>ShiftGood, ShiftScrap ve Ideal yalnızca vardiya içindeki üretimdir; OEE bunlarla hesaplanır.</summary>
    private record Production(long Good, long Scrap, long ShiftGood, long ShiftScrap, double Ideal);
    private record DayProduction(DateOnly Day, int Shift, long Good, long Scrap, long ShiftGood, long ShiftScrap, double Ideal)
        : Production(Good, Scrap, ShiftGood, ShiftScrap, Ideal);
    private record MachineProduction(int Machine, long Good, long Scrap, long ShiftGood, long ShiftScrap, double Ideal)
        : Production(Good, Scrap, ShiftGood, ShiftScrap, Ideal);

    private record KindTime(string Kind, double Seconds);
    private record DayTime(DateOnly Day, int Shift, string Kind, double Seconds) : KindTime(Kind, Seconds);
    private record MachineTime(int Machine, string Kind, double Seconds) : KindTime(Kind, Seconds);
    private record LiveTime(int Machine, DateOnly Day, int Shift, string Kind, double Seconds);
    private record Window(DateOnly Day, int Shift, DateTime Start, DateTime End);

    private const string Filter =
        "day BETWEEN @from AND @to AND (@shift IS NULL OR shift = @shift) AND (@machines IS NULL OR machine_id = ANY (@machines))";

    private const string ProductionSums = """
        sum(quantity)::bigint AS good, sum(scrap_quantity)::bigint AS scrap,
        coalesce(sum(quantity) FILTER (WHERE shift > 0), 0)::bigint AS shift_good,
        coalesce(sum(scrap_quantity) FILTER (WHERE shift > 0), 0)::bigint AS shift_scrap,
        coalesce(sum(ideal_seconds) FILTER (WHERE shift > 0), 0)::float8 AS ideal
        """;

    // Özet yalnızca biten aralıkları tutar; şu an sürenler (makine başına en çok bir tane) canlı hesaplanır.
    private const string LiveTimes = $"""
        SELECT machine_id AS machine, day, shift::int AS shift, kind, seconds
        FROM (
            SELECT o.machine_id, s.day, s.shift, o.kind, s.seconds
            FROM (
                SELECT machine_id, 'Run' AS kind, started_at FROM work_order_runs WHERE ended_at IS NULL
                UNION ALL
                SELECT machine_id, category, started_at FROM machine_status_changes WHERE ended_at IS NULL AND category IS NOT NULL
            ) o CROSS JOIN LATERAL shift_seconds(o.started_at, @now) s
        ) t WHERE {Filter}
        """;

    public async Task<ReportResponse> GetAsync(ReportQuery query, CancellationToken ct)
    {
        var (from, to) = Range(query);
        var length = to.DayNumber - from.DayNumber + 1;
        var previousFrom = from.AddDays(-length);
        var now = time.GetUtcNow();
        var machines = await Machines(query).OrderBy(m => m.Code).Select(m => new { m.Id, m.Code, m.Name, m.CreatedAt }).ToListAsync(ct);
        // Filtre yoksa liste de yoktur; bütün makineleri tek tek saymak sorguyu boşuna yavaşlatırdı.
        var machineIds = HasMachineFilter(query) ? machines.Select(m => m.Id).ToArray() : null;
        NpgsqlParameter[] Parameters(DateOnly start) =>
        [
            new("from", start), new("to", to), new("now", now),
            new("shift", NpgsqlDbType.Smallint) { Value = (object?)query.Shift ?? DBNull.Value },
            new("machines", NpgsqlDbType.Array | NpgsqlDbType.Integer) { Value = (object?)machineIds ?? DBNull.Value }
        ];

        // Gün kırılımı önceki dönemi de kapsar; karşılaştırma için ayrı sorgu gerekmez.
        var productionTask = QueryAsync<DayProduction>(
            $"SELECT day, shift::int AS shift, {ProductionSums} FROM production_daily WHERE {Filter} GROUP BY day, shift", Parameters(previousFrom), ct);
        var timeTask = QueryAsync<DayTime>(
            $"SELECT day, shift::int AS shift, kind, sum(seconds) AS seconds FROM machine_time_daily WHERE {Filter} GROUP BY day, shift, kind", Parameters(previousFrom), ct);
        var machineProductionTask = QueryAsync<MachineProduction>(
            $"SELECT machine_id AS machine, {ProductionSums} FROM production_daily WHERE {Filter} GROUP BY machine_id", Parameters(from), ct);
        var machineTimeTask = QueryAsync<MachineTime>(
            $"SELECT machine_id AS machine, kind, sum(seconds) AS seconds FROM machine_time_daily WHERE {Filter} GROUP BY machine_id, kind", Parameters(from), ct);
        var liveTask = QueryAsync<LiveTime>(LiveTimes, Parameters(previousFrom), ct);
        var productTask = QueryAsync<ProductReportResponse>($"""
            SELECT p.id, p.stock_code, p.name, t.quantity, t.scrap_quantity
            FROM (SELECT product_id, sum(quantity)::bigint AS quantity, sum(scrap_quantity)::bigint AS scrap_quantity
                  FROM production_daily WHERE {Filter} GROUP BY product_id
                  HAVING sum(quantity) > 0 ORDER BY sum(quantity) DESC, product_id LIMIT {TopProducts}) t
            JOIN products p ON p.id = t.product_id ORDER BY t.quantity DESC, p.id
            """, Parameters(from), ct);
        var windowTask = QueryAsync<Window>("""
            SELECT day, shift::int AS shift, starts_at AS start, least(ends_at, @now) AS "end"
            FROM shift_windows(@from, @to) WHERE starts_at < @now AND (@shift IS NULL OR shift = @shift)
            """, Parameters(previousFrom), ct);
        var scrapTask = db.ScrapDaily.AsNoTracking()
            .Where(s => s.Day >= from && s.Day <= to && (query.Shift == null || s.Shift == query.Shift) &&
                (machineIds == null || machineIds.Contains(s.MachineId)))
            .GroupBy(s => s.Reason).Select(g => new { Reason = g.Key, Quantity = g.Sum(s => s.Quantity) })
            .ToListAsync(ct);
        await Task.WhenAll(productionTask, timeTask, machineProductionTask, machineTimeTask, liveTask, productTask, windowTask, scrapTask);

        var (production, live, windows) = (await productionTask, await liveTask, await windowTask);
        var times = (await timeTask).Concat(live.Select(t => new DayTime(t.Day, t.Shift, t.Kind, t.Seconds))).ToList();
        var machineProduction = (await machineProductionTask).ToLookup(r => r.Machine);
        var machineTime = (await machineTimeTask)
            .Concat(live.Where(t => t.Day >= from).Select(t => new MachineTime(t.Machine, t.Kind, t.Seconds))).ToLookup(r => r.Machine);

        // Makinenin var olduğu vardiya süresi: işi olmadan geçen süre buradan bulunur.
        double Available(Window w, DateTime createdAt) => Math.Max(0, (w.End - (w.Start > createdAt ? w.Start : createdAt)).TotalSeconds);
        var available = windows.ToDictionary(w => (w.Day, w.Shift), w => machines.Sum(m => Available(w, m.CreatedAt.UtcDateTime)));
        MetricsResponse Of(Func<DateOnly, int, bool> matches) => Metrics(
            production.Where(r => matches(r.Day, r.Shift)), times.Where(r => matches(r.Day, r.Shift)),
            available.Where(a => matches(a.Key.Day, a.Key.Shift)).Sum(a => a.Value));

        var names = clock.Shifts.ToDictionary(s => (int)s.No, s => s.Name);
        // Vardiya dışı (0) yalnızca üretim varsa görünür ve sondadır.
        var shifts = (query.Shift is { } only ? [only] : names.Keys.AsEnumerable())
            .Union(production.Where(r => r.Day >= from && r.Good + r.Scrap > 0).Select(r => r.Shift))
            .OrderBy(no => no == 0 ? int.MaxValue : no);

        return new ReportResponse(from, to, Of((day, _) => day >= from), Of((day, _) => day < from),
            Enumerable.Range(0, length).Select(from.AddDays).Select(date => new DayReportResponse(date, Of((day, _) => day == date))).ToList(),
            shifts.Select(no => new ShiftReportResponse(no, no == 0 ? "Vardiya dışı" : names.GetValueOrDefault(no, $"{no}. vardiya"),
                Of((day, shift) => day >= from && shift == no))).ToList(),
            machines.Select(m => new MachineReportResponse(m.Id, m.Code, m.Name, Metrics(
                machineProduction[m.Id], machineTime[m.Id], windows.Where(w => w.Day >= from).Sum(w => Available(w, m.CreatedAt.UtcDateTime))))).ToList(),
            await productTask,
            (await scrapTask).Where(s => s.Quantity > 0).OrderByDescending(s => s.Quantity).Select(s => new ScrapReasonResponse(s.Reason, s.Quantity)).ToList(),
            times.Where(t => t.Day >= from && t.Kind != MachineTimeDaily.Run).GroupBy(t => t.Kind)
                .Select(g => new StopResponse(Enum.Parse<StopCategory>(g.Key), g.Sum(t => t.Seconds)))
                .OrderByDescending(t => t.Seconds).ToList());
    }

    public async Task<List<OperatorReportResponse>> GetOperatorsAsync(ReportQuery query, CancellationToken ct)
    {
        var (from, to) = Range(query);
        var machineIds = HasMachineFilter(query) ? await Machines(query).Select(m => m.Id).ToArrayAsync(ct) : null;
        var rows = await db.ProductionDaily.AsNoTracking()
            .Where(p => p.Day >= from && p.Day <= to && p.UserId != 0 && (query.Shift == null || p.Shift == query.Shift) &&
                (machineIds == null || machineIds.Contains(p.MachineId)))
            .GroupBy(p => new { p.UserId, p.Day, p.Shift })
            .Select(g => new { g.Key.UserId, Good = g.Sum(p => p.Quantity), Scrap = g.Sum(p => p.ScrapQuantity), Ideal = g.Sum(p => p.IdealSeconds) })
            .Where(g => g.Good + g.Scrap > 0) // hepsi geri alınmışsa çalışılmış sayılmaz
            .GroupBy(g => g.UserId)
            .Select(g => new { UserId = g.Key, Good = g.Sum(x => x.Good), Scrap = g.Sum(x => x.Scrap), Ideal = g.Sum(x => x.Ideal), Shifts = g.Count() })
            .ToListAsync(ct);
        var names = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        return rows.Select(r =>
            {
                var hours = (double)r.Ideal / 3600;
                return new OperatorReportResponse(r.UserId, names.GetValueOrDefault(r.UserId, "—"), r.Good, r.Scrap, hours, r.Shifts, hours / r.Shifts);
            })
            .OrderByDescending(r => r.StandardHoursPerShift).ToList();
    }

    private static bool HasMachineFilter(ReportQuery query) =>
        query.MachineId != null || query.TypeId != null || !string.IsNullOrWhiteSpace(query.Location);

    private IQueryable<Machine> Machines(ReportQuery query)
    {
        var machines = db.Machines.AsNoTracking();
        if (query.MachineId is { } id) machines = machines.Where(m => m.Id == id);
        if (query.TypeId is { } typeId) machines = machines.Where(m => m.TypeId == typeId);
        if (!string.IsNullOrWhiteSpace(query.Location)) machines = machines.Where(m => m.Location == query.Location);
        return machines;
    }

    private (DateOnly From, DateOnly To) Range(ReportQuery query)
    {
        var to = query.To ?? clock.Today;
        var from = query.From ?? to.AddDays(-(DefaultDays - 1));
        if (from > to)
            throw new InvalidFieldException(nameof(query.From), "Başlangıç tarihi bitişten sonra olamaz.");
        if (to.DayNumber - from.DayNumber >= MaxDays)
            throw new InvalidFieldException(nameof(query.From), $"En fazla {MaxDays} günlük rapor alınabilir.");
        return (from, to);
    }

    private async Task<List<T>> QueryAsync<T>(string sql, NpgsqlParameter[] parameters, CancellationToken ct)
    {
        await using var own = await contexts.CreateDbContextAsync(ct);
        return await own.Database.SqlQueryRaw<T>(sql, parameters).ToListAsync(ct);
    }

    private static MetricsResponse Metrics(IEnumerable<Production> rows, IEnumerable<KindTime> times, double available)
    {
        long good = 0, scrap = 0, shiftGood = 0, shiftScrap = 0;
        double ideal = 0, run = 0, stop = 0, planned = 0;
        foreach (var r in rows)
        {
            good += r.Good; scrap += r.Scrap; shiftGood += r.ShiftGood; shiftScrap += r.ShiftScrap; ideal += r.Ideal;
        }
        foreach (var t in times)
        {
            if (t.Kind == MachineTimeDaily.Run) run += t.Seconds;
            else if (t.Kind is nameof(StopCategory.PlannedMaintenance) or nameof(StopCategory.OutOfUse)) planned += t.Seconds;
            else stop += t.Seconds;
        }

        // Hiç çalışmayan veya üretmeyen dönemde oran yoktur; %0 yazmak yanıltıcı olurdu.
        double? availability = run + stop > 0 ? run / (run + stop) : null;
        double? performance = run > 0 ? ideal / run : null;
        double? quality = shiftGood + shiftScrap > 0 ? (double)shiftGood / (shiftGood + shiftScrap) : null;
        // Standart süre gerçekçi değilse performans %100'ü aşar; OEE en çok %100 olabilir.
        var oee = availability * Math.Min(performance ?? 0, 1) * (quality ?? (run > 0 ? 0 : null));
        return new MetricsResponse(good, scrap, run, stop, planned, Math.Max(0, available - run - stop - planned),
            availability, performance, quality, oee);
    }
}
