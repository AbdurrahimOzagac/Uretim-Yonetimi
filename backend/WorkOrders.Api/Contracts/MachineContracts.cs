using System.ComponentModel.DataAnnotations;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

public enum MachineSort { Code, Name, Status, CreatedAt }

public class MachineQuery : PageQuery
{
    public MachineSort Sort { get; set; } = MachineSort.Code;
    public bool Desc { get; set; }

    [MaxLength(200, ErrorMessage = "Arama metni en fazla 200 karakter olabilir.")]
    public string? Search { get; set; }

    public MachineStatus? Status { get; set; }
}

public class CreateMachineRequest
{
    [Required(ErrorMessage = "Makine kodu zorunludur.")]
    [MaxLength(50, ErrorMessage = "Makine kodu en fazla 50 karakter olabilir.")]
    [RegularExpression(CodeFormat.Pattern, ErrorMessage = CodeFormat.Message)]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Makine adı zorunludur.")]
    [MaxLength(200, ErrorMessage = "Makine adı en fazla 200 karakter olabilir.")]
    public string? Name { get; set; }

    public MachineStatus Status { get; set; } = MachineStatus.Active;
}

public class UpdateMachineStatusRequest
{
    [Required(ErrorMessage = "Durum zorunludur.")]
    public MachineStatus? Status { get; set; }
}

public record MachineResponse(int Id, string Code, string Name, MachineStatus Status, DateTimeOffset CreatedAt);
