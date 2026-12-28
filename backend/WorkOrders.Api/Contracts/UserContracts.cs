using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public class LoginRequest
{
    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
    [MaxLength(50, ErrorMessage = "Kullanıcı adı en fazla 50 karakter olabilir.")]
    public string? UserName { get; set; }

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [MaxLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    public string? Password { get; set; }
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Mevcut şifre zorunludur.")]
    [MaxLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    public string? CurrentPassword { get; set; }

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Şifre 8 ile 128 karakter arasında olmalıdır.")]
    public string? NewPassword { get; set; }
}

public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Şifre 8 ile 128 karakter arasında olmalıdır.")]
    public string? Password { get; set; }
}

public class UpdateUserRequest
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [MaxLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    public string? FullName { get; set; }

    /// <summary>Boş olabilir: rolsüz kullanıcı giriş yapar ama hiçbir şey göremez.</summary>
    public List<Role> Roles { get; set; } = [];

    public bool IsActive { get; set; } = true;
}

public class CreateUserRequest : UpdateUserRequest
{
    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
    [MaxLength(50, ErrorMessage = "Kullanıcı adı en fazla 50 karakter olabilir.")]
    [RegularExpression(@"^\s*[a-zA-Z0-9._-]+\s*$",
        ErrorMessage = "Kullanıcı adında yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi olabilir.")]
    public string? UserName { get; set; }

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Şifre 8 ile 128 karakter arasında olmalıdır.")]
    public string? Password { get; set; }
}

public enum UserSort { UserName, FullName, IsActive, CreatedAt }

public class UserQuery : PageQuery
{
    public UserSort Sort { get; set; } = UserSort.UserName;
    public bool Desc { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public Role? Role { get; set; }
    public bool? IsActive { get; set; }

    // Sütun filtreleri: metinler sütunda geçeni arar.
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? FullName { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? UserName { get; set; }

    [DateInRange]
    public DateOnly? CreatedFrom { get; set; }

    [DateInRange]
    public DateOnly? CreatedTo { get; set; }
}

public class OperatorQuery : PageQuery
{
    /// <summary>Ad veya kullanıcı adı.</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public Role? Role { get; set; }

    /// <summary>true ise yalnızca üzerinde açık iş emri olmayanlar.</summary>
    public bool Idle { get; set; }
}

public class AuditQuery : PageQuery
{
    public AuditSubject? Subject { get; set; }
    public AuditAction? Action { get; set; }
    public int? UserId { get; set; }

    /// <summary>İşlemi yapanın adı.</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? UserName { get; set; }

    /// <summary>Değişen kaydın kodu, numarası veya adı.</summary>
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Label { get; set; }

    [DateInRange]
    public DateOnly? From { get; set; }

    [DateInRange]
    public DateOnly? To { get; set; }
}

public record MeResponse(
    int Id, string UserName, string FullName, bool MustChangePassword,
    IReadOnlyList<string> Roles, IReadOnlyList<Permission> Permissions);

public record UserResponse(
    int Id, string UserName, string FullName, bool IsActive, bool MustChangePassword,
    IReadOnlyList<string> Roles, DateTimeOffset CreatedAt);

/// <param name="OpenOrders">Üzerindeki bekleyen ve devam eden iş emri sayısı.</param>
public record OperatorResponse(int Id, string FullName, int OpenOrders);

/// <param name="Changes">Değişen alanların eski ve yeni değerleri (JSON).</param>
public record AuditEntryResponse(
    long Id, DateTimeOffset At, int UserId, string UserName, AuditAction Action,
    AuditSubject Subject, long SubjectId, string SubjectLabel, System.Text.Json.JsonElement? Changes);
