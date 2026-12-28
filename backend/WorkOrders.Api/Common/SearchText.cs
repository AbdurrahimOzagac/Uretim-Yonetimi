namespace WorkOrders.Api.Common;

/// <summary>
/// Büyük/küçük harf ve Türkçe I/ı/İ/i farkını yok sayan arama.
/// Aynı dönüşüm veritabanındaki search_text sütununda da yapılır; ikisi birlikte değişmelidir.
/// </summary>
public static class SearchText
{
    /// <summary>LIKE sorgularında kullanılacak kaçış karakteri.</summary>
    public const string Escape = @"\";

    /// <summary>search_text sütununu üreten SQL.</summary>
    public static string ColumnSql(string codeColumn, string nameColumn = "name") =>
        FoldSql($"{codeColumn} || ' ' || {nameColumn}");

    /// <summary>Metnin büyük/küçük harf ve ı/i farkı kalmamış hâli.</summary>
    public static string FoldSql(string expression) => $"lower(translate({expression}, 'İIı', 'iii'))";

    /// <summary>"İçinde geçen" deseni. Kullanıcının yazdığı % ve _ joker değil, düz metin sayılır.</summary>
    public static string Contains(string text)
    {
        var folded = text.Trim().Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i').ToLowerInvariant();
        return $"%{folded.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
    }
}
