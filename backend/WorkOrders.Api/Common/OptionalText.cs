namespace WorkOrders.Api.Common;

public static class OptionalText
{
    /// <summary>Boş bırakılan isteğe bağlı alanlar veritabanında NULL olur.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
