using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

[Collection("api")]
public class WorkOrderTests(ApiFixture api)
{
    private readonly HttpClient _client = api.Admin;

    private async Task<MachineResponse> CreateMachineAsync(string status = "Active", string name = "Pres") =>
        await (await _client.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode("M"), name, status }))
            .ReadAsync<MachineResponse>();

    private async Task<ProductResponse> CreateProductAsync(string name = "Vida") =>
        await (await _client.PostAsJsonAsync("/api/products",
            new { stockCode = ApiFixture.NewCode("P"), name, unitProductionSeconds = 2 })).ReadAsync<ProductResponse>();

    private async Task<WorkOrderResponse> CreateOrderAsync(int? machineId = null, int target = 100, int? productId = null)
    {
        var response = await _client.PostAsJsonAsync("/api/work-orders", new
        {
            machineId = machineId ?? (await CreateMachineAsync()).Id,
            productId = productId ?? (await CreateProductAsync()).Id,
            targetQuantity = target
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<WorkOrderResponse>();
    }

    private async Task<WorkOrderResponse> CreateStartedOrderAsync(int target = 100)
    {
        var order = await CreateOrderAsync(target: target);
        Assert.Equal(HttpStatusCode.OK, (await StartAsync(order.Id)).StatusCode);
        return order;
    }

    private Task<HttpResponseMessage> StartAsync(long id) => _client.PostAsync($"/api/work-orders/{id}/start", null);
    private Task<HttpResponseMessage> CancelAsync(long id) => _client.PostAsync($"/api/work-orders/{id}/cancel", null);

    private Task<HttpResponseMessage> ProduceAsync(long id, object quantity, Guid? requestId = null) =>
        _client.PostAsJsonAsync($"/api/work-orders/{id}/production-records", new { quantity, requestId });

    private async Task<WorkOrderResponse> GetAsync(long id) =>
        (await _client.GetFromJsonAsync<WorkOrderResponse>($"/api/work-orders/{id}", ApiFixture.Json))!;

    private Task<PagedResult<WorkOrderResponse>?> ListAsync(string query) =>
        _client.GetFromJsonAsync<PagedResult<WorkOrderResponse>>($"/api/work-orders?{query}", ApiFixture.Json);

    private async Task AssertRecordsMatchAsync(long id, int expectedTotal)
    {
        var sum = await api.WithDbAsync(db => db.ProductionRecords.Where(r => r.WorkOrderId == id).SumAsync(r => r.Quantity));
        Assert.Equal(expectedTotal, sum);
        Assert.Equal(expectedTotal, (await GetAsync(id)).ProducedQuantity);
    }

    [Fact]
    public async Task FullLifecycle_CompletesAutomaticallyAtTarget()
    {
        var created = await CreateOrderAsync();
        Assert.Equal((WorkOrderStatus.Pending, 0), (created.Status, created.ProducedQuantity));
        Assert.Null(created.StartedAt);

        var started = await (await StartAsync(created.Id)).ReadAsync<WorkOrderResponse>();
        Assert.Equal(WorkOrderStatus.InProgress, started.Status);
        Assert.NotNull(started.StartedAt);

        var partial = await ProduceAsync(created.Id, 60);
        Assert.Equal(HttpStatusCode.Created, partial.StatusCode);
        Assert.Equal(WorkOrderStatus.InProgress, (await partial.ReadAsync<WorkOrderResponse>()).Status);

        var completed = await (await ProduceAsync(created.Id, 40)).ReadAsync<WorkOrderResponse>();
        Assert.Equal((WorkOrderStatus.Completed, 100), (completed.Status, completed.ProducedQuantity));
        Assert.NotNull(completed.CompletedAt);

        var records = await _client.GetFromJsonAsync<PagedResult<ProductionRecordResponse>>(
            $"/api/work-orders/{created.Id}/production-records", ApiFixture.Json);
        Assert.Equal([40, 60], records!.Items.Select(r => r.Quantity));

        // Tamamlanınca makine boşalır, yeni iş başlatılabilir.
        var next = await CreateOrderAsync(created.MachineId);
        Assert.Equal(HttpStatusCode.OK, (await StartAsync(next.Id)).StatusCode);
    }

    [Fact]
    public async Task Create_InvalidRequests_Return400()
    {
        var machineId = (await CreateMachineAsync()).Id;
        var productId = (await CreateProductAsync()).Id;
        object[] bodies =
        [
            new { productId, targetQuantity = 5 },
            new { machineId, targetQuantity = 5 },
            new { machineId, productId },
            new { machineId, productId, targetQuantity = 0 },
            new { machineId, productId, targetQuantity = -1 },
            new { machineId, productId, targetQuantity = 1.5 },
            new { machineId = 999999, productId, targetQuantity = 5 },
            new { machineId, productId = 999999, targetQuantity = 5 }
        ];
        foreach (var body in bodies)
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/work-orders", body)).StatusCode);
    }

    [Theory]
    [InlineData("Passive")]
    [InlineData("Maintenance")]
    public async Task Start_OnInactiveMachine_Returns409(string status)
    {
        var order = await CreateOrderAsync((await CreateMachineAsync(status)).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await StartAsync(order.Id)).StatusCode);
        Assert.Equal(WorkOrderStatus.Pending, (await GetAsync(order.Id)).Status);
    }

    [Fact]
    public async Task InvalidTransitions_Return409()
    {
        var pending = await CreateOrderAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await ProduceAsync(pending.Id, 1)).StatusCode);

        var completed = await CreateStartedOrderAsync(target: 1);
        Assert.Equal(HttpStatusCode.Conflict, (await StartAsync(completed.Id)).StatusCode);
        await ProduceAsync(completed.Id, 1);

        var cancelled = await CreateStartedOrderAsync();
        await ProduceAsync(cancelled.Id, 30);
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync(cancelled.Id)).StatusCode);

        foreach (var id in new[] { completed.Id, cancelled.Id })
        {
            Assert.Equal(HttpStatusCode.Conflict, (await StartAsync(id)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await CancelAsync(id)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await ProduceAsync(id, 1)).StatusCode);
        }

        // İptal, girilmiş üretimi silmez.
        await AssertRecordsMatchAsync(cancelled.Id, 30);
    }

    [Fact]
    public async Task UnknownOrder_Returns404()
    {
        const long id = 999999999999;
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/work-orders/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/work-orders/{id}/production-records")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await StartAsync(id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CancelAsync(id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ProduceAsync(id, 1)).StatusCode);
    }

    [Fact]
    public async Task Produce_InvalidOrExcessQuantity_ChangesNothing()
    {
        var order = await CreateStartedOrderAsync();
        await ProduceAsync(order.Id, 90);

        foreach (var quantity in new object[] { 0, -5, 1.5, "abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await ProduceAsync(order.Id, quantity)).StatusCode);

        var excess = await ProduceAsync(order.Id, 11);
        Assert.Equal(HttpStatusCode.Conflict, excess.StatusCode);
        Assert.Contains("En fazla 10 girilebilir", (await excess.ReadAsync<ProblemDetails>()).Detail);
        await AssertRecordsMatchAsync(order.Id, 90);
    }

    [Fact]
    public async Task Produce_Concurrently_NeverExceedsTarget()
    {
        var order = await CreateStartedOrderAsync();
        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => ProduceAsync(order.Id, 7)));

        // 14 x 7 = 98; on beşinci giriş hedefi aşar.
        Assert.Equal(14, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(26, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        await AssertRecordsMatchAsync(order.Id, 98);
        Assert.Equal(WorkOrderStatus.InProgress, (await GetAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Produce_SameRequestConcurrently_IsCountedOnce()
    {
        var order = await CreateStartedOrderAsync();
        var requestId = Guid.NewGuid();

        // Hedefin tamamı: ilk istek işi tamamlar, tekrarlar yine de başarılı görünmelidir.
        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ProduceAsync(order.Id, 100, requestId)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        await AssertRecordsMatchAsync(order.Id, 100);

        var other = await CreateStartedOrderAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await ProduceAsync(other.Id, 100, requestId)).StatusCode);
        await AssertRecordsMatchAsync(other.Id, 0);
    }

    [Fact]
    public async Task Start_ConcurrentlyOnSameMachine_OnlyOneSucceeds()
    {
        var machine = await CreateMachineAsync();
        var product = await CreateProductAsync();
        var orders = new List<WorkOrderResponse>();
        for (var i = 0; i < 10; i++) orders.Add(await CreateOrderAsync(machine.Id, productId: product.Id));

        var responses = await Task.WhenAll(orders.Select(o => StartAsync(o.Id)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task StartAndMaintenance_Concurrently_NeverLeaveOrderRunning()
    {
        for (var i = 0; i < 15; i++)
        {
            var order = await CreateOrderAsync();
            var start = StartAsync(order.Id);
            var maintenance = _client.PutAsJsonAsync($"/api/machines/{order.MachineId}/status",
                new { status = "Maintenance", category = "PlannedMaintenance" });
            var responses = await Task.WhenAll(start, maintenance);

            // Durdurma her zaman kazanır: iş ya hiç başlamaz ya da başladıktan sonra duraklar.
            Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);
            Assert.Equal(WorkOrderStatus.Pending, (await GetAsync(order.Id)).Status);
            Assert.False(await api.WithDbAsync(db => db.WorkOrderRuns.AnyAsync(r => r.WorkOrderId == order.Id && r.EndedAt == null)));
        }
    }

    [Fact]
    public async Task CancelAndProduce_Concurrently_StayConsistent()
    {
        for (var i = 0; i < 15; i++)
        {
            var order = await CreateStartedOrderAsync(target: 10);
            var responses = await Task.WhenAll(CancelAsync(order.Id), ProduceAsync(order.Id, 10));

            // Aynı anda gelen iki işlemden hangisi önce kilidi alırsa diğeri reddedilir.
            Assert.Single(responses, r => r.IsSuccessStatusCode);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            await AssertRecordsMatchAsync(order.Id, responses[1].IsSuccessStatusCode ? 10 : 0);
        }
    }

    [Fact]
    public async Task List_CombinesFiltersAndPagesNewestFirst()
    {
        var machine = await CreateMachineAsync();
        var product = await CreateProductAsync();
        var ids = new List<long>();
        for (var i = 0; i < 5; i++) ids.Add((await CreateOrderAsync(machine.Id, productId: product.Id)).Id);
        await CancelAsync(ids[4]);

        var page = await ListAsync($"machineId={machine.Id}&productId={product.Id}&status=Pending&page=1&pageSize=3");
        Assert.Equal(4, page!.TotalCount);
        Assert.Equal([ids[3], ids[2], ids[1]], page.Items.Select(o => o.Id));

        var beyond = await ListAsync($"machineId={machine.Id}&page=1000000&pageSize=100");
        Assert.Empty(beyond!.Items);
        Assert.Equal(5, beyond.TotalCount);
    }

    [Theory]
    [InlineData("ışık")]
    [InlineData("IŞIK")]
    [InlineData("Işık ünitesi")]
    [InlineData("IŞIK ÜNİTESİ")]
    public async Task Search_IgnoresCaseIncludingTurkishLetters(string text)
    {
        var order = await CreateOrderAsync((await CreateMachineAsync(name: "IŞIK Ünitesi")).Id);
        var page = await ListAsync($"machineId={order.MachineId}&search={Uri.EscapeDataString(text)}");
        Assert.Equal(order.Id, Assert.Single(page!.Items).Id);
    }

    [Fact]
    public async Task Search_MatchesOrderNumberAndProduct()
    {
        var order = await CreateOrderAsync();
        foreach (var text in new[] { $"{order.Id}", $"#{order.Id}", order.ProductStockCode })
        {
            var page = await ListAsync($"pageSize=100&search={Uri.EscapeDataString(text)}");
            Assert.Contains(page!.Items, o => o.Id == order.Id);
        }
        Assert.Empty((await ListAsync("search=boyle-bir-sey-yok"))!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/work-orders?search=a%00b")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_ReflectsChangesAndExcludesCancelledQuantities()
    {
        // Testler sırayla çalıştığı için aradaki fark yalnızca bu testten gelir.
        var before = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard", ApiFixture.Json);

        var active = await CreateStartedOrderAsync(target: 1_000_000_000);
        await ProduceAsync(active.Id, 900_000_000);
        var second = await CreateStartedOrderAsync(target: 1_000_000_000);
        await ProduceAsync(second.Id, 1_000_000_000);
        var third = await CreateStartedOrderAsync(target: 1_000_000_000);
        await ProduceAsync(third.Id, 1_000_000_000);
        var cancelled = await CreateStartedOrderAsync(target: 500);
        await ProduceAsync(cancelled.Id, 100);
        await CancelAsync(cancelled.Id);
        await CreateOrderAsync(target: 50);

        var after = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard", ApiFixture.Json);

        Assert.Equal(5, after!.TotalOrders - before!.TotalOrders);
        Assert.Equal(1, after.PendingOrders - before.PendingOrders);
        Assert.Equal(1, after.ActiveOrders - before.ActiveOrders);
        Assert.Equal(2, after.CompletedOrders - before.CompletedOrders);
        Assert.Equal(1, after.CancelledOrders - before.CancelledOrders);
        // Toplam, int sınırını (2,1 milyar) aşsa da doğru olmalıdır.
        Assert.Equal(3_000_000_050, after.TargetQuantity - before.TargetQuantity);
        Assert.Equal(2_900_000_000, after.ProducedQuantity - before.ProducedQuantity);
        Assert.Equal(900_000_000, after.TopMachines.Single(m => m.MachineId == active.MachineId).ProducedQuantity);
        Assert.InRange(after.TopMachines.Count, 3, 10);
    }

    [Fact]
    public async Task List_SortsByEveryColumn()
    {
        // a: iptal %0, b: tamamlandı %100, c: devam ediyor %50, d: bekliyor %0
        var product = await CreateProductAsync();
        var a = await CreateOrderAsync(productId: product.Id);
        await CancelAsync(a.Id);
        var b = await CreateOrderAsync(productId: product.Id);
        await StartAsync(b.Id);
        await ProduceAsync(b.Id, 100);
        var c = await CreateOrderAsync(productId: product.Id);
        await StartAsync(c.Id);
        await ProduceAsync(c.Id, 50);
        var d = await CreateOrderAsync(productId: product.Id);
        var byMachine = new[] { a, b, c, d }.OrderBy(o => o.MachineCode, StringComparer.Ordinal).Select(o => o.Id).ToArray();

        async Task AssertOrderAsync(string sort, params long[] expected)
        {
            var asc = await ListAsync($"productId={product.Id}&sort={sort}&desc=false");
            var desc = await ListAsync($"productId={product.Id}&sort={sort}&desc=true");
            Assert.Equal(expected, asc!.Items.Select(o => o.Id));
            Assert.Equal(expected.Reverse(), desc!.Items.Select(o => o.Id));
        }

        await AssertOrderAsync("id", a.Id, b.Id, c.Id, d.Id);
        await AssertOrderAsync("createdAt", a.Id, b.Id, c.Id, d.Id);
        await AssertOrderAsync("status", d.Id, c.Id, b.Id, a.Id);
        await AssertOrderAsync("progress", a.Id, d.Id, c.Id, b.Id);
        await AssertOrderAsync("machine", byMachine);
        await AssertOrderAsync("product", a.Id, b.Id, c.Id, d.Id);
    }

    private Task<HttpResponseMessage> ReportAsync(long id, object body) =>
        _client.PostAsJsonAsync($"/api/work-orders/{id}/production-records", body);

    private async Task<IReadOnlyList<ProductionRecordResponse>> RecordsAsync(long id) =>
        (await _client.GetFromJsonAsync<PagedResult<ProductionRecordResponse>>(
            $"/api/work-orders/{id}/production-records", ApiFixture.Json))!.Items;

    [Fact]
    public async Task Scrap_IsTrackedButDoesNotCountTowardsTarget()
    {
        var order = await CreateStartedOrderAsync(target: 100);

        var first = await (await ReportAsync(order.Id, new { quantity = 95, scrapQuantity = 5, scrapReason = "Setup", operatorName = "Başkası" }))
            .ReadAsync<WorkOrderResponse>();
        Assert.Equal((95, 5L, WorkOrderStatus.InProgress), (first.ProducedQuantity, first.ScrapQuantity, first.Status));

        // Yalnızca fire bildirimi de geçerlidir.
        Assert.Equal(HttpStatusCode.Created, (await ReportAsync(order.Id, new { quantity = 0, scrapQuantity = 3, scrapReason = "Material" })).StatusCode);
        var done = await (await ReportAsync(order.Id, new { quantity = 5 })).ReadAsync<WorkOrderResponse>();
        Assert.Equal((100, 8L, WorkOrderStatus.Completed), (done.ProducedQuantity, done.ScrapQuantity, done.Status));

        var records = await RecordsAsync(order.Id);
        // Ad istekten değil, giriş yapan hesaptan gelir.
        Assert.Equal((5, ScrapReason.Setup, "Yönetici"), (records[2].ScrapQuantity, records[2].ScrapReason!.Value, records[2].OperatorName));
    }

    [Fact]
    public async Task Scrap_InvalidRequests_Return400()
    {
        var order = await CreateStartedOrderAsync();
        object[] bodies =
        [
            new { quantity = 0 },
            new { scrapQuantity = 5, scrapReason = "Setup" },
            new { quantity = 1, scrapQuantity = 5 },
            new { quantity = 1, scrapQuantity = -1, scrapReason = "Setup" },
            new { quantity = 1, scrapQuantity = 1, scrapReason = "Bilinmeyen" }
        ];
        foreach (var body in bodies)
            Assert.Equal(HttpStatusCode.BadRequest, (await ReportAsync(order.Id, body)).StatusCode);
        await AssertRecordsMatchAsync(order.Id, 0);
    }

    [Fact]
    public async Task Void_RestoresTotalsAndKeepsHistory()
    {
        var order = await CreateStartedOrderAsync(target: 100);
        await ReportAsync(order.Id, new { quantity = 60, scrapQuantity = 4, scrapReason = "Setup" });
        await ReportAsync(order.Id, new { quantity = 10 });
        var wrong = (await RecordsAsync(order.Id))[1];
        var url = $"/api/work-orders/{order.Id}/production-records/{wrong.Id}/void";

        // Aynı anda iki kez geri alınsa da miktar bir kez düşer.
        var responses = await Task.WhenAll(_client.PostAsync(url, null), _client.PostAsync(url, null));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);

        var current = await GetAsync(order.Id);
        Assert.Equal((10, 0L), (current.ProducedQuantity, current.ScrapQuantity));
        Assert.NotNull((await RecordsAsync(order.Id))[1].VoidedAt);

        // Başka işin kaydı bu adresle geri alınamaz.
        var other = await CreateStartedOrderAsync();
        var kept = (await RecordsAsync(order.Id))[0].Id;
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PostAsync($"/api/work-orders/{other.Id}/production-records/{kept}/void", null)).StatusCode);

        // Biten işin sağlam üretimi geri alınırsa iş duraklatılmış olarak yeniden açılır.
        await ReportAsync(order.Id, new { quantity = 90 });
        var reopened = await (await _client.PostAsync($"/api/work-orders/{order.Id}/production-records/{kept}/void", null))
            .ReadAsync<WorkOrderResponse>();
        Assert.Equal((WorkOrderStatus.Pending, true, 90), (reopened.Status, reopened.IsPaused, reopened.ProducedQuantity));
        Assert.Null(reopened.CompletedAt);
    }

    [Fact]
    public async Task Void_RetryOfVoidedRequest_IsNotSilentlyAccepted()
    {
        var order = await CreateStartedOrderAsync(target: 100);
        var requestId = Guid.NewGuid();
        await ProduceAsync(order.Id, 10, requestId);
        var record = Assert.Single(await RecordsAsync(order.Id));
        await _client.PostAsync($"/api/work-orders/{order.Id}/production-records/{record.Id}/void", null);

        // "Kaydedildi" denseydi kullanıcı sayılmayan bir üretimi sayılmış sanırdı.
        Assert.Equal(HttpStatusCode.Conflict, (await ProduceAsync(order.Id, 10, requestId)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ProduceAsync(order.Id, 10, Guid.NewGuid())).StatusCode);
        Assert.Equal(10, (await GetAsync(order.Id)).ProducedQuantity);
    }

    [Fact]
    public async Task Planning_CanBeEditedWhileOpenOnly()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var order = await CreateStartedOrderAsync(target: 1);
        Assert.Equal(WorkOrderPriority.Normal, order.Priority);
        var url = $"/api/work-orders/{order.Id}";

        var updated = await (await _client.PutAsJsonAsync(url, new { priority = "Urgent", dueDate = today.AddDays(3), note = " Acele " }))
            .ReadAsync<WorkOrderResponse>();
        Assert.Equal((WorkOrderPriority.Urgent, today.AddDays(3), "Acele"), (updated.Priority, updated.DueDate, updated.Note));

        var past = await _client.PutAsJsonAsync(url, new { priority = "Urgent", dueDate = today.AddDays(-3) });
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Contains("DueDate", (await past.ReadAsync<ValidationProblemDetails>()).Errors.Keys);

        await ReportAsync(order.Id, new { quantity = 1 });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PutAsJsonAsync(url, new { priority = "Low" })).StatusCode);
    }

    [Fact]
    public async Task Overdue_IncludesOnlyOpenOrdersPastDueDate()
    {
        var machine = await CreateMachineAsync();
        var past = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        var late = await CreateOrderAsync(machine.Id);
        var cancelled = await CreateOrderAsync(machine.Id);
        await CreateOrderAsync(machine.Id);
        await CancelAsync(cancelled.Id);
        await api.WithDbAsync(db => db.WorkOrders.Where(w => w.Id == late.Id || w.Id == cancelled.Id)
            .ExecuteUpdateAsync(w => w.SetProperty(x => x.DueDate, past)));

        var page = await ListAsync($"machineId={machine.Id}&overdue=true");
        var found = Assert.Single(page!.Items);
        Assert.Equal((late.Id, true), (found.Id, found.IsOverdue));
        Assert.False((await GetAsync(cancelled.Id)).IsOverdue);

        // Geciken işin notu, termini değiştirmeden güncellenebilir.
        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync($"/api/work-orders/{late.Id}", new { dueDate = past, note = "Malzeme bekleniyor" })).StatusCode);
    }

    [Fact]
    public async Task List_SortsByPriorityAndKeepsMissingDueDatesLast()
    {
        var machine = await CreateMachineAsync();
        var product = await CreateProductAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ids = new List<long>();
        foreach (var (priority, days) in new (string, int?)[] { ("Low", 9), ("Urgent", null), ("High", 5) })
        {
            var response = await _client.PostAsJsonAsync("/api/work-orders", new
            {
                machineId = machine.Id, productId = product.Id, targetQuantity = 1, priority,
                dueDate = days is { } d ? today.AddDays(d) : (DateOnly?)null
            });
            ids.Add((await response.ReadAsync<WorkOrderResponse>()).Id);
        }

        async Task<long[]> SortedAsync(string query) =>
            (await ListAsync($"machineId={machine.Id}&{query}"))!.Items.Select(o => o.Id).ToArray();
        Assert.Equal([ids[1], ids[2], ids[0]], await SortedAsync("sort=priority&desc=false"));
        Assert.Equal([ids[2], ids[0], ids[1]], await SortedAsync("sort=dueDate&desc=false"));
        Assert.Equal([ids[0], ids[2], ids[1]], await SortedAsync("sort=dueDate&desc=true"));
        Assert.Equal([ids[1]], await SortedAsync("priority=Urgent"));
    }

    [Fact]
    public async Task ProductChanges_DoNotAffectExistingOrders()
    {
        var product = await CreateProductAsync();
        var order = await CreateOrderAsync(productId: product.Id);
        await _client.PutAsJsonAsync($"/api/products/{product.Id}",
            new { stockCode = product.StockCode, name = "Vida", unitProductionSeconds = 99, isActive = false });

        Assert.Equal(2, (await GetAsync(order.Id)).UnitProductionSeconds);
        Assert.Equal(HttpStatusCode.OK, (await StartAsync(order.Id)).StatusCode);

        var rejected = await _client.PostAsJsonAsync("/api/work-orders",
            new { machineId = order.MachineId, productId = product.Id, targetQuantity = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains("ProductId", (await rejected.ReadAsync<ValidationProblemDetails>()).Errors.Keys);
    }

    [Fact]
    public async Task ProductionReport_GroupsByFactoryDayAndSkipsVoided()
    {
        var order = await CreateStartedOrderAsync(target: 1000);
        await api.WithDbAsync(db =>
        {
            ProductionRecord Record(string at, int quantity, int scrap = 0, ScrapReason? reason = null, bool voided = false) => new()
            {
                WorkOrderId = order.Id, Quantity = quantity, ScrapQuantity = scrap, ScrapReason = reason,
                RecordedAt = DateTimeOffset.Parse(at), VoidedAt = voided ? DateTimeOffset.UtcNow : null
            };
            db.ProductionRecords.AddRange(
                Record("2001-03-10T20:59:00Z", 10),                          // yerel 10 Mart 22:59
                Record("2001-03-10T22:30:00Z", 20, 2, ScrapReason.Setup),    // yerel 11 Mart 00:30
                Record("2001-03-12T10:00:00Z", 0, 5, ScrapReason.Material),
                Record("2001-03-12T11:00:00Z", 500, voided: true),
                Record("2001-03-12T22:30:00Z", 40));                         // yerel 13 Mart, aralık dışı
            return db.SaveChangesAsync();
        });

        var report = await _client.GetFromJsonAsync<ProductionReportResponse>(
            "/api/dashboard/production?from=2001-03-10&to=2001-03-12", ApiFixture.Json);
        Assert.Equal([10L, 20L, 0L], report!.Days.Select(d => d.Quantity));
        Assert.Equal((30L, 7L), (report.Quantity, report.ScrapQuantity));
        Assert.Equal([ScrapReason.Material, ScrapReason.Setup], report.ScrapReasons.Select(r => r.Reason));

        var last30 = await _client.GetFromJsonAsync<ProductionReportResponse>("/api/dashboard/production", ApiFixture.Json);
        Assert.Equal(30, last30!.Days.Count);
        foreach (var query in new[] { "from=2001-03-12&to=2001-03-10", "from=2001-01-01&to=2003-01-01", "from=abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/dashboard/production?" + query)).StatusCode);
    }
}
