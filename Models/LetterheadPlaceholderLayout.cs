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
        DefaultShowroomBlock
    ]);

    private static LetterheadPlaceholder DefaultShowroomBlock => new(
        "showroom.addressBlock", "Showroom address block", "showroom.addressBlock",
        "JAYALAKSHMI SILKS PRIVATE LIMITED\nPalarivattom\nExample Main Road\nKochi, Ernakulam\nKerala, 682028\n0484-0000000\nshowroom@example.com\nwww.example.com",
        "every", 137, 4, 68, 29, 6.5, "left", true, "shrink", "#FFFFFF");

    private static LetterheadPlaceholderLayout GroupShowroomPlaceholders(LetterheadPlaceholderLayout layout)
    {
        if (layout.Elements.Any(x => x.Binding == "showroom.addressBlock"))
            return layout;
        var legacy = layout.Elements.Where(x => x.Binding.StartsWith("showroom.", StringComparison.Ordinal)).ToArray();
        var group = DefaultShowroomBlock;
        if (legacy.Length > 0)
        {
            var left = legacy.Min(x => x.Xmm);
            var top = legacy.Min(x => x.Ymm);
            var right = legacy.Max(x => x.Xmm + x.WidthMm);
            var bottom = legacy.Max(x => x.Ymm + x.HeightMm);
            group = group with
            {
                Xmm = left, Ymm = top, WidthMm = right - left,
                HeightMm = Math.Min(297 - top, Math.Max(bottom - top, 27)),
                Visible = legacy.Any(x => x.Visible),
                Color = legacy[0].Color
            };
        }
        return layout with { Elements = layout.Elements.Where(x => !x.Binding.StartsWith("showroom.", StringComparison.Ordinal)).Append(group).ToArray() };
    }

    public static string DefaultJson => JsonSerializer.Serialize(Default);

    public static string EmptyJson => JsonSerializer.Serialize(new LetterheadPlaceholderLayout(CurrentSchemaVersion, Array.Empty<LetterheadPlaceholder>()));

    public static string NormalizeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return DefaultJson;
        try
        {
            var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(json);
            if (layout is null || !IsValid(layout))
                return DefaultJson;
            return JsonSerializer.Serialize(GroupShowroomPlaceholders(layout));
        }
        catch (JsonException)
        {
            return DefaultJson;
        }
    }

    public static string NormalizeSnapshotJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return EmptyJson;
        try
        {
            var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(json);
            if (layout is not null && layout.SchemaVersion == CurrentSchemaVersion &&
                layout.Elements is not null && layout.Elements.Count == 0)
                return EmptyJson;
            if (layout is not null && IsValid(layout)) return JsonSerializer.Serialize(layout);
        }
        catch (JsonException) { return EmptyJson; }
        return DefaultJson;
    }

    public static bool IsValid(LetterheadPlaceholderLayout layout)
    {
        var supportedBindings = new HashSet<string>(StringComparer.Ordinal)
        {
            "letter.reference", "letter.date", "letter.department", "letter.showroom",
            "letter.subject", "letter.preparedBy", "letter.printedBy",
            "showroom.name", "showroom.address", "showroom.state", "showroom.phone", "showroom.email", "showroom.addressBlock"
        };
        if (layout.SchemaVersion != CurrentSchemaVersion || layout.Elements is null || layout.Elements.Any(x => x is null) ||
            layout.Elements.Count is 0 or > 40 ||
            layout.Elements.Select(x => x.Key).Distinct(StringComparer.Ordinal).Count() != layout.Elements.Count)
            return false;
        return layout.Elements.All(x =>
            !string.IsNullOrWhiteSpace(x.Key) && x.Key.Length <= 80 &&
            supportedBindings.Contains(x.Binding) && x.Binding.Length <= 120 &&
            (x.SampleValue?.Length ?? 0) <= 2000 &&
            double.IsFinite(x.Xmm) && double.IsFinite(x.Ymm) &&
            double.IsFinite(x.WidthMm) && double.IsFinite(x.HeightMm) &&
            double.IsFinite(x.FontSizePt) &&
            x.Xmm >= 0 && x.Ymm >= 0 && x.WidthMm > 0 && x.HeightMm > 0 &&
            x.Xmm + x.WidthMm <= 210 && x.Ymm + x.HeightMm <= 297 &&
            (x.Binding is not ("letter.preparedBy" or "letter.printedBy") || x.Ymm + x.HeightMm <= 275) &&
            x.FontSizePt is >= 5 and <= 36 &&
            (x.Alignment is "left" or "center" or "right") &&
            x.PageScope == "every" &&
            (x.Overflow is "wrap" or "shrink" or "hide") &&
            System.Text.RegularExpressions.Regex.IsMatch(x.Color ?? "", "^#[0-9A-Fa-f]{6}$"));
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

    public double ResolveContentBottomMm(double configuredBottomMm)
    {
        var signatureTop = Elements
            .Where(x => x.Visible && x.PageScope == "every" && (x.Binding is "letter.preparedBy" or "letter.printedBy"))
            .Select(x => x.Ymm)
            .DefaultIfEmpty(297)
            .Min();
        var signatureReserve = signatureTop < 297 ? 297 - signatureTop + 4 : 0;
        return Math.Max(configuredBottomMm, signatureReserve);
    }

    public static double ResolveFontSizePt(LetterheadPlaceholder element, string value)
    {
        if (element.Overflow != "shrink" || string.IsNullOrEmpty(value))
            return element.FontSizePt;
        var estimatedCapacityAtBase = element.WidthMm * element.HeightMm /
            (element.FontSizePt * element.FontSizePt * 0.0746);
        var fitted = element.FontSizePt * Math.Min(1, Math.Sqrt(estimatedCapacityAtBase / value.Length));
        if (element.Binding == "showroom.addressBlock")
        {
            var lines = value.Split('\n');
            var heightFit = element.HeightMm * 72 / 25.4 / (lines.Length * 1.2);
            var widthFit = element.WidthMm * 72 / 25.4 / Math.Max(1, lines.Max(x => x.Length) * 0.55);
            fitted = Math.Min(fitted, Math.Min(heightFit, widthFit));
        }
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
