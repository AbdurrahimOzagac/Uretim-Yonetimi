using System.ComponentModel.DataAnnotations;

namespace WorkOrders.Api.Common;

/// <summary>"0026" gibi yazım hatalarını yakalar.</summary>
public class DateInRangeAttribute() : ValidationAttribute("Tarih 2000 ile 2100 yılları arasında olmalıdır.")
{
    public override bool IsValid(object? value) => value is not DateOnly date || date.Year is >= 2000 and <= 2100;
}
