using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

/// <summary>Beklenen değerler elle hesaplanmıştır. Varsayılan vardiyalar: 08–16, 16–24, 00–08; pazar kapalı.</summary>
[Collection("api")]
public class ReportTests(ApiFixture api)
{
    private Task<ReportResponse?> ReportAsync(string query) =>
        api.As(Role.Management).GetFromJsonAsync<ReportResponse>($"/api/reports?{query}", ApiFixture.Json);

    // İstanbul saati. 2019'da yaz saati uygulaması yoktu (UTC+3).
    private static DateTimeOffset At(string local) => DateTimeOffset.Parse(local + "+03:00").ToUniversalTime();

    /// <summary>Geçmişe ait, birim süresi 10 sn olan bir iş ve makine kurar; sonra özetleri yeniden hesaplatır.</summary>
    private async Task<int> SeedAsync(Action<AppDbContext, WorkOrder> add)
    {
        return await api.WithDbAsync(async db =>
        {
            var order = new WorkOrder
            {
                Machine = new Machine { Code = ApiFixture.NewCode("R"), Name = "Pres", CreatedAt = At("2019-01-01 00:00") },
                Product = new Product { StockCode = ApiFixture.NewCode("R"), Name = "Vida", UnitProductionSeconds = 99 },
                UnitProductionSeconds = 10, TargetQuantity = 1_000_000, ProducedQuantity = 1,
                Status = WorkOrderStatus.Pending, StartedAt = At("2019-01-01 08:00")
            };
            db.WorkOrders.Add(order);
            await db.SaveChangesAsync();
            add(db, order);
            foreach (var record in db.ChangeTracker.Entries<ProductionRecord>().Select(e => e.Entity).ToList())
                await db.SetShiftAsync(record, default);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlAsync($"SELECT rebuild_summaries()");
            return order.MachineId;
        });
    }

    private static ProductionRecord Record(WorkOrder order, string at, int quantity, int scrap = 0, ScrapReason? reason = null, bool voided = false) =>
        new()
        {
            WorkOrderId = order.Id, Quantity = quantity, ScrapQuantity = scrap, ScrapReason = reason,
            RecordedAt = At(at), VoidedAt = voided ? DateTimeOffset.UtcNow : null
        };

    private static WorkOrderRun Run(WorkOrder order, string start, string end) => new()
    {
        WorkOrderId = order.Id, MachineId = order.MachineId, StartedAt = At(start), EndedAt = At(end), EndReason = RunEndReason.Paused
    };

    private static MachineStatusChange Stop(WorkOrder order, StopCategory category, string start, string end) => new()
    {
        MachineId = order.MachineId, Status = MachineStatus.Maintenance, Category = category, StartedAt = At(start), EndedAt = At(end)
    };

    [Fact]
    public async Task Production_IsGroupedByShiftDayWithoutVoidedRecords()
    {
        // 6 Mayıs 2019 pazartesi
        var machineId = await SeedAsync((db, order) => db.ProductionRecords.AddRange(
            Record(order, "2019-05-06 07:59", 1),                          // gece vardiyası
            Record(order, "2019-05-06 08:00", 10),                         // gündüz başı
            Record(order, "2019-05-06 15:59", 20, 2, ScrapReason.Setup),   // gündüz sonu
            Record(order, "2019-05-06 23:59", 40),                         // akşam
            Record(order, "2019-05-07 00:00", 80),                         // ertesi günün gecesi
            Record(order, "2019-05-07 12:00", 500, voided: true),
            Record(order, "2019-05-12 12:00", 0, 5, ScrapReason.Material), // pazar: vardiya dışı
            Record(order, "2019-05-13 00:00", 1000)));                     // aralık dışı

        var report = await ReportAsync($"from=2019-05-06&to=2019-05-12&machineId={machineId}");
        Assert.Equal([71L, 80L, 0L, 0L, 0L, 0L, 0L], report!.Days.Select(d => d.Metrics.Quantity));
        Assert.Equal([("Gündüz", 30L), ("Akşam", 40L), ("Gece", 81L), ("Vardiya dışı", 0L)], report.Shifts.Select(s => (s.Name, s.Metrics.Quantity)));
        Assert.Equal((151L, 7L), (report.Total.Quantity, report.Total.ScrapQuantity));
        Assert.Equal([ScrapReason.Material, ScrapReason.Setup], report.ScrapReasons.Select(r => r.Reason));
        Assert.Equal((151L, 7L), Assert.Single(report.Products) is var p ? (p.Quantity, p.ScrapQuantity) : default);

        var evening = await ReportAsync($"from=2019-05-06&to=2019-05-12&machineId={machineId}&shift=2");
        Assert.Equal(40, evening!.Total.Quantity);

        // Sonraki hafta için "önceki dönem" bu haftadır.
        Assert.Equal(151, (await ReportAsync($"from=2019-05-13&to=2019-05-19&machineId={machineId}"))!.Previous.Quantity);
    }

