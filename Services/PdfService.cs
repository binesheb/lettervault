using Ganss.Xss;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LetterVault.Services;

public class PdfService(AppDbContext db, IConfiguration config, IWebHostEnvironment environment)
{
    public async Task<byte[]> GenerateAsync(Letter letter)
    {
        var head = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        var company = config["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd";
        var sanitizer = new HtmlSanitizer();
        string Plain(string html)
        {
            var safeHtml = sanitizer.Sanitize(html ?? "");
            safeHtml = System.Text.RegularExpressions.Regex.Replace(
                safeHtml,
                @"<(br|/p|/div|/li|/h[1-6]|/tr|/blockquote)\\b[^>]*>",
                Environment.NewLine,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            safeHtml = System.Text.RegularExpressions.Regex.Replace(safeHtml, "<[^>]+>", " ");
            var decoded = System.Net.WebUtility.HtmlDecode(safeHtml).Replace("\\u00a0", " ");
            return System.Text.RegularExpressions.Regex.Replace(decoded, @"[ \\t]+", " ")
                .Replace(" \\r\\n", "\\r\\n").Trim();
        }

        var header = Plain(string.IsNullOrWhiteSpace(head?.HeaderHtml) ? company : head.HeaderHtml);
        var footer = Plain(head?.FooterHtml ?? "");
        var body = Plain(letter.ContentHtml);
        var brandingDirectory = config["LETTERVAULT_BRANDING_PATH"]
            ?? Path.Combine(environment.ContentRootPath, "App_Data", "branding");
        var logoPath = Path.Combine(brandingDirectory, "company-logo");
        var logo = File.Exists(logoPath) ? await File.ReadAllBytesAsync(logoPath) : null;

        return Document.Create(root => root.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.MarginHorizontal(2, Unit.Centimetre);
            page.MarginVertical(1.8f, Unit.Centimetre);
            page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

            page.Header().Column(headerColumn =>
            {
                headerColumn.Item().MinHeight(58).Row(row =>
                {
                    if (logo is { Length: > 0 })
                    {
                        row.ConstantItem(105).AlignMiddle().PaddingRight(12)
                            .Image(logo).FitArea();
                        row.RelativeItem().AlignMiddle().Column(text =>
                        {
                            text.Item().Text(company).FontSize(15).Bold();
                            if (!string.IsNullOrWhiteSpace(header) && !header.Equals(company, StringComparison.OrdinalIgnoreCase))
                                text.Item().PaddingTop(3).Text(header).FontSize(9);
                        });
                    }
                    else
                    {
                        row.RelativeItem().AlignMiddle().Column(text =>
                        {
                            text.Item().Text(company).FontSize(15).Bold();
                            if (!string.IsNullOrWhiteSpace(header) && !header.Equals(company, StringComparison.OrdinalIgnoreCase))
                                text.Item().PaddingTop(3).Text(header).FontSize(9);
                        });
                    }
                });
                headerColumn.Item().PaddingTop(7).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            });

            page.Content().PaddingVertical(16).Column(column =>
            {
                column.Spacing(12);
                column.Item().Row(row =>
                {
                    row.RelativeItem().Text($"Ref: {letter.ReferenceNo}").Bold();
                    row.AutoItem().Text(letter.LetterDate.ToString("dd MMMM yyyy"));
                });
                column.Item().PaddingTop(8).Text(letter.Subject).FontSize(12).Bold();
                column.Item().Text(body).FontSize(10).LineHeight(1.45f);
            });

            page.Footer().Column(column =>
            {
                if (!string.IsNullOrWhiteSpace(footer))
                    column.Item().AlignCenter().Text(footer).FontSize(8);
                column.Item().PaddingTop(5).AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        })).GeneratePdf();
    }
}
