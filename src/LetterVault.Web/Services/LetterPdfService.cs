using AngleSharp;
using LetterVault.Web.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
namespace LetterVault.Web.Services;
public sealed class LetterPdfService
{
    public async Task<byte[]> GenerateAsync(Letter letter, LetterHead? head, CancellationToken ct = default)
    {
        var context = BrowsingContext.New(Configuration.Default);
        var parsed = await context.OpenAsync(req => req.Content(letter.ContentHtml), ct);
        var paragraphs = (parsed.Body?.TextContent ?? "").Trim().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4); page.MarginHorizontal(48); page.MarginTop(28); page.MarginBottom(32);
            page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));
            page.Header().Column(h =>
            {
                h.Item().AlignCenter().Text(head?.CompanyName ?? "Jayalakshmi Silks Pvt Ltd").FontSize(17).Bold().FontColor(Colors.Blue.Darken3);
                if (!string.IsNullOrWhiteSpace(head?.Address)) h.Item().AlignCenter().Text(head.Address).FontSize(8);
                if (!string.IsNullOrWhiteSpace(head?.ContactInformation)) h.Item().AlignCenter().Text(head.ContactInformation).FontSize(8);
                h.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Darken2);
            });
            page.Content().PaddingTop(18).Column(c =>
            {
                c.Spacing(9);
                c.Item().Row(r => { r.RelativeItem().Text("Ref: " + letter.ReferenceNo).Bold(); r.AutoItem().Text(letter.LetterDate.ToString("dd MMMM yyyy")); });
                c.Item().Text("Subject: " + letter.Subject).Bold().FontSize(11);
                c.Item().PaddingTop(8).Text(t => { foreach (var p in paragraphs) t.Line(p); });
            });
            page.Footer().Column(f =>
            {
                if (!string.IsNullOrWhiteSpace(head?.FooterText)) f.Item().AlignCenter().Text(head.FooterText).FontSize(8).FontColor(Colors.Grey.Darken1);
                f.Item().PaddingTop(4).AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); }).FontSize(8);
            });
        })).GeneratePdf();
    }
}
