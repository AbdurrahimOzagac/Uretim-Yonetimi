using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WorkOrders.Api.Data.Configurations;

namespace WorkOrders.Api.Common;

/// <summary>İstenen kayıt yok: 404.</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>İstek geçerli ama kayıtların şu anki durumuyla çelişiyor: 409.</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>Yetki var ama bu kayıt için yeterli değil: 403.</summary>
public class ForbiddenException(string message) : Exception(message);

/// <summary>Tek bir alan geçersiz: 400. Form, hatayı ilgili alanın altında gösterir.</summary>
public class InvalidFieldException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

/// <summary>Hataları tek yerde uygun HTTP koduna ve ProblemDetails yanıtına çevirir.</summary>
public class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        (int Status, string Title, string Detail)? error = exception switch
        {
            InvalidFieldException e => (StatusCodes.Status400BadRequest, "Geçersiz istek", e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, "Kayıt bulunamadı", e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, "Yetkiniz yok", e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, "İşlem yapılamadı", e.Message),
            _ => FromDatabaseError(exception)
        };

        // Beklenmeyen hata: ayrıntı loga yazılır, kullanıcıya genel bir 500 döner.
        if (error is not { } known) return false;

        context.Response.StatusCode = known.Status;
        var details = new ProblemDetails { Status = known.Status, Title = known.Title, Detail = known.Detail };
        if (exception is InvalidFieldException field)
            details.Extensions["errors"] = new Dictionary<string, string[]> { [field.Field] = [field.Message] };

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = details });
    }

    // "Önce var mı diye bak, sonra ekle" iki eşzamanlı istekte yanılır.
    // Bu yüzden kararı veritabanı kısıtı verir, biz yalnızca sonucunu anlaşılır mesaja çeviririz.
    private static (int, string, string)? FromDatabaseError(Exception exception)
    {
        var postgres = exception as PostgresException
            ?? (exception as DbUpdateException)?.InnerException as PostgresException;

        // PostgreSQL metinlerde \u0000 karakterini kabul etmez.
        if (postgres?.SqlState == PostgresErrorCodes.CharacterNotInRepertoire)
            return Invalid("Metin geçersiz bir karakter içeriyor.");

        return postgres?.ConstraintName switch
        {
            "ix_machines_code" => Conflict("Bu makine kodu zaten kullanılıyor."),
            "ix_machines_device_id" => Conflict("Bu cihaz başka bir makineye bağlı."),
            "ix_products_stock_code" => Conflict("Bu stok kodu zaten kullanılıyor."),
            "ix_machine_types_name_key" => Conflict("Bu makine tipi zaten var."),
            "ix_product_categories_name_key" => Conflict("Bu kategori zaten var."),
            // Liste kaydı, tam seçildiği sırada silinmiş ya da tam silinirken seçilmiştir.
            "fk_machines_machine_types_type_id" => Conflict("Bu makine tipi az önce değişti. Sayfayı yenileyip tekrar deneyin."),
            "fk_products_product_categories_category_id" => Conflict("Bu kategori az önce değişti. Sayfayı yenileyip tekrar deneyin."),
            "ix_users_normalized_user_name" => Conflict("Bu kullanıcı adı zaten kullanılıyor."),
            "ix_production_records_request_id" => Conflict("Bu istek numarası daha önce kullanılmış."),
            WorkOrderConfiguration.OneActivePerMachineIndex => Conflict("Bu makinede zaten devam eden bir iş emri var."),
            "fk_work_orders_machines_machine_id" => Invalid("Seçilen makine bulunamadı."),
            "fk_work_orders_products_product_id" => Invalid("Seçilen ürün bulunamadı."),
            _ => null
        };

        static (int, string, string) Conflict(string message) => (StatusCodes.Status409Conflict, "İşlem yapılamadı", message);
        static (int, string, string) Invalid(string message) => (StatusCodes.Status400BadRequest, "Geçersiz istek", message);
    }
}
