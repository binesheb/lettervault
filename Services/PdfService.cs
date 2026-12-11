using Ganss.Xss;
using HtmlAgilityPack;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;

namespace LetterVault.Services;

public class PdfService(AppDbContext db, IConfiguration config, IWebHostEnvironment environment)
{
    private sealed record TextPart(string Value, bool Bold = false, bool Italic = false, bool Underline = false);

    public async Task<byte[]> GenerateAsync(Letter letter)
    {
        var head = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        var company = config["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd";
        var sanitizer = new HtmlSanitizer();
        var safeBody = sanitizer.Sanitize(letter.ContentHtml ?? "");
        var bodyDocument = new HtmlDocument();
        bodyDocument.LoadHtml("<div>" + safeBody + "</div>");
        var bodyRoot = bodyDocument.DocumentNode.SelectSingleNode("//div") ?? bodyDocument.DocumentNode;

        string Plain(string html)
        {
            var safe = sanitizer.Sanitize(html ?? "");
            safe = Regex.Replace(safe, @"<(br|/p|/div|/li|h[1-6]|/tr|/blockquote)\b[^>]*>", Environment.NewLine,
                RegexOptions.IgnoreCase);
            safe = Regex.Replace(safe, "<[^>]+>", " ");
            return Regex.Replace(WebUtility.HtmlDecode(safe).Replace("\u00a0", " "), @"[ \t]+", " ")
                .Replace(" \r\n", "\r\n").Trim();
        }

        var header = Plain(string.IsNullOrWhiteSpace(head?.HeaderHtml) ? company : head.HeaderHtml);
        var footer = Plain(head?.FooterHtml ?? "");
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
                        row.ConstantItem(105).AlignMiddle().PaddingRight(12).Image(logo).FitArea();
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
                column.Spacing(8);
                column.Item().Row(row =>
                {
                    row.RelativeItem().Text($"Ref: {letter.ReferenceNo}").Bold();
                    row.AutoItem().Text(letter.LetterDate.ToString("dd MMMM yyyy"));
                });
                column.Item().PaddingTop(8).Text(letter.Subject).FontSize(12).Bold();
                RenderChildren(column, bodyRoot.ChildNodes);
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

    private static void RenderChildren(ColumnDescriptor column, HtmlNodeCollection nodes)
    {
        foreach (var node in nodes)
        {
            if (node.NodeType == HtmlNodeType.Text && string.IsNullOrWhiteSpace(node.InnerText))
                continue;
            if (node.Name.Equals("table", StringComparison.OrdinalIgnoreCase))
            {
                RenderTable(column, node);
                continue;
            }
            if (node.Name is "ul" or "ol")
            {
                var index = 0;
                foreach (var item in node.ChildNodes.Where(x => x.Name == "li"))
                {
                    index++;
                    var prefix = node.Name == "ol" ? index + ". " : "• ";
                    var parts = new List<TextPart> { new(prefix) };
                    parts.AddRange(GetTextParts(item));
                    column.Item().PaddingLeft(8).Text(t => AddParts(t, parts));
                }
                continue;
            }
            if (node.Name is "p" or "div" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "blockquote" or "pre")
            {
                var parts = GetTextParts(node);
                if (parts.Count == 0) continue;
                var item = column.Item();
                if (node.Name.StartsWith("h", StringComparison.OrdinalIgnoreCase) && node.Name.Length == 2)
                    item.Text(t => AddParts(t, parts.Select(p => p with { Bold = true })));
                else if (node.Name == "blockquote")
                    item.PaddingLeft(12).Text(t => AddParts(t, parts.Select(p => p with { Italic = true })));
                else
                    item.Text(t => AddParts(t, parts));
                continue;
            }
            if (node.NodeType == HtmlNodeType.Text)
            {
                var value = WebUtility.HtmlDecode(node.InnerText).Trim();
                if (!string.IsNullOrWhiteSpace(value)) column.Item().Text(value);
                continue;
            }
            if (node.HasChildNodes)
                RenderChildren(column, node.ChildNodes);
        }
    }

    private static void RenderTable(ColumnDescriptor column, HtmlNode tableNode)
    {
        var rows = tableNode.SelectNodes(".//tr")?.ToList();
        if (rows is null || rows.Count == 0) return;
        var parsedRows = rows.Select(row => row.SelectNodes("./th|./td")?.ToList() ?? new List<HtmlNode>())
            .Where(row => row.Count > 0).ToList();
        if (parsedRows.Count == 0) return;
        var count = Math.Max(1, parsedRows.Max(row => row.Sum(cell =>
            Math.Max(1, int.TryParse(cell.GetAttributeValue("colspan", "1"), out var span) ? span : 1))));

        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                for (var i = 0; i < count; i++) columns.RelativeColumn();
            });
            foreach (var (cells, rowIndex) in parsedRows.Select((cells, index) => (cells, index)))
            {
                foreach (var cell in cells)
                {
                    var isHeader = rowIndex == 0 || cell.Name.Equals("th", StringComparison.OrdinalIgnoreCase);
                    var span = Math.Max(1, int.TryParse(cell.GetAttributeValue("colspan", "1"), out var parsedSpan) ? parsedSpan : 1);
                    table.Cell().ColumnSpan((uint)span).Element(container =>
                    {
                        var styled = container.Border(0.5f).BorderColor(Colors.Grey.Darken1).Padding(4);
                        if (isHeader) styled = styled.Background(Colors.Grey.Lighten3);
                        return styled;
                    }).Text(t =>
                    {
                        var parts = GetTextParts(cell);
                        if (isHeader) parts = parts.Select(p => p with { Bold = true }).ToList();
                        AddParts(t, parts);
                    });
                }
                for (var i = cells.Count; i < count; i++)
                    table.Cell().Border(0.5f).BorderColor(Colors.Grey.Darken1).Padding(4).Text("");
            }
        });
    }

    private static List<TextPart> GetTextParts(HtmlNode node)
    {
        var result = new List<TextPart>();
        void Visit(HtmlNode current, bool bold, bool italic, bool underline)
        {
            if (current.NodeType == HtmlNodeType.Text)
            {
                var value = WebUtility.HtmlDecode(current.InnerText).Replace("\u00a0", " ");
                if (value.Length > 0) result.Add(new TextPart(value, bold, italic, underline));
                return;
            }
            var name = current.Name.ToLowerInvariant();
            var nextBold = bold || name is "b" or "strong";
            var nextItalic = italic || name is "i" or "em";
            var nextUnderline = underline || name == "u";
            if (name == "br") { result.Add(new TextPart("\n", bold, italic, underline)); return; }
            foreach (var child in current.ChildNodes) Visit(child, nextBold, nextItalic, nextUnderline);
            if (name is "p" or "div" or "li") result.Add(new TextPart("\n", bold, italic, underline));
        }
        Visit(node, false, false, false);
        while (result.Count > 0 && string.IsNullOrWhiteSpace(result[^1].Value)) result.RemoveAt(result.Count - 1);
        return result;
    }

    private static void AddParts(TextDescriptor text, IEnumerable<TextPart> parts)
    {
        foreach (var part in parts)
        {
            var span = text.Span(part.Value);
            if (part.Bold) span.Bold();
            if (part.Italic) span.Italic();
            if (part.Underline) span.Underline();
        }
    }
}
