namespace WorkOrders.Api.Entities;

public class Product
{
    public int Id { get; set; }
    public required string StockCode { get; set; }
    public required string Name { get; set; }

    /// <summary>Bir adet üretmek için gereken süre (saniye).</summary>
    public decimal UnitProductionSeconds { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
