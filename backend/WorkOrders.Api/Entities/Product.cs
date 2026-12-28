namespace WorkOrders.Api.Entities;

/// <summary>Miktarlar tam sayı olduğu için yalnızca sayılabilir birimler vardır.</summary>
public enum ProductUnit
{
    Piece,
    Set,
    Package,
    Box
}

public class Product
{
    public int Id { get; set; }
    public required string StockCode { get; set; }
    public required string Name { get; set; }
    public int? CategoryId { get; set; }
    public ProductCategory? Category { get; set; }
    public ProductUnit Unit { get; set; }
    public string? Description { get; set; }

    /// <summary>Bir birim üretmek için gereken süre (saniye).</summary>
    public decimal UnitProductionSeconds { get; set; }

    /// <summary>Kullanımdan kalkan ürün silinmez, pasif yapılır; yeni iş emrinde seçilemez.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kod ve adın aramaya uygun hâli; veritabanı üretir.</summary>
    public string SearchText { get; private set; } = null!;
}
