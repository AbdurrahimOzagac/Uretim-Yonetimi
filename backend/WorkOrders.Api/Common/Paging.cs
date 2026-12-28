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

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class PagingExtensions
{
    /// <summary>
    /// Sorgu sıralanmış olmalıdır; yoksa sayfalar arasında kayıt tekrarlanabilir.
    /// Önce sayfa kesilir, sonra dönüştürülür: ilişkili tablolar yalnızca o sayfa için okunur.
    /// </summary>
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<T, TResult>(
        this IOrderedQueryable<T> query, PageQuery page, Expression<Func<T, TResult>> selector, CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page.Page - 1) * page.PageSize)
            .Take(page.PageSize)
            .Select(selector)
            .ToListAsync(ct);
        return new PagedResult<TResult>(items, page.Page, page.PageSize, totalCount);
    }
}
