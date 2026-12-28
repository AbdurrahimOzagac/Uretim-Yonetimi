using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

/// <summary>Makine tipleri ve ürün kategorileri aynı kurallara uyar; her test ikisi için de çalışır.</summary>
[Collection("api")]
public class DefinitionTests(ApiFixture api)
{
    private const string Types = "/api/machine-types";
    private const string Categories = "/api/product-categories";
    private readonly HttpClient _client = api.Admin;

    private async Task<DefinitionResponse> CreateAsync(string path, string? name = null)
    {
        var response = await _client.PostAsJsonAsync(path, new { name = name ?? ApiFixture.NewCode("Ad") });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<DefinitionResponse>();
    }

    private Task<HttpResponseMessage> SaveUserOfAsync(string path, int? id, string? code = null) => path == Types
        ? _client.PostAsJsonAsync("/api/machines", new { code = code ?? ApiFixture.NewCode(), name = "Makine", typeId = id })
        : _client.PostAsJsonAsync("/api/products", new { stockCode = code ?? ApiFixture.NewCode(), name = "Ürün", unitProductionSeconds = 1, categoryId = id });

    private async Task<DefinitionResponse?> FindAsync(string path, int id) =>
        (await _client.GetFromJsonAsync<List<DefinitionResponse>>(path))!.SingleOrDefault(d => d.Id == id);

    [Fact]
    public async Task DefaultMachineTypes_ExistAndAreListedAlphabetically()
    {
        var names = (await _client.GetFromJsonAsync<List<DefinitionResponse>>(Types))!.Select(t => t.Name).ToList();
        string[] defaults = ["CNC", "Diğer", "Freze", "Kaynak", "Montaj", "Pres", "Torna"];
        Assert.Equal(defaults, names.Where(defaults.Contains));
    }

    [Theory]
    [InlineData(Types)]
    [InlineData(Categories)]
    public async Task Name_IsTrimmedRequiredAndUniqueIgnoringCase(string path)
    {
        var code = ApiFixture.NewCode("I");
        var created = await CreateAsync(path, $"  Işık {code} ");
        Assert.Equal(($"Işık {code}", 0), (created.Name, created.UsageCount));

        var duplicate = await _client.PostAsJsonAsync(path, new { name = $"IŞIK {code}".ToLowerInvariant() });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("zaten var", (await duplicate.ReadAsync<ProblemDetails>()).Detail);

        var other = await CreateAsync(path);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PutAsJsonAsync($"{path}/{other.Id}", new { name = created.Name })).StatusCode);
        // Kendi adının yalnızca harf büyüklüğünü değiştirmek serbesttir.
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"{path}/{created.Id}", new { name = $"IŞIK {code}" })).StatusCode);

        foreach (var name in new[] { null, "", "   ", new string('x', 101) })
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(path, new { name })).StatusCode);
    }

    [Theory]
    [InlineData(Types)]
    [InlineData(Categories)]
    public async Task Rename_IsVisibleOnRecordsAndInAudit(string path)
    {
        var definition = await CreateAsync(path);
        var code = ApiFixture.NewCode();
        (await SaveUserOfAsync(path, definition.Id, code)).EnsureSuccessStatusCode();

        var name = ApiFixture.NewCode("Yeni");
        var renamed = await (await _client.PutAsJsonAsync($"{path}/{definition.Id}", new { name })).ReadAsync<DefinitionResponse>();
        Assert.Equal((name, 1), (renamed.Name, renamed.UsageCount));

        var shown = path == Types
            ? (await _client.GetFromJsonAsync<PagedResult<MachineResponse>>($"/api/machines?typeId={definition.Id}&sort=type", ApiFixture.Json))!.Items.Select(m => (m.Code, m.Type))
            : (await _client.GetFromJsonAsync<PagedResult<ProductResponse>>($"/api/products?categoryId={definition.Id}&sort=category", ApiFixture.Json))!.Items.Select(p => (p.StockCode, p.Category));
        Assert.Equal((code, name), Assert.Single(shown));

        var subject = path == Types ? AuditSubject.MachineType : AuditSubject.ProductCategory;
        var entry = await api.WithDbAsync(db => db.AuditEntries.Where(a => a.Subject == subject && a.SubjectId == definition.Id).OrderBy(a => a.Id).LastAsync());
        Assert.Equal((AuditAction.Updated, name), (entry.Action, entry.SubjectLabel));
        Assert.Contains(definition.Name, entry.Changes);
    }

    [Theory]
    [InlineData(Types)]
    [InlineData(Categories)]
    public async Task Delete_OnlyWhenUnused(string path)
    {
        var unused = await CreateAsync(path);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{path}/{unused.Id}")).StatusCode);
        Assert.Null(await FindAsync(path, unused.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{path}/{unused.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"{path}/{unused.Id}", new { name = "X" })).StatusCode);

        var used = await CreateAsync(path);
        (await SaveUserOfAsync(path, used.Id)).EnsureSuccessStatusCode();
        var response = await _client.DeleteAsync($"{path}/{used.Id}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("silinemez: 1 ", (await response.ReadAsync<ProblemDetails>()).Detail);
        Assert.Equal(1, (await FindAsync(path, used.Id))!.UsageCount);
    }

    [Theory]
    [InlineData(Types, "TypeId")]
    [InlineData(Categories, "CategoryId")]
    public async Task Record_CanBeWithoutDefinitionButNotWithUnknownOne(string path, string field)
    {
        Assert.Equal(HttpStatusCode.Created, (await SaveUserOfAsync(path, null)).StatusCode);
        var response = await SaveUserOfAsync(path, 999_999);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(field, (await response.ReadAsync<ValidationProblemDetails>()).Errors.Keys);
    }

    [Theory]
    [InlineData(Types)]
    [InlineData(Categories)]
    public async Task DeleteWhileBeingUsed_NeverLeavesBrokenRecord(string path)
    {
        for (var i = 0; i < 10; i++)
        {
            var definition = await CreateAsync(path);
            var save = SaveUserOfAsync(path, definition.Id);
            var delete = _client.DeleteAsync($"{path}/{definition.Id}");
            var (saved, deleted) = ((await save).StatusCode, (await delete).StatusCode);

            // Ya kayıt eklenir ve silme reddedilir ya da silinir ve kayıt eklenmez; ikisi birden olmaz.
            Assert.True(saved == HttpStatusCode.Created != (deleted == HttpStatusCode.NoContent), $"{saved} / {deleted}");
            Assert.True(saved is HttpStatusCode.Created or HttpStatusCode.Conflict or HttpStatusCode.BadRequest, $"{saved}");
            Assert.True(deleted is HttpStatusCode.NoContent or HttpStatusCode.Conflict, $"{deleted}");
        }
    }

    [Fact]
    public async Task ClearingDefinition_IsSaved()
    {
        var type = await CreateAsync(Types);
        var machine = await (await SaveUserOfAsync(Types, type.Id)).ReadAsync<MachineResponse>();
        Assert.Equal((type.Id, type.Name), (machine.TypeId, machine.Type));
        var cleared = await (await _client.PutAsJsonAsync($"/api/machines/{machine.Id}", new { code = machine.Code, name = machine.Name }))
            .ReadAsync<MachineResponse>();
        Assert.Equal((null, null), (cleared.TypeId, cleared.Type));
    }
}
