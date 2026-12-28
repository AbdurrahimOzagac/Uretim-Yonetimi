using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class ProductService(AppDbContext db)
{
    private static readonly Expression<Func<Product, ProductResponse>> ToResponse = p => new ProductResponse(
        p.Id, p.StockCode, p.Name, p.Category, p.Unit, p.Description, p.UnitProductionSeconds, p.IsActive, p.CreatedAt);

    public Task<PagedResult<ProductResponse>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking();

        if (query.IsActive is { } isActive) products = products.Where(p => p.IsActive == isActive);
        if (OptionalText.Clean(query.Category) is { } category) products = products.Where(p => p.Category == category);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            products = products.Where(p => EF.Functions.Like(p.SearchText, pattern, SearchText.Escape));
        }

        var sorted = query.Sort switch
        {
            ProductSort.Name => products.SortBy(p => EF.Functions.Collate(p.Name, Sorting.TurkishCollation), query.Desc),
            ProductSort.Category => products.OrderBy(p => p.Category == null)
                .ThenSortBy(p => EF.Functions.Collate(p.Category!, Sorting.TurkishCollation), query.Desc),
            ProductSort.UnitProductionSeconds => products.SortBy(p => p.UnitProductionSeconds, query.Desc),
            ProductSort.CreatedAt => products.SortBy(p => p.CreatedAt, query.Desc),
            _ => products.SortBy(p => p.StockCode, query.Desc)
        };
        return sorted.ThenSortBy(p => p.Id, query.Desc).ToPagedResultAsync(query, ToResponse, ct);
    }

    /// <summary>Kullanılmış kategoriler; formda öneri, listede filtre olarak gösterilir.</summary>
    public Task<List<string>> ListCategoriesAsync(CancellationToken ct) =>
        db.Products
            .Where(p => p.Category != null)
            .Select(p => p.Category!)
            .Distinct()
            .OrderBy(c => EF.Functions.Collate(c, Sorting.TurkishCollation))
            .Take(200)
            .ToListAsync(ct);

    public async Task<ProductResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == id).Select(ToResponse).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<ProductResponse> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        var product = new Product { StockCode = "", Name = "" };
        Apply(product, request);
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return await GetAsync(product.Id, ct);
    }

    public async Task<ProductResponse> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound();
        Apply(product, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private static void Apply(Product product, SaveProductRequest request)
    {
        product.StockCode = CodeFormat.Normalize(request.StockCode!);
        product.Name = request.Name!.Trim();
        product.Category = OptionalText.Clean(request.Category);
        product.Unit = request.Unit;
        product.Description = OptionalText.Clean(request.Description);
        product.UnitProductionSeconds = request.UnitProductionSeconds!.Value;
        product.IsActive = request.IsActive;
    }

    private static NotFoundException NotFound() => new("Ürün bulunamadı.");
}
