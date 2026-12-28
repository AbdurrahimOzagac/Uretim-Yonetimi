using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

/// <summary>Duraklatma, arıza, eksik kapatma, atama ve geri alma yetkileri; her adım kendi rolüyle yapılır.</summary>
[Collection("api")]
public class WorkflowTests(ApiFixture api)
{
    private HttpClient Operator => api.As(Role.Operator);
    private HttpClient Lead => api.As(Role.ShiftLead);

    private async Task<WorkOrderResponse> CreateOrderAsync(int target = 100, int? machineId = null, bool start = true)
    {
        machineId ??= (await (await api.As(Role.Maintenance).PostAsJsonAsync("/api/machines",
            new { code = ApiFixture.NewCode("M"), name = "Pres" })).ReadAsync<MachineResponse>()).Id;
        var product = await (await api.As(Role.Planner).PostAsJsonAsync("/api/products",
            new { stockCode = ApiFixture.NewCode("P"), name = "Vida", unitProductionSeconds = 2 })).ReadAsync<ProductResponse>();
        var order = await (await api.As(Role.Planner).PostAsJsonAsync("/api/work-orders",
            new { machineId, productId = product.Id, targetQuantity = target })).ReadAsync<WorkOrderResponse>();
        return start ? await PostAsync(Operator, order.Id, "start") : order;
    }

    private static async Task<WorkOrderResponse> PostAsync(HttpClient client, long id, string action, object? body = null)
    {
        var response = await client.PostAsJsonAsync($"/api/work-orders/{id}/{action}", body ?? new { });
        Assert.True(response.IsSuccessStatusCode, $"{action}: {response.StatusCode}");
        return await response.ReadAsync<WorkOrderResponse>();
    }

