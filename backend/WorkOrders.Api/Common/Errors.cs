using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WorkOrders.Api.Common;

/// <summary>İstenen kayıt yok: 404.</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>İstek geçerli ama kayıtların şu anki durumuyla çelişiyor: 409.</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>Hataları tek yerde uygun HTTP koduna ve ProblemDetails yanıtına çevirir.</summary>
public class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        (int Status, string Title, string Detail)? error = exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, "Kayıt bulunamadı", e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, "İşlem yapılamadı", e.Message),
            _ when UniqueViolationMessage(exception) is { } message =>
                (StatusCodes.Status409Conflict, "İşlem yapılamadı", message),
            _ => null
        };

        // Beklenmeyen hata: ayrıntı loga yazılır, kullanıcıya genel bir 500 döner.
        if (error is not { } known) return false;

        context.Response.StatusCode = known.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = known.Status, Title = known.Title, Detail = known.Detail }
        });
    }

    // "Önce var mı diye bak, sonra ekle" iki eşzamanlı istekte yanılır.
    // Bu yüzden kararı unique index verir, biz yalnızca sonucunu anlaşılır mesaja çeviririz.
    private static string? UniqueViolationMessage(Exception exception)
    {
        var postgres = exception as PostgresException
            ?? (exception as DbUpdateException)?.InnerException as PostgresException;

        if (postgres?.SqlState != PostgresErrorCodes.UniqueViolation) return null;

        return postgres.ConstraintName switch
        {
            "ix_machines_code" => "Bu makine kodu zaten kullanılıyor.",
            "ix_products_stock_code" => "Bu stok kodu zaten kullanılıyor.",
            _ => null
        };
    }
}
