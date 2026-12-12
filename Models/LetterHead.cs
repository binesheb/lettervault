using System.ComponentModel.DataAnnotations;

namespace LetterVault.Models;

public class LetterHead
{
    public int Id { get; set; }
    [Required] public required string Name { get; set; }
    public string HeaderHtml { get; set; } = "";
    public string FooterHtml { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [StringLength(100)]
    public string ReferenceFormat { get; set; } = "{COMPANY}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}";
    [StringLength(20)]
    public string ReferencePrefix { get; set; } = "JSPL";
    [StringLength(20)]
    public string CompanyCode { get; set; } = "JSPL";
    [Range(1, 12)]
    public int ReferenceSequencePadding { get; set; } = 6;
}
