namespace WorkOrders.Api.Common;

/// <summary>
/// Fabrikanın yerel günü. Sunucu UTC çalışır; "bugün" ve "gün sonu" ise fabrikanın saatine göredir.
/// </summary>
public class FactoryClock(IConfiguration configuration, TimeProvider time)
{
    public string TimeZoneId { get; } = configuration["Factory:TimeZone"] ?? "Europe/Istanbul";

    private TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone).DateTime);

    /// <summary>Yerel günün başladığı an (UTC).</summary>
    public DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
