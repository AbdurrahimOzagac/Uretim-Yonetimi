using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

[Collection("api")]
public class MachineTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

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
        var response = await _client.PutAsJsonAsync($"/api/machines/{machine.Id}/status", new { status = "Maintenance" });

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
    [InlineData(WorkOrderStatus.InProgress, HttpStatusCode.Conflict)]
    [InlineData(WorkOrderStatus.Pending, HttpStatusCode.OK)]
    public async Task UpdateStatus_IsBlockedOnlyByRunningWorkOrder(WorkOrderStatus orderStatus, HttpStatusCode expected)
    {
        var machine = await CreateAsync();
        await api.WithDbAsync(db =>
        {
            db.WorkOrders.Add(new WorkOrder
            {
                MachineId = machine.Id,
                Product = new Product { StockCode = ApiFixture.NewCode(), Name = "Vida", UnitProductionSeconds = 1 },
                TargetQuantity = 10,
                Status = orderStatus,
                StartedAt = orderStatus == WorkOrderStatus.InProgress ? DateTimeOffset.UtcNow : null
            });
            return db.SaveChangesAsync();
        });

        var response = await _client.PutAsJsonAsync($"/api/machines/{machine.Id}/status", new { status = "Passive" });

        Assert.Equal(expected, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<MachineResponse>($"/api/machines/{machine.Id}", ApiFixture.Json);
        Assert.Equal(expected == HttpStatusCode.OK ? MachineStatus.Passive : MachineStatus.Active, fetched!.Status);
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
}
