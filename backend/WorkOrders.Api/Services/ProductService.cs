using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class ProductService(AppDbContext db, FactoryClock clock, AuditLog audit)
{
    private static readonly Expression<Func<Product, ProductResponse>> ToResponse = p => new ProductResponse(
        p.Id, p.StockCode, p.Name, p.CategoryId, p.Category!.Name, p.Unit, p.Description, p.UnitProductionSeconds, p.IsActive, p.CreatedAt);

    public Task<PagedResult<ProductResponse>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking();

        if (query.IsActive is { } isActive) products = products.Where(p => p.IsActive == isActive);
        if (query.CategoryId is { } categoryId) products = products.Where(p => p.CategoryId == categoryId);
        products = products.WhereContains(p => p.StockCode, query.StockCode).WhereContains(p => p.Name, query.Name);
        if (query.SecondsFrom is { } secondsFrom) products = products.Where(p => p.UnitProductionSeconds >= secondsFrom);
        if (query.SecondsTo is { } secondsTo) products = products.Where(p => p.UnitProductionSeconds <= secondsTo);
        if (query.CreatedFrom is { } createdFrom)
        {
            var start = clock.StartOf(createdFrom);
            products = products.Where(p => p.CreatedAt >= start);
        }
        if (query.CreatedTo is { } createdTo)
        {
            var end = clock.StartOf(createdTo.AddDays(1));
            products = products.Where(p => p.CreatedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            products = products.Where(p => EF.Functions.Like(p.SearchText, pattern, SearchText.Escape));
        }

        var sorted = query.Sort switch
        {
            ProductSort.Name => products.SortBy(p => EF.Functions.Collate(p.Name, Sorting.TurkishCollation), query.Desc),
            ProductSort.Category => products.OrderBy(p => p.CategoryId == null)
                .ThenSortBy(p => EF.Functions.Collate(p.Category!.Name, Sorting.TurkishCollation), query.Desc),
            ProductSort.UnitProductionSeconds => products.SortBy(p => p.UnitProductionSeconds, query.Desc),
            ProductSort.CreatedAt => products.SortBy(p => p.CreatedAt, query.Desc),
            _ => products.SortBy(p => p.StockCode, query.Desc)
        };
        return sorted.ThenSortBy(p => p.Id, query.Desc).ToPagedResultAsync(query, ToResponse, ct);
    }

    public async Task<ProductResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == id).Select(ToResponse).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<ProductResponse> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        var product = new Product { StockCode = "", Name = "" };
        await ApplyAsync(product, request, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        audit.Add(AuditAction.Created, AuditSubject.Product, product.Id, product.StockCode, ("name", null, product.Name));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(product.Id, ct);
    }

    public async Task<ProductResponse> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.Include(p => p.Category).SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();
        var before = Details(product);
        await ApplyAsync(product, request, ct);
        audit.Add(AuditAction.Updated, AuditSubject.Product, product.Id, product.StockCode,
            before.Zip(Details(product), (old, now) => (old.Name, old.Value, now.Value)).ToArray());
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private static (string Name, object? Value)[] Details(Product p) =>
    [
        ("stockCode", p.StockCode), ("name", p.Name), ("category", p.Category?.Name), ("unit", p.Unit),
        ("description", p.Description), ("unitProductionSeconds", p.UnitProductionSeconds), ("isActive", p.IsActive)
    ];

    private async Task ApplyAsync(Product product, SaveProductRequest request, CancellationToken ct)
    {
        product.StockCode = CodeFormat.Normalize(request.StockCode!);
        product.Name = request.Name!.Trim();
        product.Category = request.CategoryId is not { } categoryId ? null
            : await db.ProductCategories.SingleOrDefaultAsync(c => c.Id == categoryId, ct)
              ?? throw new InvalidFieldException(nameof(request.CategoryId), "Seçilen kategori bulunamadı.");
        product.Unit = request.Unit;
        product.Description = OptionalText.Clean(request.Description);
        product.UnitProductionSeconds = request.UnitProductionSeconds!.Value;
        product.IsActive = request.IsActive;
    }

    private static NotFoundException NotFound() => new("Ürün bulunamadı.");
}
