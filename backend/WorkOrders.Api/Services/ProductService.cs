using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class ProductService(AppDbContext db)
{
    private static readonly Expression<Func<Product, ProductResponse>> ToResponse =
        p => new ProductResponse(p.Id, p.StockCode, p.Name, p.UnitProductionSeconds, p.CreatedAt);

    private static readonly Func<Product, ProductResponse> Map = ToResponse.Compile();

    public Task<PagedResult<ProductResponse>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            products = products.Where(p => EF.Functions.ILike(p.StockCode, pattern, SearchPattern.Escape) || EF.Functions.ILike(p.Name, pattern, SearchPattern.Escape));
        }

        return products.OrderBy(p => p.StockCode).Select(ToResponse).ToPagedResultAsync(query, ct);
    }

    public async Task<ProductResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == id).Select(ToResponse).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<ProductResponse> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        var product = new Product
        {
            StockCode = CodeFormat.Normalize(request.StockCode!),
            Name = request.Name!.Trim(),
            UnitProductionSeconds = request.UnitProductionSeconds!.Value
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return Map(product);
    }

    public async Task<ProductResponse> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();

        product.StockCode = CodeFormat.Normalize(request.StockCode!);
        product.Name = request.Name!.Trim();
        product.UnitProductionSeconds = request.UnitProductionSeconds!.Value;
        await db.SaveChangesAsync(ct);
        return Map(product);
    }

    private static NotFoundException NotFound() => new("Ürün bulunamadı.");
}
