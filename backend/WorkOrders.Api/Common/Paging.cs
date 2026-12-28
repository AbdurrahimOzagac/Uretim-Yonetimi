using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace WorkOrders.Api.Common;

public class PageQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Sayfa numarası 1 veya daha büyük olmalıdır.")]
    public int Page { get; set; } = 1;

    // Üst sınır, tek istekle bütün tablonun çekilmesini engeller.
    [Range(1, 100, ErrorMessage = "Sayfa boyutu 1 ile 100 arasında olmalıdır.")]
    public int PageSize { get; set; } = 20;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class PagingExtensions
{
    /// <summary>Sorgu sıralanmış olmalıdır; yoksa sayfalar arasında kayıt tekrarlanabilir.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page.Page - 1) * page.PageSize)
            .Take(page.PageSize)
            .ToListAsync(ct);
        return new PagedResult<T>(items, page.Page, page.PageSize, totalCount);
    }
}

public static class SearchPattern
{
    /// <summary>ILike bu parametre verilmezse kaçış karakterini kapatır.</summary>
    public const string Escape = @"\";

    /// <summary>Kullanıcının yazdığı % ve _ karakterlerini joker değil, düz metin sayar.</summary>
    public static string Contains(string text) =>
        $"%{text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
}
