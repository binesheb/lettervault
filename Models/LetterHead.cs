using System.ComponentModel.DataAnnotations;

namespace LetterVault.Models;

public class LetterHead
{
    public int Id { get; set; }
    [Required] public required string Name { get; set; }
    // Legacy schema columns retained for compatibility; the current renderer uses A4 artwork and semantic placeholders.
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

    /// <summary>Full-page A4 artwork exported from the approved CorelDRAW master.</summary>
    [StringLength(500)]
    public string? TemplateArtworkPath { get; set; }

    /// <summary>Versioned semantic placeholder geometry in millimetres.</summary>
    public string PlaceholderLayoutJson { get; set; } = LetterheadPlaceholderLayout.DefaultJson;

    /// <summary>Legacy showroom-details geometry retained for backward compatibility.</summary>
    [Range(0, 95)] public double HeaderDetailsLeftPercent { get; set; } = 66;
    [Range(0, 20)] public double HeaderDetailsTopPercent { get; set; } = 2.2;
    [Range(5, 34)] public double HeaderDetailsWidthPercent { get; set; } = 29;
    [Range(5, 14)] public double HeaderDetailsHeightPercent { get; set; } = 9.5;
    [Range(5, 12)] public double HeaderDetailsFontSizePt { get; set; } = 7.2;
    [StringLength(8)] public string HeaderDetailsColor { get; set; } = "#FFFFFF";
    [StringLength(10)] public string HeaderDetailsAlignment { get; set; } = "right";
    [Range(30, 220)] public double BodyTopMarginMm { get; set; } = 43;
    [Range(15, 80)] public double BodyBottomMarginMm { get; set; } = 27;
}
