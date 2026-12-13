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
    public string ReferenceFormat { get; set; } = "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}";
    [StringLength(20)]
    public string ReferencePrefix { get; set; } = "JSPL";
    [Range(1, 12)]
    public int ReferenceSequencePadding { get; set; } = 6;

    [StringLength(250)]
    public string FooterLocations { get; set; } = "KOCHI | TRIVANDRUM | THRISSUR | CALICUT | MANGALORE";
    [StringLength(30)]
    public string CompanyGSTIN { get; set; } = "32AABCJ9829N1Z3";
    [StringLength(30)]
    public string CompanyCIN { get; set; } = "U52321KL1994PTC007763";
}
