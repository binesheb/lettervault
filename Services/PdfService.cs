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

    public async Task<byte[]> GenerateAsync(Letter letter, string? printedByDisplayName = null)
    {
        var head = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        var company = string.IsNullOrWhiteSpace(head?.Name) ? (config["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd") : head.Name;
        var showroom = await db.Showrooms.AsNoTracking().FirstOrDefaultAsync(x => x.Name == letter.Showroom);
        var showroomTitle = showroom?.Name ?? letter.Showroom;
        var creator = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == letter.CreatedById);
        var preparedBy = string.IsNullOrWhiteSpace(creator?.DisplayName) ? (creator?.Username ?? "Unknown") : creator.DisplayName.Trim();
        var printedBy = string.IsNullOrWhiteSpace(printedByDisplayName) ? null : printedByDisplayName.Trim();
        var showroomDetails = showroom is null ? "" : string.Join(" | ", new[] { showroom.Address, showroom.State, string.IsNullOrWhiteSpace(showroom.GSTIN) ? null : "GSTIN: " + showroom.GSTIN, string.IsNullOrWhiteSpace(showroom.Phone) ? null : "Phone: " + showroom.Phone }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedSchemes.Add("data");
        var safeBody = sanitizer.Sanitize(letter.ContentHtml ?? "");
        var bodyDocument = new HtmlDocument();
        bodyDocument.LoadHtml("<div>" + safeBody + "</div>");
        var bodyRoot = bodyDocument.DocumentNode.SelectSingleNode("//div") ?? bodyDocument.DocumentNode;

        string Plain(string html)
        {
            var safe = sanitizer.Sanitize(html ?? "");
            safe = Regex.Replace(safe, @"</(br|p|div|li|h[1-6]|tr|blockquote|ul|ol)>", Environment.NewLine,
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
                            if (!string.IsNullOrWhiteSpace(showroomTitle)) text.Item().PaddingTop(2).Text(showroomTitle).FontSize(10).Bold();
                            if (!string.IsNullOrWhiteSpace(showroomDetails)) text.Item().Text(showroomDetails).FontSize(8);
                            if (!string.IsNullOrWhiteSpace(header) && !header.Equals(company, StringComparison.OrdinalIgnoreCase))
                                text.Item().PaddingTop(3).Text(header).FontSize(9);
                        });
                    }
                    else
                    {
                        row.RelativeItem().AlignMiddle().Column(text =>
                        {
                            text.Item().Text(company).FontSize(15).Bold();
                            if (!string.IsNullOrWhiteSpace(showroomTitle)) text.Item().PaddingTop(2).Text(showroomTitle).FontSize(10).Bold();
                            if (!string.IsNullOrWhiteSpace(showroomDetails)) text.Item().Text(showroomDetails).FontSize(8);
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
                RenderChildren(column, bodyRoot.ChildNodes, environment.WebRootPath);
            });

            page.Footer().Column(column =>
            {
                column.Item().PaddingTop(14).Row(row =>
                {
                    row.RelativeItem().Text($"Prepared by : {preparedBy}").FontSize(9).Bold();
                    if (!string.IsNullOrWhiteSpace(printedBy))
                        row.RelativeItem().AlignRight().Text($"Printed by : {printedBy}").FontSize(9).Bold();
                });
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

    private static void RenderChildren(ColumnDescriptor column, HtmlNodeCollection nodes, string webRoot)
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
            if (node.Name.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                var bytes = ResolveImage(node.GetAttributeValue("src", ""), webRoot);
                if (bytes is { Length: > 0 })
                    column.Item().MaxHeight(420).Image(bytes).FitArea();
                continue;
            }
            if (node.Name is "ul" or "ol")
            {
                var index = int.TryParse(node.GetAttributeValue("start", "1"), out var start) ? start : 1;
                foreach (var item in node.ChildNodes.Where(x => x.Name == "li"))
                {
                    var prefix = node.Name == "ol" ? index + ". " : "• ";
                    index++;
                    var parts = new List<TextPart> { new(prefix) };
                    parts.AddRange(GetTextParts(item));
                    column.Item().PaddingLeft(8).Text(t => AddParts(t, parts));
                }
                continue;
            }
            if (node.Name is "p" or "div" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "blockquote" or "pre")
            {
                var parts = GetTextParts(node);
                if (parts.Count > 0)
                {
                    var item = column.Item();
                    if (node.Name.StartsWith("h", StringComparison.OrdinalIgnoreCase) && node.Name.Length == 2)
                        item.Text(t => AddParts(t, parts.Select(p => p with { Bold = true })));
                    else if (node.Name == "blockquote")
                        item.PaddingLeft(12).Text(t => AddParts(t, parts.Select(p => p with { Italic = true })));
                    else
                        item.Text(t => AddParts(t, parts));
                }
                var images = node.SelectNodes(".//img");
                if (images is not null)
                    foreach (var image in images)
                    {
                        var bytes = ResolveImage(image.GetAttributeValue("src", ""), webRoot);
                        if (bytes is { Length: > 0 }) column.Item().MaxHeight(420).Image(bytes).FitArea();
                    }
                continue;
            }
            if (node.NodeType == HtmlNodeType.Text)
            {
                var value = WebUtility.HtmlDecode(node.InnerText).Trim();
                if (!string.IsNullOrWhiteSpace(value)) column.Item().Text(value);
                continue;
            }
            if (node.HasChildNodes)
                RenderChildren(column, node.ChildNodes, webRoot);
        }
    }

    private static byte[]? ResolveImage(string source, string webRoot)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        try
        {
            if (source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            {
                var comma = source.IndexOf(',');
                if (comma < 0 || !source[..comma].Contains(";base64", StringComparison.OrdinalIgnoreCase)) return null;
                return Convert.FromBase64String(source[(comma + 1)..]);
            }
            if (source.StartsWith('/') && !source.StartsWith("//"))
            {
                var relative = source.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                var root = Path.GetFullPath(webRoot);
                var path = Path.GetFullPath(Path.Combine(root, relative));
                if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return null;
                if (File.Exists(path)) return File.ReadAllBytes(path);
            }
        }
        catch { return null; }
        return null;
    }

    private static void RenderTable(ColumnDescriptor column, HtmlNode tableNode)
    {
        var rows = tableNode.SelectNodes(".//tr")?.ToList();
        if (rows is null || rows.Count == 0) return;
        var parsedRows = rows.Select(row => row.SelectNodes("./th|./td")?.ToList() ?? new List<HtmlNode>())
            .Where(row => row.Count > 0).ToList();
        if (parsedRows.Count == 0) return;
        var count = Math.Max(1, parsedRows.Max(row => row.Sum(CellSpan)));
        var headerRows = parsedRows.TakeWhile((row, index) => index == 0 &&
            (row.Any(cell => cell.Name.Equals("th", StringComparison.OrdinalIgnoreCase)) ||
             row.All(cell => cell.Name.Equals("td", StringComparison.OrdinalIgnoreCase)))).ToList();
        // Word tables commonly use the first row as column labels even when Word exported td elements.
        if (headerRows.Count == 0 && parsedRows.Count > 1) headerRows.Add(parsedRows[0]);
        var bodyRows = parsedRows.Skip(headerRows.Count).ToList();

        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                for (var i = 0; i < count; i++) columns.RelativeColumn();
            });
            if (headerRows.Count > 0)
                table.Header(header =>
                {
                    foreach (var row in headerRows)
                        RenderTableHeaderRow(header, row, count);
                });
            foreach (var row in bodyRows)
                RenderTableRow(table, row, false, count);
        });
    }

    private static int CellSpan(HtmlNode cell) =>
        Math.Max(1, int.TryParse(cell.GetAttributeValue("colspan", "1"), out var span) ? span : 1);

    private static void RenderTableHeaderRow(TableCellDescriptor header, List<HtmlNode> cells, int columnCount)
    {
        var occupied = 0;
        foreach (var cell in cells)
        {
            var span = CellSpan(cell);
            occupied += span;
            header.Cell().ColumnSpan((uint)span).Element(container =>
                container.Border(0.5f).BorderColor(Colors.Grey.Darken1)
                    .Background(Colors.Grey.Lighten3).Padding(4)).Text(t =>
            {
                AddParts(t, GetTextParts(cell).Select(p => p with { Bold = true }));
            });
        }
        for (var i = occupied; i < columnCount; i++)
            header.Cell().Border(0.5f).BorderColor(Colors.Grey.Darken1).Background(Colors.Grey.Lighten3).Padding(4).Text("");
    }

    private static void RenderTableRow(TableDescriptor table, List<HtmlNode> cells, bool isHeader, int columnCount)
    {
        var occupied = 0;
        foreach (var cell in cells)
        {
            var span = CellSpan(cell);
            occupied += span;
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
        // The table descriptor validates row cell counts from the declared column grid.
        // Missing cells are represented explicitly so irregular Word rows remain aligned.
        for (var i = occupied; i < columnCount; i++)
            table.Cell().Border(0.5f).BorderColor(Colors.Grey.Darken1).Padding(4).Text("");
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
            var style = current.GetAttributeValue("style", "");
            var nextBold = bold || name is "b" or "strong" || Regex.IsMatch(style, @"font-weight\s*:\s*(bold|[6-9]00)", RegexOptions.IgnoreCase);
            var nextItalic = italic || name is "i" or "em" || Regex.IsMatch(style, @"font-style\s*:\s*italic", RegexOptions.IgnoreCase);
            var nextUnderline = underline || name == "u" || Regex.IsMatch(style, @"text-decoration[^;]*underline", RegexOptions.IgnoreCase);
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
