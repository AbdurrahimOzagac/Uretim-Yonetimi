using System.Text.Json;
using System.Text.Json.Serialization;
using WorkOrders.Api.Common;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

/// <summary>
/// İşlem geçmişine satır ekler; kaydetmeyi çağıran yapar. Değişiklikle aynı transaction içinde olduğu için
/// biri olmadan diğeri kalıcı olmaz. Şifre ve güvenlik alanları buraya hiçbir zaman verilmez.
/// </summary>
public class AuditLog(AppDbContext db, CurrentUser user)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private record Change(object? Old, object? New);

    /// <param name="fields">Alanların eski ve yeni değerleri; değişmeyenler yazılmaz.</param>
    public void Add(AuditAction action, AuditSubject subject, long subjectId, string label,
        params (string Name, object? Old, object? New)[] fields)
    {
        var changes = fields.Where(f => !Equals(f.Old, f.New)).ToDictionary(f => f.Name, f => new Change(f.Old, f.New));
        db.AuditEntries.Add(new AuditEntry
        {
            At = DateTimeOffset.UtcNow,
            UserId = user.Id,
            UserName = user.Name,
            Action = action,
            Subject = subject,
            SubjectId = subjectId,
            SubjectLabel = label,
            Changes = changes.Count == 0 ? null : JsonSerializer.Serialize(changes, Json)
        });
    }
}