    [Fact]
    public async Task Report_CanBeLimitedToMachineTypeAndLocation()
    {
        var location = ApiFixture.NewCode("Hat");
        var type = await (await api.Admin.PostAsJsonAsync("/api/machine-types", new { name = location })).ReadAsync<DefinitionResponse>();
        var ids = new List<int>();
        foreach (var quantity in new[] { 10, 20, 40 })
            ids.Add(await SeedAsync((db, order) => db.ProductionRecords.Add(Record(order, "2019-03-05 09:00", quantity, 1, ScrapReason.Setup))));
        // İlk ikisi aynı tipte, son ikisi aynı konumda.
        await api.WithDbAsync(db => db.Machines.Where(m => m.Id == ids[0] || m.Id == ids[1]).ExecuteUpdateAsync(m => m.SetProperty(x => x.TypeId, type.Id)));
        await api.WithDbAsync(db => db.Machines.Where(m => m.Id == ids[1] || m.Id == ids[2]).ExecuteUpdateAsync(m => m.SetProperty(x => x.Location, location)));

        async Task CheckAsync(string filter, long quantity, int machines)
        {
            var report = (await ReportAsync("from=2019-03-05&to=2019-03-05&" + filter))!;
            Assert.Equal((quantity, (long)machines, machines, quantity), (report.Total.Quantity, report.Total.ScrapQuantity, report.Machines.Count, report.Products.Sum(p => p.Quantity)));
            Assert.Equal(machines, report.ScrapReasons.Sum(r => r.Quantity));
        }
        await CheckAsync($"typeId={type.Id}", 30, 2);
        await CheckAsync($"location={location}", 60, 2);
        await CheckAsync($"typeId={type.Id}&location={location}", 20, 1);
        await CheckAsync($"location={location}&machineId={ids[0]}", 0, 0);
        Assert.Empty((await api.As(Role.Management).GetFromJsonAsync<List<OperatorReportResponse>>(
            $"/api/reports/operators?from=2019-03-05&to=2019-03-05&location=yok-boyle", ApiFixture.Json))!);
    }

    [Fact]
    public async Task Oee_CountsOnlyShiftHoursAndUnplannedStops()
    {
        var machineId = await SeedAsync((db, order) =>
        {
            // Cumartesi (11 Mayıs) 20:00'de açık unutulup pazartesi 09:00'da kapatılan iş:
            // cumartesi akşam 4 sa + pazartesi gece 8 sa + gündüz 1 sa = 13 saat. Pazar sayılmaz.
            db.WorkOrderRuns.Add(Run(order, "2019-05-11 20:00", "2019-05-13 09:00"));
            db.MachineStatusChanges.AddRange(
                Stop(order, StopCategory.Breakdown, "2019-05-13 09:00", "2019-05-13 11:00"),            // 2 sa
                Stop(order, StopCategory.PlannedMaintenance, "2019-05-13 11:00", "2019-05-13 14:00"));  // 3 sa
            db.ProductionRecords.AddRange(
                Record(order, "2019-05-13 08:30", 2000, 340, ScrapReason.Setup),  // 2.340 × 10 sn = 6,5 saat
                Record(order, "2019-05-12 10:00", 999));                          // pazar: OEE'ye girmez
        });

        var report = await ReportAsync($"from=2019-05-11&to=2019-05-13&machineId={machineId}");
        var total = report!.Total;
        Assert.Equal(2999, total.Quantity);
        Assert.Equal((13 * 3600d, 2 * 3600d, 3 * 3600d), (total.RunSeconds, total.StopSeconds, total.PlannedStopSeconds));
        Assert.Equal(48 * 3600 - 18 * 3600, total.IdleSeconds, 3); // iki çalışma günü × 24 saat
        Assert.Equal(13 / 15d, total.Availability!.Value, 6);
        Assert.Equal(0.5, total.Performance!.Value, 6);
        Assert.Equal(2000 / 2340d, total.Quality!.Value, 6);
        Assert.Equal(13 / 15d * 0.5 * 2000 / 2340, total.Oee!.Value, 6);
        Assert.Equal([StopCategory.PlannedMaintenance, StopCategory.Breakdown], report.Stops.Select(s => s.Category));
        Assert.Equal([4d, 0d, 9d], report.Days.Select(d => d.Metrics.RunSeconds / 3600));

        // Hiç çalışılmayan günün oranı %0 değil, boştur.
        Assert.Null(report.Days[1].Metrics.Oee);
    }

