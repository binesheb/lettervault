using System.Text.Json;

namespace LetterVault.Models;

/// <summary>Versioned, semantic placeholder geometry for the shared A4 letterhead.</summary>
public sealed record LetterheadPlaceholderLayout(int SchemaVersion, IReadOnlyList<LetterheadPlaceholder> Elements)
{
    public const int CurrentSchemaVersion = 1;

    public static LetterheadPlaceholderLayout Default => new(CurrentSchemaVersion,
    [
        new("letter.reference", "Reference number", "letter.reference", "JSPL/CO/ADM/2026-27/000001", "every", 20, 48, 105, 7, 9, "left", true, "wrap"),
        new("letter.date", "Letter date", "letter.date", "20 December 2026", "every", 145, 48, 45, 7, 9, "right", true, "wrap"),
        new("letter.department", "Department", "letter.department", "Administration", "every", 20, 62, 75, 7, 9, "left", true, "wrap"),
        new("letter.showroom", "Showroom", "letter.showroom", "Palarivattom", "every", 105, 62, 85, 7, 9, "right", true, "wrap"),
        new("letter.subject", "Subject", "letter.subject", "Sample subject for layout testing", "every", 20, 96, 170, 12, 10, "left", true, "wrap"),
        new("letter.preparedBy", "Prepared by", "letter.preparedBy", "Sample Employee Name", "every", 20, 250, 85, 10, 9, "left", true, "wrap"),
        new("letter.printedBy", "Printed by", "letter.printedBy", "Sample Print User", "every", 115, 250, 75, 10, 9, "right", false, "hide"),
        new("showroom.name", "Showroom name", "showroom.name", "Palarivattom", "every", 145, 6, 60, 5, 7.2, "right", true, "wrap", "#FFFFFF"),
        new("showroom.address", "Showroom address", "showroom.address", "Palarivattom, Kochi", "every", 145, 11, 60, 7, 6.5, "right", true, "wrap", "#FFFFFF"),
        new("showroom.state", "Showroom state and location", "showroom.state", "Kerala, India", "every", 145, 18, 60, 4, 6.5, "right", true, "wrap", "#FFFFFF"),
        new("showroom.phone", "Showroom phone", "showroom.phone", "Ph No : +91 00000 00000", "every", 145, 22, 60, 4, 6.5, "right", true, "wrap", "#FFFFFF"),
        new("showroom.email", "Showroom email", "showroom.email", "E-mail : showroom@example.com", "every", 145, 26, 60, 4, 6.5, "right", true, "wrap", "#FFFFFF")
    ]);

    public static string DefaultJson => JsonSerializer.Serialize(Default);

    public static string NormalizeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return DefaultJson;
        try
        {
            var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(json);
            if (layout is null || layout.SchemaVersion != CurrentSchemaVersion ||
                layout.Elements is null || layout.Elements.Count == 0)
                return DefaultJson;
            return JsonSerializer.Serialize(layout);
        }
        catch (JsonException)
        {
            return DefaultJson;
        }
    }

    public double ResolveContentStartMm(double configuredStartMm)
    {
        var placeholderBottom = Elements
            .Where(x => x.Visible && x.PageScope == "every" && x.Binding is not ("letter.body" or "letter.preparedBy" or "letter.printedBy"))
            .Select(x => x.Ymm + x.HeightMm)
            .DefaultIfEmpty(0)
            .Max();
        return Math.Max(configuredStartMm, placeholderBottom > 0 ? placeholderBottom + 4 : 0);
    }

    public static double ResolveFontSizePt(LetterheadPlaceholder element, string value)
    {
        if (element.Overflow != "shrink" || string.IsNullOrEmpty(value))
            return element.FontSizePt;
        var estimatedCapacityAtBase = element.WidthMm * element.HeightMm /
            (element.FontSizePt * element.FontSizePt * 0.0746);
        if (value.Length <= estimatedCapacityAtBase)
            return element.FontSizePt;
        var fitted = element.FontSizePt * Math.Sqrt(estimatedCapacityAtBase / value.Length);
        return Math.Max(5, Math.Min(element.FontSizePt, fitted));
    }
}

public sealed record LetterheadPlaceholder(
    string Key,
    string Label,
    string Binding,
    string SampleValue,
    string PageScope,
    double Xmm,
    double Ymm,
    double WidthMm,
    double HeightMm,
    double FontSizePt,
    string Alignment,
    bool Visible,
    string Overflow,
    string Color = "#20252B");
