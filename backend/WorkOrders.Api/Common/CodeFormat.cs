namespace WorkOrders.Api.Common;

/// <summary>Makine ve stok kodlarının ortak biçimi.</summary>
public static class CodeFormat
{
    public const string Pattern = @"^\s*[A-Za-z0-9][A-Za-z0-9._\-]*\s*$";
    public const string Message = "Kod yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi içerebilir.";

    /// <summary>"pres-1" ile "PRES-1" aynı kod sayılsın diye tek biçime çevirir.</summary>
    public static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
