using System.Text.Json;

namespace LetterVault.Models;

/// <summary>Versioned, semantic placeholder geometry for the shared A4 letterhead.</summary>
public sealed record LetterheadPlaceholderLayout(int SchemaVersion, IReadOnlyList<LetterheadPlaceholder> Elements)
{
    public const int CurrentSchemaVersion = 2;

    public static LetterheadPlaceholderLayout Default => new(CurrentSchemaVersion,
    [
        new("letter.reference", "Reference number", "letter.reference", "JSPL/CO/ADM/2026-27/000001", "first", 20, 51, 105, 6, 9, "left", true, "shrink"),
        new("letter.date", "Letter date", "letter.date", "20 December 2026", "first", 145, 51, 45, 6, 9, "right", true, "shrink"),
        new("letter.department", "Department", "letter.department", "Administration", "first", 20, 59, 75, 6, 9, "left", true, "shrink"),
        new("letter.showroom", "Showroom", "letter.showroom", "Palarivattom", "first", 105, 59, 85, 6, 9, "right", true, "shrink"),
        new("letter.subject", "Subject", "letter.subject", "Sample subject for layout testing", "first", 20, 68, 170, 8, 10, "left", true, "shrink"),
        PreparedByBlock,
        ApprovedByBlock,
        PrintedByBlock,
        DefaultShowroomBlock
    ]);

    private static LetterheadPlaceholder PreparedByBlock => new("letter.preparedBy", "Prepared by", "letter.preparedBy", "Prepared by: Sample Employee", "last", 20, 265, 55, 7, 8, "left", true, "shrink");
    private static LetterheadPlaceholder ApprovedByBlock => new("letter.approvedBy", "Approved by", "letter.approvedBy", "Approved by: Sample Manager", "last", 77, 265, 55, 7, 8, "center", true, "shrink");
    private static LetterheadPlaceholder PrintedByBlock => new("letter.printedBy", "Printed by", "letter.printedBy", "Printed by: Sample Print User", "last", 134, 265, 56, 7, 8, "right", true, "shrink");

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLabeledAttribution => Elements.Any(x => x.Binding == "letter.approvedBy");
    public static string PersonName(AppUser? user) => string.IsNullOrWhiteSpace(user?.DisplayName) ? user?.Username ?? "" : user.DisplayName.Trim();
    public static string Attribution(string label, string? value) => string.IsNullOrWhiteSpace(value) ? "" : label + ": " + value.Trim();

    private static LetterheadPlaceholder DefaultShowroomBlock => new(
        "showroom.addressBlock", "Showroom address block", "showroom.addressBlock",
        "JAYALAKSHMI SILKS PRIVATE LIMITED\nPalarivattom\nExample Main Road\nKochi, Ernakulam\nKerala, 682028\n0484-0000000\nshowroom@example.com\nwww.example.com",
        "every", 140, 10, 65, 31, 8.5, "left", true, "shrink", "#FFFFFF");

    // Only active layouts are upgraded; approved snapshots retain their original geometry.
    private static LetterheadPlaceholderLayout UpgradeActiveLayout(LetterheadPlaceholderLayout layout)
    {
        if (layout.SchemaVersion == CurrentSchemaVersion && layout.HasLabeledAttribution && layout.Elements.Any(x => x.Binding == "showroom.addressBlock"))
        {
            // The corporate stationery requires the contact block on every newly issued page.
            // Preserve its saved geometry and styling but repair a previously hidden block.
            return layout with
            {
                Elements = layout.Elements.Select(x => x.Binding == "showroom.addressBlock"
                    ? x with { Visible = true, PageScope = "every" }
                    : x).ToArray()
            };
        }
        var block = DefaultShowroomBlock;
        // Re-align the active legacy fields to a single 20 mm content margin.
        // Preserve each field's visibility and colour, but not obsolete misaligned coordinates.
        var fields = Default.Elements.Where(x => x.Binding is "letter.reference" or "letter.date" or "letter.department" or "letter.showroom" or "letter.subject")
            .Select(x =>
            {
                var former = layout.Elements.FirstOrDefault(y => y.Binding == x.Binding);
                return former is null ? x : x with { Visible = former.Visible, Color = former.Color };
            }).ToList();
        if (!fields.Any(x => x.Visible && x.Binding is ("letter.department" or "letter.showroom")))
            fields = fields.Select(x => x.Binding == "letter.subject" ? x with { Ymm = 63 } : x).ToList();
        fields.AddRange([PreparedByBlock, ApprovedByBlock, PrintedByBlock, block]);
        return new LetterheadPlaceholderLayout(CurrentSchemaVersion, fields);
    }

    public static string DefaultJson => JsonSerializer.Serialize(Default);

    public static string EmptyJson => JsonSerializer.Serialize(new LetterheadPlaceholderLayout(1, Array.Empty<LetterheadPlaceholder>()));

    public static string NormalizeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return DefaultJson;
        try
        {
            var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(json);
            if (layout is null || !IsValid(layout))
                return DefaultJson;
            return JsonSerializer.Serialize(UpgradeActiveLayout(layout));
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
            if (layout is not null && (layout.SchemaVersion is 1 or CurrentSchemaVersion) &&
                layout.Elements is not null && layout.Elements.Count == 0)
                return JsonSerializer.Serialize(layout);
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
            "letter.subject", "letter.preparedBy", "letter.approvedBy", "letter.printedBy",
            "showroom.name", "showroom.address", "showroom.state", "showroom.phone", "showroom.email", "showroom.addressBlock"
        };
        if (layout.SchemaVersion is not (1 or CurrentSchemaVersion) || layout.Elements is null || layout.Elements.Any(x => x is null) ||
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
            (x.Binding is not ("letter.preparedBy" or "letter.approvedBy" or "letter.printedBy") || x.Ymm + x.HeightMm <= 275) &&
            x.FontSizePt is >= 5 and <= 36 &&
            (x.Alignment is "left" or "center" or "right") &&
            (layout.SchemaVersion == 1 ? x.PageScope == "every" : x.PageScope is "every" or "first" or "last") &&
            (x.Overflow is "wrap" or "shrink" or "hide") &&
            System.Text.RegularExpressions.Regex.IsMatch(x.Color ?? "", "^#[0-9A-Fa-f]{6}$"));
    }

    public double ResolveContentStartMm(double configuredStartMm)
    {
        var placeholderBottom = Elements
            .Where(x => x.Visible && x.PageScope != "last" && x.Binding is not ("letter.body" or "letter.preparedBy" or "letter.approvedBy" or "letter.printedBy"))
            .Select(x => x.Ymm + x.HeightMm)
            .DefaultIfEmpty(0)
            .Max();
        return Math.Max(SchemaVersion >= 2 ? Math.Max(46, configuredStartMm) : configuredStartMm, placeholderBottom > 0 ? placeholderBottom + 4 : 0);
    }

    public double ResolveContinuationStartMm(double configuredStartMm)
    {
        if (SchemaVersion < 2) return ResolveContentStartMm(configuredStartMm);
        var repeatedBottom = Elements.Where(x => x.Visible && x.PageScope == "every" &&
            x.Binding is not ("letter.preparedBy" or "letter.approvedBy" or "letter.printedBy"))
            .Select(x => x.Ymm + x.HeightMm).DefaultIfEmpty(0).Max();
        return Math.Max(Math.Max(46, configuredStartMm), repeatedBottom + 4);
    }

    public double ResolveContentBottomMm(double configuredBottomMm)
    {
        var signatureTop = Elements
            .Where(x => x.Visible && (x.Binding is "letter.preparedBy" or "letter.approvedBy" or "letter.printedBy"))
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
