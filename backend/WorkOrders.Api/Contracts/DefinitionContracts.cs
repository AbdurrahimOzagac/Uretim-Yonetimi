using System.ComponentModel.DataAnnotations;

namespace WorkOrders.Api.Contracts;

public class SaveDefinitionRequest
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [MaxLength(100, ErrorMessage = "Ad en fazla 100 karakter olabilir.")]
    public string? Name { get; set; }
}

/// <param name="UsageCount">Bu tipteki makine veya bu kategorideki ürün sayısı.</param>
public record DefinitionResponse(int Id, string Name, int UsageCount);
