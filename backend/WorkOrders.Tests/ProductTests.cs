using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

[Collection("api")]
public class ProductTests(ApiFixture api)
{
    private readonly HttpClient _client = api.Admin;

    private async Task<ProductResponse> CreateAsync(string? stockCode = null)
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new { stockCode = stockCode ?? ApiFixture.NewCode(), name = "Vida", unitProductionSeconds = 2.5 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<ProductResponse>();
    }

    [Fact]
    public async Task CreateThenUpdate_PersistsChanges()
    {
        var product = await CreateAsync();
        var response = await _client.PutAsJsonAsync($"/api/products/{product.Id}",
            new { stockCode = product.StockCode, name = "Somun", unitProductionSeconds = 12.75 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}", ApiFixture.Json);
        Assert.Equal((product.StockCode, "Somun", 12.75m), (fetched!.StockCode, fetched.Name, fetched.UnitProductionSeconds));
    }

    // Oluşturulan ürün: "Vida", 2,5 saniye.
    [Theory]
    [InlineData("name=VİDA", true)]
    [InlineData("name=somun", false)]
    [InlineData("stockCode=yok-boyle", false)]
    [InlineData("secondsFrom=2.5&secondsTo=2.5", true)]
    [InlineData("secondsFrom=2.51", false)]
    [InlineData("secondsTo=2.49", false)]
    [InlineData("createdFrom=2020-01-01", true)]
    [InlineData("createdTo=2020-01-01", false)]
    public async Task List_FiltersByColumn(string filter, bool found)
    {
        var product = await CreateAsync();
        var page = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>($"/api/products?search={product.StockCode}&{filter}", ApiFixture.Json);
        Assert.Equal(found ? 1 : 0, page!.TotalCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(1.234)]
    [InlineData(100000000.0)]
    public async Task Create_InvalidDuration_Returns400(double? seconds)
    {
        var response = await _client.PostAsJsonAsync("/api/products",
            new { stockCode = ApiFixture.NewCode(), name = "Vida", unitProductionSeconds = seconds });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("UnitProductionSeconds", (await response.ReadAsync<ValidationProblemDetails>()).Errors.Keys);
    }

    [Fact]
    public async Task DuplicateStockCode_Returns409OnCreateAndUpdate()
    {
        var first = await CreateAsync();
        var second = await CreateAsync();
        var body = new { stockCode = first.StockCode.ToLowerInvariant(), name = "Vida", unitProductionSeconds = 1 };

        var create = await _client.PostAsJsonAsync("/api/products", body);
        var update = await _client.PutAsJsonAsync($"/api/products/{second.Id}", body);

        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        Assert.Equal("Bu stok kodu zaten kullanılıyor.", (await update.ReadAsync<ProblemDetails>()).Detail);
    }

    [Fact]
    public async Task List_SearchesByStockCode()
    {
        var product = await CreateAsync();
        var page = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?search={product.StockCode}", ApiFixture.Json);
        Assert.Equal(product.Id, Assert.Single(page!.Items).Id);
    }

    [Fact]
    public async Task UnknownProduct_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/products/999999")).StatusCode);
        var response = await _client.PutAsJsonAsync("/api/products/999999",
            new { stockCode = "X", name = "X", unitProductionSeconds = 1 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_SortsByUnitDuration()
    {
        var prefix = ApiFixture.NewCode("D");
        foreach (var seconds in new[] { 10, 9, 100 })
            await _client.PostAsJsonAsync("/api/products",
                new { stockCode = $"{prefix}-{seconds}", name = "Vida", unitProductionSeconds = seconds });

        var page = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?search={prefix}&sort=unitProductionSeconds&desc=true", ApiFixture.Json);
        Assert.Equal([100m, 10m, 9m], page!.Items.Select(p => p.UnitProductionSeconds));
    }

    [Fact]
    public async Task Details_FilterByCategoryAndActivity()
    {
        var category = await (await _client.PostAsJsonAsync("/api/product-categories", new { name = ApiFixture.NewCode("K") })).ReadAsync<DefinitionResponse>();
        foreach (var isActive in new[] { true, false })
            await _client.PostAsJsonAsync("/api/products", new
            {
                stockCode = ApiFixture.NewCode(), name = "Vida", unitProductionSeconds = 1, categoryId = category.Id, unit = "Box", description = "Paslanmaz", isActive
            });

        var active = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?categoryId={category.Id}&isActive=true", ApiFixture.Json);
        var product = Assert.Single(active!.Items);
        Assert.Equal((category.Name, ProductUnit.Box, "Paslanmaz", true), (product.Category, product.Unit, product.Description, product.IsActive));
    }
}
