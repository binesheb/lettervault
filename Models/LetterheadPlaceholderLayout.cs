using System.Text.Json;

namespace LetterVault.Models;

/// <summary>Versioned, semantic placeholder geometry for the shared A4 letterhead.</summary>
public sealed record LetterheadPlaceholderLayout(int SchemaVersion, IReadOnlyList<LetterheadPlaceholder> Elements)
{
    public const int CurrentSchemaVersion = 1;

    public static LetterheadPlaceholderLayout Default => new(CurrentSchemaVersion,
    [
        new("letter.reference", "Reference number", "letter.reference", "JSPL/CO/ADM/2026-27/000001", "first", 20, 48, 105, 7, 9, "left", true, "wrap"),
        new("letter.date", "Letter date", "letter.date", "20 December 2026", "first", 145, 48, 45, 7, 9, "right", true, "wrap"),
        new("letter.recipient.name", "Recipient name", "letter.recipient.name", "Mr. Sample Recipient", "first", 20, 62, 170, 7, 10, "left", true, "wrap"),
        new("letter.recipient.address", "Recipient address", "letter.recipient.address", "Sample address line 1\nSample address line 2\nKerala - 680001", "first", 20, 70, 170, 22, 9, "left", true, "wrap"),
        new("letter.subject", "Subject", "letter.subject", "Sample subject for layout testing", "first", 20, 96, 170, 12, 10, "left", true, "wrap"),
        new("letter.preparedBy", "Prepared by", "letter.preparedBy", "Sample Employee Name", "last", 20, 250, 85, 10, 9, "left", true, "wrap"),
        new("letter.printedBy", "Printed by", "letter.printedBy", "Sample Print User", "last", 115, 250, 75, 10, 9, "right", false, "hide")
    ]);

    public static string DefaultJson => JsonSerializer.Serialize(Default);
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
    string Overflow);
