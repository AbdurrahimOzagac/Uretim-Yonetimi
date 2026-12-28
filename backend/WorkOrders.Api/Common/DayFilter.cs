using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace WorkOrders.Api.Common;

public static class DayFilter
{
    /// <summary>Fabrikanın gününe göre tarih aralığı; iki uç da dahildir, boş uç sınırsızdır.</summary>
    public static IQueryable<T> WhereDay<T>(
        this IQueryable<T> query, Expression<Func<T, DateTimeOffset>> column, DateOnly? from, DateOnly? to, FactoryClock clock)
    {
        if (from is { } first)
        {
            var start = clock.StartOf(first);
            query = query.Where(On(value => value >= start));
        }
        if (to is { } last)
        {
            var end = clock.StartOf(last.AddDays(1));
            query = query.Where(On(value => value < end));
        }
        return query;

        Expression<Func<T, bool>> On(Expression<Func<DateTimeOffset, bool>> match) => Expression.Lambda<Func<T, bool>>(
            ReplacingExpressionVisitor.Replace(match.Parameters[0], column.Body, match.Body), column.Parameters);
    }
}
