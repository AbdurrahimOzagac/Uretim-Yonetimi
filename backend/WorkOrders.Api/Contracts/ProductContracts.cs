using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public enum ProductSort { StockCode, Name, Category, UnitProductionSeconds, CreatedAt }

public class ProductQuery : PageQuery
{
    public ProductSort Sort { get; set; } = ProductSort.StockCode;
    public bool Desc { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    public bool? IsActive { get; set; }

    // Sütun filtreleri: metinler sütunda geçeni arar, aralıklarda iki uç da dahildir.
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? StockCode { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    /// <summary>Birim üretim süresi, saniye.</summary>
    public decimal? SecondsFrom { get; set; }
    public decimal? SecondsTo { get; set; }

    [DateInRange]
    public DateOnly? CreatedFrom { get; set; }

    [DateInRange]
    public DateOnly? CreatedTo { get; set; }
}

/// <summary>Ürün ekleme ve güncelleme aynı alanları kullanır.</summary>
public class SaveProductRequest : IValidatableObject
{
    [Required(ErrorMessage = "Stok kodu zorunludur.")]
    [MaxLength(50, ErrorMessage = "Stok kodu en fazla 50 karakter olabilir.")]
    [RegularExpression(CodeFormat.Pattern, ErrorMessage = CodeFormat.Message)]
    public string? StockCode { get; set; }

    [Required(ErrorMessage = "Ürün adı zorunludur.")]
    [MaxLength(200, ErrorMessage = "Ürün adı en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    public int? CategoryId { get; set; }

    public ProductUnit Unit { get; set; } = ProductUnit.Piece;

    [MaxLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    [Required(ErrorMessage = "Birim üretim süresi zorunludur.")]
    [Range(typeof(decimal), "0.01", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Birim üretim süresi 0,01 ile 99.999.999,99 saniye arasında olmalıdır.")]
    public decimal? UnitProductionSeconds { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        // Veritabanı iki ondalık tutar; fazlasını sessizce yuvarlamak yerine bildiririz.
        if (UnitProductionSeconds is { } seconds && decimal.Round(seconds, 2) != seconds)
            yield return new ValidationResult(
                "Birim üretim süresi en fazla iki ondalık basamak içerebilir.", [nameof(UnitProductionSeconds)]);
    }
}

public record ProductResponse(
    int Id, string StockCode, string Name, int? CategoryId, string? Category, ProductUnit Unit, string? Description,
    decimal UnitProductionSeconds, bool IsActive, DateTimeOffset CreatedAt);
