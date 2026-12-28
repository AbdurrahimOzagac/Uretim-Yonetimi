using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

[Collection("api")]
public class MachineTests(ApiFixture api)
{
    private readonly HttpClient _client = api.Admin;

    private async Task<MachineResponse> CreateAsync(string? code = null, string name = "Pres", string status = "Active")
    {
        var response = await _client.PostAsJsonAsync("/api/machines", new { code = code ?? ApiFixture.NewCode(), name, status });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<MachineResponse>();
    }

    [Fact]
    public async Task Create_NormalizesAndReturnsMachine()
    {
        var code = ApiFixture.NewCode();
        var response = await _client.PostAsJsonAsync("/api/machines", new { code = $" {code.ToLowerInvariant()} ", name = " Işık Pres " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<MachineResponse>();
        Assert.Equal((code, "Işık Pres", MachineStatus.Active), (created.Code, created.Name, created.Status));

        var fetched = await (await _client.GetAsync(response.Headers.Location)).ReadAsync<MachineResponse>();
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(created.CreatedAt, fetched.CreatedAt);
        Assert.NotEqual(default, created.CreatedAt);
    }

    [Theory]
    [InlineData("""{"code":"","name":"Pres"}""")]
    [InlineData("""{"code":"A1"}""")]
    [InlineData("""{"code":"A1","name":"   "}""")]
    [InlineData("""{"code":"ışık","name":"Pres"}""")]
    [InlineData("""{"code":"A1","name":"Pres","status":"Broken"}""")]
    [InlineData("""{"code":"A1","name":"Pres","status":1}""")]
    [InlineData("""{"code":""")]
    public async Task Create_InvalidRequest_Returns400(string json)
    {
        var response = await _client.PostAsync("/api/machines", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotEmpty((await response.ReadAsync<ValidationProblemDetails>()).Errors);
    }

    [Fact]
    public async Task Create_SameCodeConcurrently_OnlyOneSucceeds()
    {
        var code = ApiFixture.NewCode();
        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => _client.PostAsJsonAsync("/api/machines", new { code, name = "Pres" })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var rejected = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
        Assert.Equal(9, rejected.Count);
        Assert.Equal("Bu makine kodu zaten kullanılıyor.", (await rejected[0].ReadAsync<ProblemDetails>()).Detail);
    }

    [Fact]
    public async Task List_FiltersSearchesAndPages()
    {
        var prefix = ApiFixture.NewCode("L");
        for (var i = 1; i <= 5; i++)
            await CreateAsync($"{prefix}-{i}", status: i <= 3 ? "Active" : "Maintenance");

        var page = await _client.GetFromJsonAsync<PagedResult<MachineResponse>>(
            $"/api/machines?search={prefix.ToLowerInvariant()}&status=Active&page=2&pageSize=2", ApiFixture.Json);

        Assert.Equal(3, page!.TotalCount);
        Assert.Equal($"{prefix}-3", Assert.Single(page.Items).Code);
    }

    // İki makine: "…-1 / Çınar Pres / Hat 1 / 10 Ocak" ve "…-2 / KIZAK 50% / konumsuz / bakım tarihi yok".
    [Theory]
    [InlineData("code=-1", "1")]
    [InlineData("name=çinar", "1")]
    [InlineData("name=ÇINAR", "1")]
    [InlineData("name=kızak", "2")]
    [InlineData("name=50%25", "2")]
    [InlineData("name=5_%25", "")]
    [InlineData("name=%20%20", "12")]
    [InlineData("location=Hat 1", "1")]
    [InlineData("location=Hat", "")]
    [InlineData("name=pres&location=hat 2", "")]
    [InlineData("maintenanceFrom=2030-01-10&maintenanceTo=2030-01-10", "1")]
    [InlineData("maintenanceFrom=2030-01-11", "")]
    [InlineData("maintenanceTo=2030-01-09", "")]
    [InlineData("createdFrom=2020-01-01&createdTo=2100-12-31", "12")]
    [InlineData("createdTo=2020-01-01", "")]
    public async Task List_FiltersByColumn(string filter, string expected)
    {
        var prefix = ApiFixture.NewCode("S");
        foreach (var body in new object[]
                 {
                     new { code = $"{prefix}-1", name = "Çınar Pres", location = "Hat 1", nextMaintenanceDate = "2030-01-10" },
                     new { code = $"{prefix}-2", name = "KIZAK 50%" }
                 })
            Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/machines", body)).StatusCode);

        var page = await _client.GetFromJsonAsync<PagedResult<MachineResponse>>($"/api/machines?search={prefix}&{filter}", ApiFixture.Json);
        Assert.Equal(expected, string.Concat(page!.Items.Select(m => m.Code[^1])));
    }

    [Fact]
    public async Task List_TreatsWildcardsAsPlainText()
    {
        var prefix = ApiFixture.NewCode("W");
        await CreateAsync($"{prefix}-1", name: $"{prefix} %50");
        await CreateAsync($"{prefix}-2", name: $"{prefix} 150");

        var page = await _client.GetFromJsonAsync<PagedResult<MachineResponse>>(
            $"/api/machines?search={Uri.EscapeDataString(prefix + " %50")}", ApiFixture.Json);

        Assert.Equal($"{prefix}-1", Assert.Single(page!.Items).Code);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=abc")]
    [InlineData("status=Broken")]
    [InlineData("status=99")]
    public async Task List_InvalidQuery_Returns400(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/machines?{query}")).StatusCode);

    [Fact]
    public async Task UpdateStatus_ChangesStatus()
    {
        var machine = await CreateAsync();
        var response = await _client.PutAsJsonAsync($"/api/machines/{machine.Id}/status", new { status = "Maintenance", category = "Breakdown", reason = "Periyodik bakım" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<MachineResponse>($"/api/machines/{machine.Id}", ApiFixture.Json);
        Assert.Equal(MachineStatus.Maintenance, fetched!.Status);
    }

    [Fact]
    public async Task UpdateStatus_MissingStatus_Returns400()
    {
        var machine = await CreateAsync();
        var response = await _client.PutAsJsonAsync($"/api/machines/{machine.Id}/status", new { });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownMachine_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/machines/999999")).StatusCode);
        var response = await _client.PutAsJsonAsync("/api/machines/999999/status", new { status = "Active" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Name", false, "Cam,Çark,Dişli,Işık,İğne")]
    [InlineData("Name", true, "İğne,Işık,Dişli,Çark,Cam")]
    [InlineData("Code", true, "Çark,İğne,Cam,Işık,Dişli")]
    [InlineData("CreatedAt", false, "Dişli,Işık,Cam,İğne,Çark")]
    public async Task List_SortsWholeListAcrossPages(string sort, bool desc, string expected)
    {
        var prefix = ApiFixture.NewCode("S");
        var names = new[] { "Dişli", "Işık", "Cam", "İğne", "Çark" };
        for (var i = 0; i < names.Length; i++) await CreateAsync($"{prefix}-{i}", names[i]);

        var actual = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await _client.GetFromJsonAsync<PagedResult<MachineResponse>>(
                $"/api/machines?search={prefix}&sort={sort}&desc={desc}&page={page}&pageSize=2", ApiFixture.Json);
            actual.AddRange(result!.Items.Select(m => m.Name));
        }
        Assert.Equal(expected.Split(','), actual);
    }

    [Theory]
    [InlineData("machines")]
    [InlineData("products")]
    [InlineData("work-orders")]
    public async Task List_UnknownSort_Returns400(string path) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/{path}?sort=bilinmeyen")).StatusCode);

    [Fact]
    public async Task Details_AreSavedUpdatedAndCleaned()
    {
        var types = await _client.GetFromJsonAsync<List<DefinitionResponse>>("/api/machine-types");
        var (press, cnc) = (types!.Single(t => t.Name == "Pres").Id, types!.Single(t => t.Name == "CNC").Id);
        var code = ApiFixture.NewCode();
        var response = await _client.PostAsJsonAsync("/api/machines", new
        {
            code, name = "Pres", typeId = press, location = " Hat 1 ", model = "", serialNumber = "SN-1", nextMaintenanceDate = "2030-05-01"
        });
        var created = await response.ReadAsync<MachineResponse>();
        Assert.Equal(("Pres", "Hat 1", null, "SN-1"), (created.Type, created.Location, created.Model, created.SerialNumber));
        Assert.Equal(new DateOnly(2030, 5, 1), created.NextMaintenanceDate);

        var updated = await (await _client.PutAsJsonAsync($"/api/machines/{created.Id}",
            new { code, name = "Büyük Pres", typeId = cnc })).ReadAsync<MachineResponse>();
        Assert.Equal(("Büyük Pres", "CNC", null), (updated.Name, updated.Type, updated.Location));
        Assert.Null(updated.NextMaintenanceDate);
        Assert.Equal(MachineStatus.Active, updated.Status);

        var other = await CreateAsync();
        var duplicate = await _client.PutAsJsonAsync($"/api/machines/{other.Id}", new { code, name = "Pres" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/machines",
            new { code = ApiFixture.NewCode(), name = "Pres", nextMaintenanceDate = "0026-05-01" })).StatusCode);
    }

    [Fact]
    public async Task StatusHistory_RecordsReasonsAndClosesPreviousPeriod()
    {
        var machine = await CreateAsync();
        var url = $"/api/machines/{machine.Id}";

        // Durdururken neden zorunlu; aynı duruma geçmek geçmişe satır eklemez.
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance", category = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(url + "/status", new { status = "Active" })).StatusCode);
        await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance", category = "Breakdown", reason = "Yağ kaçağı" });
        await _client.PutAsJsonAsync(url + "/status", new { status = "Active" });

        var history = (await _client.GetFromJsonAsync<PagedResult<MachineStatusChangeResponse>>(url + "/status-changes", ApiFixture.Json))!.Items;
        Assert.Equal([MachineStatus.Active, MachineStatus.Maintenance, MachineStatus.Active], history.Select(h => h.Status));
        Assert.Equal((StopCategory.Breakdown, "Yağ kaçağı"), (history[1].Category!.Value, history[1].Reason));
        Assert.Null(history[0].EndedAt);
        Assert.Equal(history[0].StartedAt, history[1].EndedAt);
        Assert.Equal(history[1].StartedAt, history[2].EndedAt);
    }

    [Fact]
    public async Task StoppedMachine_ReasonCanBeCorrected()
    {
        var url = $"/api/machines/{(await CreateAsync()).Id}";
        await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance", category = "Breakdown", reason = "Çalışmıyor" });
        await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance", category = "Breakdown" }); // değişiklik yok
        await _client.PutAsJsonAsync(url + "/status", new { status = "Maintenance", category = "Material", reason = "Sac bekliyor" });

        var history = (await _client.GetFromJsonAsync<PagedResult<MachineStatusChangeResponse>>(url + "/status-changes", ApiFixture.Json))!.Items;
        Assert.Equal([StopCategory.Material, StopCategory.Breakdown, null], history.Select(h => h.Category));
        Assert.Equal(history[0].StartedAt, history[1].EndedAt);
    }

    [Theory]
    [InlineData("", "cba")]
    [InlineData("desc=false", "abc")]
    [InlineData("sort=Duration", "abc")]
    [InlineData("sort=Duration&desc=false", "cba")]
    [InlineData("status=Maintenance", "ca")]
    [InlineData("category=Material", "c")]
    [InlineData("from=2024-01-02&to=2024-01-02", "b")]
    [InlineData("from=2024-01-03", "c")]
    [InlineData("to=2023-12-31", "")]
    public async Task StatusHistory_IsFilteredAndSorted(string query, string expected)
    {
        var machine = await CreateAsync();
        // İstanbul saatiyle gün başları: a 1 Ocak'ta (24 sa), b 2 Ocak'ta (12 sa), c 3 Ocak'ta (1 sa) başlar.
        static DateTimeOffset At(string local) => DateTimeOffset.Parse(local + "+03:00").ToUniversalTime();
        await api.WithDbAsync(async db =>
        {
            await db.MachineStatusChanges.Where(c => c.MachineId == machine.Id).ExecuteDeleteAsync();
            db.MachineStatusChanges.AddRange(
                new MachineStatusChange { MachineId = machine.Id, Status = MachineStatus.Maintenance, Category = StopCategory.Breakdown, Reason = "a", StartedAt = At("2024-01-01 00:00"), EndedAt = At("2024-01-02 00:00") },
                new MachineStatusChange { MachineId = machine.Id, Status = MachineStatus.Active, Reason = "b", StartedAt = At("2024-01-02 00:00"), EndedAt = At("2024-01-02 12:00") },
                new MachineStatusChange { MachineId = machine.Id, Status = MachineStatus.Maintenance, Category = StopCategory.Material, Reason = "c", StartedAt = At("2024-01-03 00:00"), EndedAt = At("2024-01-03 01:00") });
            return await db.SaveChangesAsync();
        });
        var page = await _client.GetFromJsonAsync<PagedResult<MachineStatusChangeResponse>>($"/api/machines/{machine.Id}/status-changes?{query}", ApiFixture.Json);
        Assert.Equal(expected, string.Concat(page!.Items.Select(c => c.Reason)));
    }

    [Fact]
    public async Task Locations_AreListedOnce()
    {
        var location = ApiFixture.NewCode("Hat");
        for (var i = 0; i < 2; i++)
            await _client.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode(), name = "Pres", location });
        Assert.Single((await _client.GetFromJsonAsync<List<string>>("/api/machines/locations"))!, l => l == location);
    }

    [Fact]
    public async Task StatusSummary_CountsOnlyLast30Days()
    {
        var machine = await CreateAsync();
        var now = DateTimeOffset.UtcNow;
        await api.WithDbAsync(async db =>
        {
            await db.MachineStatusChanges.Where(c => c.MachineId == machine.Id).ExecuteDeleteAsync();
            db.MachineStatusChanges.AddRange(
                new MachineStatusChange { MachineId = machine.Id, Status = MachineStatus.Maintenance, Category = StopCategory.Breakdown, StartedAt = now.AddDays(-40), EndedAt = now.AddDays(-28) },
                new MachineStatusChange { MachineId = machine.Id, Status = MachineStatus.Active, StartedAt = now.AddDays(-28) });
            return await db.SaveChangesAsync();
        });

        var summary = await _client.GetFromJsonAsync<MachineStatusSummaryResponse>($"/api/machines/{machine.Id}/status-summary", ApiFixture.Json);
        Assert.Equal(2, summary!.MaintenanceSeconds / 86400, 0.01);
        Assert.Equal(28, summary.ActiveSeconds / 86400, 0.01);
        Assert.Equal(0, summary.PassiveSeconds);
    }

    [Fact]
    public async Task MaintenanceDue_ListsNearAndPastDatesOnly()
    {
        var prefix = ApiFixture.NewCode("B");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var (suffix, days, status) in new[] { ("GECMIS", -3, "Active"), ("YAKIN", 5, "Active"), ("UZAK", 20, "Active"), ("PASIF", 1, "Passive") })
            await _client.PostAsJsonAsync("/api/machines",
                new { code = $"{prefix}-{suffix}", name = "Pres", status, nextMaintenanceDate = today.AddDays(days) });

        var page = await _client.GetFromJsonAsync<PagedResult<MachineResponse>>(
            $"/api/machines?search={prefix}&maintenanceDue=true&sort=nextMaintenanceDate", ApiFixture.Json);
        Assert.Equal([$"{prefix}-GECMIS", $"{prefix}-YAKIN"], page!.Items.Select(m => m.Code));
        Assert.All(page.Items, m => Assert.True(m.MaintenanceDue));
    }
}
