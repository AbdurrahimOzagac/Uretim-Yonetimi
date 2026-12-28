using System.Linq.Expressions;

namespace WorkOrders.Api.Common;

public static class Sorting
{
    /// <summary>Türk alfabesi sırası: c, ç, d ... ı, i.</summary>
    public const string TurkishCollation = "tr-TR-x-icu";

    public static IOrderedQueryable<T> SortBy<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool desc) =>
        desc ? query.OrderByDescending(key) : query.OrderBy(key);

    /// <summary>Eşit değerlerde sırayı sabitler; yoksa aynı kayıt iki sayfada birden çıkabilir.</summary>
    public static IOrderedQueryable<T> ThenSortBy<T, TKey>(this IOrderedQueryable<T> query, Expression<Func<T, TKey>> key, bool desc) =>
        desc ? query.ThenByDescending(key) : query.ThenBy(key);
}
