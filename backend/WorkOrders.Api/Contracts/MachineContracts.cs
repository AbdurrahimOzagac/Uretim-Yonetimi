using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public enum MachineSort { Code, Name, Type, Location, Status, NextMaintenanceDate, CreatedAt }

public class MachineQuery : PageQuery
{
    public MachineSort Sort { get; set; } = MachineSort.Code;
    public bool Desc { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public MachineStatus? Status { get; set; }
    public int? TypeId { get; set; }

    // Sütun filtreleri: kod ve ad sütunda geçeni arar, konum birebir eşleşir, tarih aralıklarında iki uç da dahildir.
    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Code { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Location { get; set; }

    [DateInRange]
    public DateOnly? MaintenanceFrom { get; set; }

    [DateInRange]
    public DateOnly? MaintenanceTo { get; set; }

    [DateInRange]
    public DateOnly? CreatedFrom { get; set; }

    [DateInRange]
    public DateOnly? CreatedTo { get; set; }

    /// <summary>true ise yalnızca bakım tarihi geçmiş veya yaklaşan makineler.</summary>
    public bool MaintenanceDue { get; set; }
}

public enum StatusChangeSort { StartedAt, Duration }

public class StatusChangeQuery : PageQuery
{
    // Varsayılan: en yeni dönem en üstte.
    public StatusChangeSort Sort { get; set; } = StatusChangeSort.StartedAt;
    public bool Desc { get; set; } = true;

    public MachineStatus? Status { get; set; }
    public StopCategory? Category { get; set; }

    /// <summary>Dönemin başladığı gün.</summary>
    [DateInRange]
    public DateOnly? From { get; set; }

    [DateInRange]
    public DateOnly? To { get; set; }
}

/// <summary>Ekleme ve güncellemede ortak alanlar. Durum ayrı bir işlemle, nedeniyle birlikte değişir.</summary>
public class SaveMachineRequest
{
    [Required(ErrorMessage = "Makine kodu zorunludur.")]
    [MaxLength(50, ErrorMessage = "Makine kodu en fazla 50 karakter olabilir.")]
    [RegularExpression(CodeFormat.Pattern, ErrorMessage = CodeFormat.Message)]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Makine adı zorunludur.")]
    [MaxLength(200, ErrorMessage = "Makine adı en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    public int? TypeId { get; set; }

    [MaxLength(100, ErrorMessage = "Konum en fazla 100 karakter olabilir.")]
    public string? Location { get; set; }

    [MaxLength(200, ErrorMessage = "Marka ve model en fazla 200 karakter olabilir.")]
    public string? Model { get; set; }

    [MaxLength(100, ErrorMessage = "Seri numarası en fazla 100 karakter olabilir.")]
    public string? SerialNumber { get; set; }

    [DateInRange]
    public DateOnly? NextMaintenanceDate { get; set; }

    [MaxLength(50, ErrorMessage = "Cihaz numarası en fazla 50 karakter olabilir.")]
    [RegularExpression(CodeFormat.Pattern, ErrorMessage = CodeFormat.Message)]
    public string? DeviceId { get; set; }
}

public class CreateMachineRequest : SaveMachineRequest
{
    public MachineStatus Status { get; set; } = MachineStatus.Active;
}

public class UpdateMachineStatusRequest : IValidatableObject
{
    [Required(ErrorMessage = "Durum zorunludur.")]
    public MachineStatus? Status { get; set; }

    /// <summary>Makine durdurulurken zorunludur.</summary>
    public StopCategory? Category { get; set; }

    [MaxLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    public string? Reason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Status is null or MachineStatus.Active) yield break;
        if (Category is null)
            yield return new ValidationResult("Makine durdurulurken neden seçilmelidir.", [nameof(Category)]);
        if (Category == StopCategory.Other && string.IsNullOrWhiteSpace(Reason))
            yield return new ValidationResult("\"Diğer\" seçildiğinde açıklama yazılmalıdır.", [nameof(Reason)]);
    }
}

public record MachineResponse(
    int Id, string Code, string Name, int? TypeId, string? Type, string? Location, string? Model, string? SerialNumber,
    MachineStatus Status, DateOnly? NextMaintenanceDate, bool MaintenanceDue, long? RunningWorkOrderId,
    string? DeviceId, DateTimeOffset CreatedAt);

public record MachineStatusChangeResponse(
    long Id, MachineStatus Status, StopCategory? Category, string? Reason, DateTimeOffset StartedAt, DateTimeOffset? EndedAt);

/// <summary>Makinenin son günlerde hangi durumda ne kadar kaldığı.</summary>
public record MachineStatusSummaryResponse(int Days, double ActiveSeconds, double PassiveSeconds, double MaintenanceSeconds);