    private Task<WorkOrderResponse> ProduceAsync(long id, int quantity, HttpClient? client = null) =>
        PostAsync(client ?? Operator, id, "production-records", new { quantity });

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, long id, string action, object? body = null) =>
        (await client.PostAsJsonAsync($"/api/work-orders/{id}/{action}", body ?? new { })).StatusCode;

    private async Task<IReadOnlyList<ProductionRecordResponse>> RecordsAsync(long id, HttpClient client) =>
        (await client.GetFromJsonAsync<PagedResult<ProductionRecordResponse>>($"/api/work-orders/{id}/production-records", ApiFixture.Json))!.Items;

    private Task<List<WorkOrderRun>> RunsAsync(long id) =>
        api.WithDbAsync(db => db.WorkOrderRuns.AsNoTracking().Where(r => r.WorkOrderId == id).OrderBy(r => r.Id).ToListAsync());

    [Fact]
    public async Task PauseAndResume_KeepProgressAndRecordRuns()
    {
        var order = await CreateOrderAsync();
        await ProduceAsync(order.Id, 40);

        var paused = await PostAsync(Operator, order.Id, "pause");
        Assert.Equal((WorkOrderStatus.Pending, true, 40), (paused.Status, paused.IsPaused, paused.ProducedQuantity));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Operator, order.Id, "pause"));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Operator, order.Id, "production-records", new { quantity = 1 }));

        // Duraklayınca makine boşalır; araya giren iş bitmeden ilki sürdürülemez.
        var other = await CreateOrderAsync(10, order.MachineId);
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Operator, order.Id, "start"));
        await ProduceAsync(other.Id, 10);

        var resumed = await PostAsync(Operator, order.Id, "start");
        Assert.Equal((WorkOrderStatus.InProgress, false, order.StartedAt), (resumed.Status, resumed.IsPaused, resumed.StartedAt));
        await ProduceAsync(order.Id, 60);

        var runs = await RunsAsync(order.Id);
        Assert.Equal([RunEndReason.Paused, RunEndReason.Completed], runs.Select(r => r.EndReason!.Value));
        Assert.True(runs[0].EndedAt <= runs[1].StartedAt);
    }

    [Fact]
    public async Task ReportFault_PausesOrderAndStopsMachine()
    {
        var order = await CreateOrderAsync();
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(Operator, order.Id, "report-fault"));
        Assert.True((await PostAsync(Operator, order.Id, "report-fault", new { note = "Yağ kaçağı" })).IsPaused);

        var machine = await Operator.GetFromJsonAsync<MachineResponse>($"/api/machines/{order.MachineId}", ApiFixture.Json);
        Assert.Equal(MachineStatus.Maintenance, machine!.Status);
        var change = await api.WithDbAsync(db => db.MachineStatusChanges.SingleAsync(c => c.MachineId == order.MachineId && c.EndedAt == null));
        Assert.Equal((StopCategory.Breakdown, "Yağ kaçağı"), (change.Category!.Value, change.Reason));
        Assert.Equal(RunEndReason.Fault, Assert.Single(await RunsAsync(order.Id)).EndReason);

        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Operator, order.Id, "start"));
        await api.As(Role.Maintenance).PutAsJsonAsync($"/api/machines/{order.MachineId}/status", new { status = "Active" });
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(Operator, order.Id, "start"));
    }

    [Fact]
    public async Task StoppingMachineWhileProducing_PausesOrderAndKeepsTotals()
    {
        for (var i = 0; i < 10; i++)
        {
            var order = await CreateOrderAsync(target: 5);
            var stop = api.As(Role.Maintenance).PutAsJsonAsync($"/api/machines/{order.MachineId}/status",
                new { status = "Maintenance", category = "PlannedMaintenance" });
            var produce = Operator.PostAsJsonAsync($"/api/work-orders/{order.Id}/production-records", new { quantity = 5 });
            await Task.WhenAll(stop, produce);

            Assert.Equal(HttpStatusCode.OK, (await stop).StatusCode);
            var current = await Operator.GetFromJsonAsync<WorkOrderResponse>($"/api/work-orders/{order.Id}", ApiFixture.Json);
            var saved = (await produce).StatusCode == HttpStatusCode.Created;
            Assert.Equal(saved ? (WorkOrderStatus.Completed, 5) : (WorkOrderStatus.Pending, 0), (current!.Status, current.ProducedQuantity));
            Assert.Equal(saved ? RunEndReason.Completed : RunEndReason.MachineStopped, Assert.Single(await RunsAsync(order.Id)).EndReason);
        }
    }

    [Fact]
    public async Task ShortClose_NeedsProductionAndReason()
    {
        var order = await CreateOrderAsync();
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Lead, order.Id, "short-close", new { reason = "Malzeme bitti" }));
        await ProduceAsync(order.Id, 30);
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(Lead, order.Id, "short-close", new { reason = " " }));

        await PostAsync(Operator, order.Id, "pause");
        var closed = await PostAsync(Lead, order.Id, "short-close", new { reason = "Malzeme bitti" });
        Assert.Equal((WorkOrderStatus.Completed, 30, "Malzeme bitti"), (closed.Status, closed.ProducedQuantity, closed.ShortCloseReason));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(Operator, order.Id, "start"));

        // Yanlış kapatıldıysa son giriş geri alınarak iş yeniden açılır.
        var record = Assert.Single(await RecordsAsync(order.Id, Lead));
        var reopened = await PostAsync(Lead, order.Id, $"production-records/{record.Id}/void");
        Assert.Equal((WorkOrderStatus.Pending, true), (reopened.Status, reopened.IsPaused));
        Assert.Null(reopened.ShortCloseReason);
    }

    [Fact]
    public async Task VoidingScrapOnlyRecord_KeepsOrderCompleted()
    {
        var order = await CreateOrderAsync(target: 10);
        await PostAsync(Operator, order.Id, "production-records", new { quantity = 0, scrapQuantity = 3, scrapReason = "Setup" });
        await ProduceAsync(order.Id, 10);

        var scrap = (await RecordsAsync(order.Id, Lead))[1];
        var current = await PostAsync(Lead, order.Id, $"production-records/{scrap.Id}/void");
        Assert.Equal((WorkOrderStatus.Completed, 10, 0L), (current.Status, current.ProducedQuantity, current.ScrapQuantity));
    }

    [Fact]
    public async Task Void_OperatorIsLimitedToOwnRecentEntriesOfOpenOrders()
    {
        var order = await CreateOrderAsync();
        await ProduceAsync(order.Id, 1);        // 3: kendi, eski
        await ProduceAsync(order.Id, 2);        // 2: kendi, yeni
        await ProduceAsync(order.Id, 3, Lead);  // 1: başkasının
        await ProduceAsync(order.Id, 94);       // 0: kendi, işi bitirir
        var ids = (await RecordsAsync(order.Id, Operator)).Select(r => r.Id).ToArray();
        await api.WithDbAsync(db => db.ProductionRecords.Where(r => r.Id == ids[3])
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.RecordedAt, DateTimeOffset.UtcNow.AddHours(-13))));

        // Biten işte operatör hiçbir kaydı geri alamaz; amir alınca iş yeniden açılır.
        Assert.All(await RecordsAsync(order.Id, Operator), r => Assert.False(r.CanVoid));
        Assert.All(await RecordsAsync(order.Id, Lead), r => Assert.True(r.CanVoid));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(Operator, order.Id, $"production-records/{ids[0]}/void"));
        Assert.Equal(6, (await PostAsync(Lead, order.Id, $"production-records/{ids[0]}/void")).ProducedQuantity);

        Assert.Equal([false, false, true, false], (await RecordsAsync(order.Id, Operator)).Select(r => r.CanVoid));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(Operator, order.Id, $"production-records/{ids[1]}/void"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(Operator, order.Id, $"production-records/{ids[3]}/void"));
        Assert.Equal(4, (await PostAsync(Operator, order.Id, $"production-records/{ids[2]}/void")).ProducedQuantity);
        Assert.All(await RecordsAsync(order.Id, api.As(Role.Management)), r => Assert.False(r.CanVoid));
    }

    [Fact]
    public async Task Orders_AreFilteredByMachineProductOperatorAndDueDate()
    {
        var key = ApiFixture.NewCode("F");
        var type = await (await api.Admin.PostAsJsonAsync("/api/machine-types", new { name = key })).ReadAsync<DefinitionResponse>();
        var category = await (await api.Admin.PostAsJsonAsync("/api/product-categories", new { name = key })).ReadAsync<DefinitionResponse>();
        var machine = await (await api.Admin.PostAsJsonAsync("/api/machines",
            new { code = key, name = "Çınar", typeId = type.Id, location = key })).ReadAsync<MachineResponse>();
        var product = await (await api.Admin.PostAsJsonAsync("/api/products",
            new { stockCode = key, name = "Kızak", categoryId = category.Id, unitProductionSeconds = 2 })).ReadAsync<ProductResponse>();
        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(400);
        var order = await (await api.Admin.PostAsJsonAsync("/api/work-orders",
            new { machineId = machine.Id, productId = product.Id, targetQuantity = 5, dueDate = due })).ReadAsync<WorkOrderResponse>();
        var other = await CreateOrderAsync(start: false);

        async Task FindsAsync(string filter, bool found = true)
        {
            var page = await Lead.GetFromJsonAsync<PagedResult<WorkOrderResponse>>($"/api/work-orders?pageSize=100&{filter}", ApiFixture.Json);
            Assert.True(found == page!.Items.Any(o => o.Id == order.Id), filter);
            if (found && filter.Contains(key)) Assert.DoesNotContain(page.Items, o => o.Id == other.Id);
        }

        string[] mine = [$"machine={key}", $"product={key.ToLowerInvariant()}", $"typeId={type.Id}", $"categoryId={category.Id}", $"location={key}",
            $"dueFrom={due:yyyy-MM-dd}&dueTo={due:yyyy-MM-dd}", "unassigned=true"];
        foreach (var filter in mine) await FindsAsync(filter);
        await FindsAsync(string.Join('&', mine));
        await FindsAsync($"machine={key}&product=yok-boyle", false);
        await FindsAsync($"machine={key}&dueFrom={due.AddDays(1):yyyy-MM-dd}", false);
        await FindsAsync($"machine={key}&dueTo={due.AddDays(-1):yyyy-MM-dd}", false);
        await FindsAsync("paused=true", false);

        // Atanınca "atanmamış" listesinden çıkar, operatörün adıyla bulunur.
        var lead = (await Lead.GetFromJsonAsync<MeResponse>("/api/auth/me", ApiFixture.Json))!;
        await Lead.PutAsJsonAsync($"/api/work-orders/{order.Id}/assignment", new { userId = lead.Id });
        await FindsAsync("unassigned=true", false);
        await FindsAsync($"operator={lead.UserName.ToUpperInvariant()}&machine={key}");
        await FindsAsync($"operator=yok-boyle&machine={key}", false);

        await PostAsync(Operator, order.Id, "start");
        await PostAsync(Operator, order.Id, "pause");
        await FindsAsync("paused=true");
    }

    [Fact]
    public async Task Operators_AreSearchedAndFilteredOnServer()
    {
        var name = $"i{Guid.NewGuid():N}"[..12];
        await api.CreateUserAsync($"{name}-a", Role.Operator);
        await api.CreateUserAsync($"{name}-b", Role.ShiftLead);
        await api.CreateUserAsync($"{name}-c", Role.Planner);

        async Task<PagedResult<OperatorResponse>> FindAsync(string filter = "") =>
            (await Lead.GetFromJsonAsync<PagedResult<OperatorResponse>>($"/api/users/operators?search={name.ToUpperInvariant()}{filter}", ApiFixture.Json))!;

        // Planlamacı üretim giremez, listede yoktur.
        var all = await FindAsync();
        Assert.Equal([$"{name}-a", $"{name}-b"], all.Items.Select(o => o.FullName));
        Assert.All(all.Items, o => Assert.Equal(0, o.OpenOrders));
        Assert.Equal($"{name}-b", Assert.Single((await FindAsync("&role=ShiftLead")).Items).FullName);
        Assert.Empty((await FindAsync("&role=Planner")).Items);
        Assert.Equal($"{name}-b", Assert.Single((await FindAsync("&page=2&pageSize=1")).Items).FullName);

        var order = await CreateOrderAsync(start: false);
        await Lead.PutAsJsonAsync($"/api/work-orders/{order.Id}/assignment", new { userId = all.Items[0].Id });
        Assert.Equal([1, 0], (await FindAsync()).Items.Select(o => o.OpenOrders));
        Assert.Equal($"{name}-b", Assert.Single((await FindAsync("&idle=true")).Items).FullName);

        // Kapanan iş sayılmaz.
        await PostAsync(api.As(Role.Planner), order.Id, "cancel");
        Assert.Equal(2, (await FindAsync("&idle=true")).TotalCount);
    }

    [Fact]
    public async Task Assignment_GuidesButDoesNotBlock()
    {
        var order = await CreateOrderAsync(start: false);
        var lead = await Lead.GetFromJsonAsync<MeResponse>("/api/auth/me", ApiFixture.Json);
        var planner = await api.As(Role.Planner).GetFromJsonAsync<MeResponse>("/api/auth/me", ApiFixture.Json);
        Task<HttpResponseMessage> AssignAsync(int? userId) =>
            api.As(Role.Planner).PutAsJsonAsync($"/api/work-orders/{order.Id}/assignment", new { userId });

        // Yalnızca üretim yapabilen kişilere atanır.
        Assert.Equal(HttpStatusCode.BadRequest, (await AssignAsync(planner!.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AssignAsync(999999)).StatusCode);
        var assigned = await (await AssignAsync(lead!.Id)).ReadAsync<WorkOrderResponse>();
        Assert.Equal((lead.Id, lead.FullName, planner.FullName), (assigned.AssignedToId!.Value, assigned.AssignedToName, assigned.CreatedByName));

        async Task<bool> ListsAsync(HttpClient client, string filter) =>
            (await client.GetFromJsonAsync<PagedResult<WorkOrderResponse>>($"/api/work-orders?{filter}=true&pageSize=100", ApiFixture.Json))!
                .Items.Any(o => o.Id == order.Id);
        Assert.True(await ListsAsync(Lead, "assignedToMe"));
        Assert.False(await ListsAsync(Operator, "assignedToMe"));
        Assert.True(await ListsAsync(api.As(Role.Planner), "createdByMe"));
        Assert.False(await ListsAsync(Lead, "createdByMe"));

        await PostAsync(Operator, order.Id, "start");
        Assert.Null((await (await AssignAsync(null)).ReadAsync<WorkOrderResponse>()).AssignedToId);
        await PostAsync(api.As(Role.Planner), order.Id, "cancel");
        Assert.Equal(HttpStatusCode.Conflict, (await AssignAsync(lead.Id)).StatusCode);
        Assert.Equal(RunEndReason.Cancelled, Assert.Single(await RunsAsync(order.Id)).EndReason);
    }
}
