using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace WorkOrders.Api.Common;

public class PageQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Sayfa numarası 1 ile 1.000.000 arasında olmalıdır.")]
    public int Page { get; set; } = 1;

    // Üst sınır, tek istekle bütün tablonun çekilmesini engeller.
    [Range(1, 100, ErrorMessage = "Sayfa boyutu 1 ile 100 arasında olmalıdır.")]
    public int PageSize { get; set; } = 20;
}

/// <param name="HasMore">true ise kayıt sayısı TotalCount'tan fazladır: "10.000+".</param>
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public static class PagingExtensions
{
    /// <summary>
    /// Milyonlarca kaydı saymak ve atlamak pahalıdır, kimse de 500. sayfadan sonrasına elle bakmaz.
    /// Bu sınırdan sonrası için arama ve filtre kullanılır.
    /// </summary>
    public const int MaxRows = 10_000;

    /// <summary>
    /// Sorgu sıralanmış olmalıdır; yoksa sayfalar arasında kayıt tekrarlanabilir.
    /// Önce sayfa kesilir, sonra dönüştürülür: ilişkili tablolar yalnızca o sayfa için okunur.
    /// </summary>
    /// <param name="unsorted">Aynı kayıtların sıralanmamış hâli; sayarken boşuna sıralanmasınlar diye verilir.</param>
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<T, TResult>(
        this IOrderedQueryable<T> query, PageQuery page, Expression<Func<T, TResult>> selector, CancellationToken ct,
        IQueryable<T>? unsorted = null)
    {
        var count = await (unsorted ?? query).Take(MaxRows + 1).CountAsync(ct);
        var skip = (page.Page - 1) * page.PageSize;
        var items = skip >= Math.Min(count, MaxRows)
            ? []
            : await query.Skip(skip).Take(page.PageSize).Select(selector).ToListAsync(ct);
        return new PagedResult<TResult>(items, page.Page, page.PageSize, Math.Min(count, MaxRows), count > MaxRows);
    }
}
