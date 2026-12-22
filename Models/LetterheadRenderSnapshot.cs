using System.Text.Json;

namespace LetterVault.Models;

/// <summary>
/// Immutable rendering settings captured at approval. This keeps the approved
/// stationery, semantic placeholder layout and asset version stable if the active master changes.
/// </summary>
public sealed record LetterheadRenderSnapshot(
    string CompanyName,
    string? TemplateArtworkPath,
    double HeaderDetailsLeftPercent,
    double HeaderDetailsTopPercent,
    double HeaderDetailsWidthPercent,
    double HeaderDetailsHeightPercent,
    double HeaderDetailsFontSizePt,
    string HeaderDetailsColor,
    string HeaderDetailsAlignment,
    double BodyTopMarginMm,
    double BodyBottomMarginMm,
    string FooterLocations,
    string CompanyGSTIN,
    string CompanyCIN,
    string? PlaceholderLayoutJson = null,
    string? ShowroomAddressBlock = null,
    string? PreparedByName = null,
    string? ApprovedByName = null)
{
    public static LetterheadRenderSnapshot From(LetterHead? head, string? fallbackCompanyName = null)
    {
        return new LetterheadRenderSnapshot(
            string.IsNullOrWhiteSpace(head?.Name) ? (fallbackCompanyName ?? "Jayalakshmi Silks Private Limited") : head.Name.Trim(),
            head?.TemplateArtworkPath,
            head?.HeaderDetailsLeftPercent ?? 66,
            head?.HeaderDetailsTopPercent ?? 2.2,
            head?.HeaderDetailsWidthPercent ?? 29,
            head?.HeaderDetailsHeightPercent ?? 9.5,
            head?.HeaderDetailsFontSizePt ?? 7.2,
            head?.HeaderDetailsColor ?? "#FFFFFF",
            head?.HeaderDetailsAlignment ?? "right",
            head?.BodyTopMarginMm ?? 43,
            head?.BodyBottomMarginMm ?? 27,
            string.IsNullOrWhiteSpace(head?.FooterLocations) ? "KOCHI | TRIVANDRUM | THRISSUR | CALICUT | MANGALORE" : head.FooterLocations.Trim(),
            string.IsNullOrWhiteSpace(head?.CompanyGSTIN) ? "32AABCJ9829N1Z3" : head.CompanyGSTIN.Trim(),
            string.IsNullOrWhiteSpace(head?.CompanyCIN) ? "U52321KL1994PTC007763" : head.CompanyCIN.Trim(),
            LetterheadPlaceholderLayout.NormalizeJson(head?.PlaceholderLayoutJson));
    }

    public static LetterheadRenderSnapshot FromJson(string? json, LetterHead? current, string? fallbackCompanyName = null)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var saved = JsonSerializer.Deserialize<LetterheadRenderSnapshot>(json);
                if (saved is not null)
                    return saved with { PlaceholderLayoutJson = LetterheadPlaceholderLayout.NormalizeSnapshotJson(saved.PlaceholderLayoutJson) };
            }
            catch (JsonException) { }
        }
        return From(current, fallbackCompanyName);
    }
}
