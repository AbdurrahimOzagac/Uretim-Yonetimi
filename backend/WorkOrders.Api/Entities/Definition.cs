namespace WorkOrders.Api.Entities;

/// <summary>Kullanıcının yönettiği adlardan oluşan liste. Ad değişince ona bağlı bütün kayıtlarda değişmiş olur.</summary>
public abstract class Definition
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Büyük/küçük harf farkı olmayan ad; "Pres" ile "PRES" ayrı ayrı eklenemesin diye benzersizdir. Veritabanı üretir.</summary>
    public string NameKey { get; private set; } = null!;
}

public class MachineType : Definition;

public class ProductCategory : Definition;