    [Fact]
    public async Task Summaries_MatchRecordsAfterConcurrentEntriesAndVoids()
    {
        var admin = api.Admin;
        var machine = await (await admin.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode("M"), name = "Pres" })).ReadAsync<MachineResponse>();
        var product = await (await admin.PostAsJsonAsync("/api/products",
            new { stockCode = ApiFixture.NewCode("P"), name = "Vida", unitProductionSeconds = 2.5 })).ReadAsync<ProductResponse>();
        var order = await (await admin.PostAsJsonAsync("/api/work-orders",
            new { machineId = machine.Id, productId = product.Id, targetQuantity = 1000 })).ReadAsync<WorkOrderResponse>();
        await admin.PostAsync($"/api/work-orders/{order.Id}/start", null);

        var url = $"/api/work-orders/{order.Id}/production-records";
        await Task.WhenAll(Enumerable.Range(1, 20).Select(i => (i % 2 == 0 ? api.As(Role.Operator) : api.As(Role.ShiftLead))
            .PostAsJsonAsync(url, new { quantity = i, scrapQuantity = i % 3, scrapReason = i % 3 == 0 ? null : "Setup" })));
        var ids = await api.WithDbAsync(db => db.ProductionRecords.Where(r => r.WorkOrderId == order.Id).Select(r => r.Id).ToListAsync());
        Assert.Equal(20, ids.Count);
        await Task.WhenAll(ids.Take(7).Concat(ids.Take(7)).Select(id => admin.PostAsync($"{url}/{id}/void", null)));

        await api.WithDbAsync(async db =>
        {
            var records = await db.ProductionRecords.Where(r => r.WorkOrderId == order.Id && r.VoidedAt == null).ToListAsync();
            Assert.Equal(13, records.Count);
            var daily = await db.ProductionDaily.Where(p => p.MachineId == machine.Id).ToListAsync();
            Assert.Equal(records.Sum(r => (long)r.Quantity), daily.Sum(d => d.Quantity));
            Assert.Equal(records.Sum(r => (long)r.ScrapQuantity), daily.Sum(d => d.ScrapQuantity));
            Assert.Equal(records.Sum(r => (r.Quantity + r.ScrapQuantity) * 2.5m), daily.Sum(d => d.IdealSeconds));
            Assert.Equal(records.Sum(r => (long)r.ScrapQuantity), await db.ScrapDaily.Where(s => s.MachineId == machine.Id).SumAsync(s => s.Quantity));

            // Anında güncellenen özet ile baştan kurulan özet aynıdır (geri alınıp sıfırlanan satırlar dışında).
            static List<string> Rows(IEnumerable<ProductionDaily> rows) => rows.Where(r => r.Quantity + r.ScrapQuantity > 0)
                .Select(r => $"{r.Day}/{r.Shift}/{r.UserId}/{r.Quantity}/{r.ScrapQuantity}/{r.IdealSeconds}").Order().ToList();
            await db.Database.ExecuteSqlAsync($"SELECT rebuild_summaries()");
            Assert.Equal(Rows(daily), Rows(await db.ProductionDaily.AsNoTracking().Where(p => p.MachineId == machine.Id).ToListAsync()));
            return true;
        });

        var operators = await api.As(Role.Management).GetFromJsonAsync<List<OperatorReportResponse>>($"/api/reports/operators?machineId={machine.Id}", ApiFixture.Json);
        Assert.Equal(2, operators!.Count);
        Assert.Equal((await ReportAsync($"machineId={machine.Id}"))!.Total.Quantity, operators.Sum(o => o.Quantity));
    }

    [Fact]
    public async Task OpenRunAndStop_AreCountedLive()
    {
        var now = DateTimeOffset.UtcNow;
        var machineId = await SeedAsync((db, order) =>
        {
            order.Status = WorkOrderStatus.InProgress;
            db.WorkOrderRuns.Add(new WorkOrderRun { WorkOrderId = order.Id, MachineId = order.MachineId, StartedAt = now.AddDays(-7) });
        });
        // Yedi günde altı çalışma günü vardır; her biri 24 saat.
        var run = (await ReportAsync($"machineId={machineId}"))!.Total.RunSeconds;
        Assert.InRange(run, 6 * 86400 - 60, 6 * 86400 + 60);

        await api.Admin.PutAsJsonAsync($"/api/machines/{machineId}/status", new { status = "Maintenance", category = "Breakdown" });
        var after = (await ReportAsync($"machineId={machineId}"))!.Total;
        Assert.InRange(after.RunSeconds, run - 1, run + 60);
        var board = await api.As(Role.Management).GetFromJsonAsync<List<MachineBoardResponse>>("/api/dashboard/machines", ApiFixture.Json);
        var tile = board!.Single(m => m.Id == machineId);
        Assert.Equal((MachineStatus.Maintenance, StopCategory.Breakdown, null), (tile.Status, tile.StopCategory!.Value, tile.WorkOrderId));
    }

    [Fact]
    public async Task InvalidRanges_Return400()
    {
        Assert.Equal(30, (await ReportAsync(""))!.Days.Count);
        foreach (var query in new[] { "from=2001-03-12&to=2001-03-10", "from=2001-01-01&to=2003-01-01", "from=abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.As(Role.Management).GetAsync("/api/reports?" + query)).StatusCode);
    }

    [Fact]
    public async Task Orders_FilterByCreationDay()
    {
        var machineId = await SeedAsync((_, order) => order.CreatedAt = At("2019-05-06 00:30"));
        async Task<int> CountAsync(string query) => (await api.Admin.GetFromJsonAsync<PagedResult<WorkOrderResponse>>(
            $"/api/work-orders?machineId={machineId}&{query}", ApiFixture.Json))!.TotalCount;
        Assert.Equal(1, await CountAsync("createdFrom=2019-05-06&createdTo=2019-05-06"));
        Assert.Equal(0, await CountAsync("createdTo=2019-05-05"));
        Assert.Equal(0, await CountAsync("createdFrom=2019-05-07"));
    }

    [Fact]
    public void ShorterShiftSettings_ReplaceDefaultsCompletely()
    {
        // Gerçek appsettings.json üzerine ortam değişkeniyle gelen ayarlar gibi.
        var settings = new Dictionary<string, string?> { ["Factory:Shifts:0:Start"] = "08:00", ["Factory:Shifts:0:End"] = "18:00" };
        for (var day = 1; day <= 5; day++) settings[$"Factory:WorkingDays:{day - 1}"] = day.ToString();
        IConfiguration Build(Dictionary<string, string?> extra) => new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json")).AddInMemoryCollection(extra).Build();

        var custom = new FactoryClock(Build(settings), TimeProvider.System);
        Assert.Equal([1, 2, 3, 4, 5], custom.WorkingDays);
        Assert.Single(custom.Shifts);
        var standard = new FactoryClock(Build([]), TimeProvider.System);
        Assert.Equal((3, 6), (standard.Shifts.Count, standard.WorkingDays.Length));
    }

    [Theory]
    [InlineData("22:00", "06:00", "05:00", "13:00")] // çakışan
    [InlineData("8", "16:00", "16:00", "00:00")]     // biçimi bozuk
    public void InvalidShiftSettings_StopTheApplication(string start1, string end1, string start2, string end2)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Factory:Shifts:0:Start"] = start1, ["Factory:Shifts:0:End"] = end1,
            ["Factory:Shifts:1:Start"] = start2, ["Factory:Shifts:1:End"] = end2, ["Factory:WorkingDays:0"] = "1"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => new FactoryClock(configuration, TimeProvider.System));
    }
}
