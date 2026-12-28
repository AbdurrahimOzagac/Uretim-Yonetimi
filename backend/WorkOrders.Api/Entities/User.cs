using Microsoft.AspNetCore.Identity;

namespace WorkOrders.Api.Entities;

/// <summary>Roller sabittir; neye izin verdikleri Common/Permissions.cs içindedir.</summary>
public enum Role
{
    Operator,
    ShiftLead,
    Planner,
    Maintenance,
    Management,
    Admin
}

/// <summary>Hesap silinmez, kapatılır: geçmiş kayıtlar kimin yaptığını göstermeye devam eder.</summary>
public class User : IdentityUser<int>
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Şifreyi yönetici verdiyse kullanıcı ilk girişte değiştirmek zorundadır.</summary>
    public bool MustChangePassword { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kullanıcı adı ve ad soyadın aramaya uygun hâli; veritabanı üretir.</summary>
    public string SearchText { get; private set; } = null!;
}
