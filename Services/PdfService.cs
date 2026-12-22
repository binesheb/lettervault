using Ganss.Xss;
using HtmlAgilityPack;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Drawing;
using QuestPDF.Elements;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;

namespace LetterVault.Services;

public class PdfService(AppDbContext db, IConfiguration config, IWebHostEnvironment environment)
{
    private sealed record TextPart(string Value, bool Bold = false, bool Italic = false, bool Underline = false);
    private static readonly object FontRegistrationLock = new();
    private static bool fontsRegistered;

    public async Task<byte[]> GenerateAsync(Letter letter, string? printedByDisplayName = null)
    {
        RegisterBrandFonts();
        var webRootForFonts = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var bodyFont = File.Exists(Path.Combine(webRootForFonts, "fonts", "Satoshi-Regular.otf")) ? "Satoshi" : "Arial";
        var headingFont = File.Exists(Path.Combine(webRootForFonts, "fonts", "ClashGrotesk-Semibold.ttf")) ? "Clash Grotesk" : "Arial";
        var head = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
        var render = LetterheadRenderSnapshot.FromJson(letter.LetterheadSnapshotJson, head, config["LETTERVAULT_COMPANY_NAME"]);
        var company = render.CompanyName;
        var showroom = await db.Showrooms.AsNoTracking().FirstOrDefaultAsync(x => x.Name == letter.Showroom);
        var showroomName = showroom?.Name ?? letter.Showroom;
        var creator = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == letter.CreatedById);
        var preparedBy = string.IsNullOrWhiteSpace(creator?.DisplayName)
            ? (creator?.Username ?? "Unknown") : creator.DisplayName.Trim();
        var printedBy = string.IsNullOrWhiteSpace(printedByDisplayName) ? null : printedByDisplayName.Trim();
        var approver = letter.DecisionById.HasValue ? await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == letter.DecisionById.Value) : null;

        var headerLines = new[]
        {
            company,
            showroomName,
            showroom?.Address,
            string.Join(", ", new[] { showroom?.State, showroom?.Location }.Where(x => !string.IsNullOrWhiteSpace(x))),
            showroom?.Phone is { Length: > 0 } phone ? "Ph No : " + phone : null,
            showroom?.Email is { Length: > 0 } email ? "E-mail: " + email : null
        }.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();

        var safeBody = LetterContentSanitizer.Sanitize(letter.ContentHtml);
        var bodyDocument = new HtmlDocument();
        bodyDocument.LoadHtml("<div>" + safeBody + "</div>");
        var bodyRoot = bodyDocument.DocumentNode.SelectSingleNode("//div") ?? bodyDocument.DocumentNode;

        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var contentImageRoot = ContentImageStorage.GetDirectory(config, environment);
        var headerPath = Path.Combine(webRoot, "images", "letterhead", "jayalakshmi-header-strip.png");
        var watermarkPath = Path.Combine(webRoot, "images", "letterhead", "jayalakshmi-mnemonic-watermark.png");
        var headerStrip = File.Exists(headerPath) ? await File.ReadAllBytesAsync(headerPath) : null;
        var watermark = File.Exists(watermarkPath) ? await File.ReadAllBytesAsync(watermarkPath) : null;
        var templateArtworkPath = !string.IsNullOrWhiteSpace(render.TemplateArtworkPath)
            ? Path.Combine(config["LETTERVAULT_BRANDING_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "branding"), render.TemplateArtworkPath)
            : null;
        var templateArtwork = templateArtworkPath is not null && File.Exists(templateArtworkPath)
            ? await File.ReadAllBytesAsync(templateArtworkPath) : null;
        var footerLocations = render.FooterLocations;
        var companyGstin = render.CompanyGSTIN;
        var companyCin = render.CompanyCIN;
        LetterheadPlaceholderLayout placeholderLayout;
        try
        {
            placeholderLayout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(
                render.PlaceholderLayoutJson ?? LetterheadPlaceholderLayout.DefaultJson) ?? LetterheadPlaceholderLayout.Default;
        }
        catch (System.Text.Json.JsonException)
        {
            placeholderLayout = LetterheadPlaceholderLayout.Default;
        }
        var placeholderValues = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["letter.reference"] = letter.ReferenceNo ?? "Pending approval",
            ["letter.date"] = letter.LetterDate.ToString("dd MMMM yyyy"),
            ["letter.department"] = letter.Department,
            ["letter.showroom"] = letter.Showroom,
            ["letter.subject"] = letter.Subject,
            ["letter.preparedBy"] = placeholderLayout.HasLabeledAttribution ? LetterheadPlaceholderLayout.Attribution("Prepared by", render.PreparedByName ?? preparedBy) : preparedBy,
            ["letter.approvedBy"] = letter.Status is "Approved" or "Archived" ? LetterheadPlaceholderLayout.Attribution("Approved by", render.ApprovedByName ?? LetterheadPlaceholderLayout.PersonName(approver)) : "",
            ["letter.printedBy"] = placeholderLayout.HasLabeledAttribution ? LetterheadPlaceholderLayout.Attribution("Printed by", printedBy) : printedBy ?? "",
            ["showroom.addressBlock"] = render.ShowroomAddressBlock ?? Showroom.FormatLetterheadAddress(showroom, showroomName),
            ["showroom.name"] = showroomName,
            ["showroom.address"] = showroom?.Address ?? "",
            ["showroom.state"] = string.Join(", ", new[] { showroom?.State, showroom?.Location }.Where(x => !string.IsNullOrWhiteSpace(x))),
            ["showroom.phone"] = showroom?.Phone ?? "",
            ["showroom.email"] = showroom?.Email ?? ""
        };
        var placeholders = placeholderLayout.Elements
            .Where(x => x.Visible && x.Binding != "letter.body" &&
                placeholderValues.TryGetValue(x.Binding, out var value) && !string.IsNullOrWhiteSpace(value))
            .Select(x => (Layout: x, Value: placeholderValues[x.Binding]))
            .ToArray();
        var hasSemanticShowroomDetails = placeholderLayout.Elements.Any(x => x.Binding.StartsWith("showroom.", StringComparison.Ordinal));
        var hasGroupedShowroom = placeholderLayout.Elements.Any(x => x.Binding == "showroom.addressBlock");
        var groupedShowroom = placeholders.FirstOrDefault(x => x.Layout.Binding == "showroom.addressBlock");
        var fallbackHeaderLines = hasGroupedShowroom ? Array.Empty<string?>() : hasSemanticShowroomDetails ? new[] { company } : headerLines;
        var placeholderContentStartMm = placeholderLayout.ResolveContentStartMm(render.BodyTopMarginMm);
        var placeholderContentBottomMm = placeholderLayout.ResolveContentBottomMm(render.BodyBottomMarginMm);
        var flowLayout = placeholderLayout.SchemaVersion >= 2;
        var continuationTopMm = placeholderLayout.ResolveContinuationStartMm(render.BodyTopMarginMm);
        var footerHeightMm = flowLayout ? 26d : 18d;

        return Document.Create(root => root.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.DefaultTextStyle(x => x.FontFamily(bodyFont).FontSize(10).FontColor(Colors.Grey.Darken3));

            if (templateArtwork is { Length: > 0 })
            {
                // The same approved A4 artwork file is used by browser preview and PDF.
                page.Margin(0);
                // Render the master and dynamic showroom block on the full A4 page.
                // A fixed-height page header clips valid placeholder positions when the
                // details block is moved below 40 mm, so use a full-page background layer.
                var leftMm = (float)(210d * render.HeaderDetailsLeftPercent / 100d);
                var topMm = (float)(297d * render.HeaderDetailsTopPercent / 100d);
                var widthMm = (float)(210d * render.HeaderDetailsWidthPercent / 100d);
                var heightMm = (float)(297d * render.HeaderDetailsHeightPercent / 100d);
                var dynamicLines = new[]
                {
                    showroomName,
                    showroom?.Address,
                    string.Join(", ", new[] { showroom?.State, showroom?.Location }.Where(x => !string.IsNullOrWhiteSpace(x))),
                    showroom?.Phone is { Length: > 0 } phone ? "Ph No : " + phone : null,
                    showroom?.Email is { Length: > 0 } email ? "E-mail : " + email : null
                }.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();

                page.Background().Layers(layers =>
                {
                    layers.PrimaryLayer().Image(templateArtwork).FitUnproportionally();
                    if (!hasSemanticShowroomDetails)
                    {
                        layers.Layer()
                            .PaddingLeft(leftMm, Unit.Millimetre)
                            .PaddingTop(topMm, Unit.Millimetre)
                            .Width(widthMm, Unit.Millimetre)
                            .Height(heightMm, Unit.Millimetre)
                            .AlignMiddle()
                            .Column(details =>
                            {
                                details.Spacing(0);
                                foreach (var (line, index) in dynamicLines.Select((value, index) => (value, index)))
                                {
                                    var item = details.Item();
                                    item = render.HeaderDetailsAlignment switch
                                    {
                                        "left" => item.AlignLeft(),
                                        "center" => item.AlignCenter(),
                                        _ => item.AlignRight()
                                    };
                                    var text = item.Text(line!).FontFamily("Clash Grotesk")
                                        .FontSize((float)render.HeaderDetailsFontSizePt)
                                        .FontColor(Color.FromHex(render.HeaderDetailsColor));
                                    if (index == 0) text.Bold();
                                }
                            });
                    }
                    foreach (var placeholder in placeholders)
                    {
                        if (placeholder.Layout.PageScope == "last")
                        {
                            // The page-aware component owns the full-size background layer.
                            // Putting it under Width/Height triggers a zero-size probe in QuestPDF 2024.
                            layers.Layer().Dynamic(new FinalPagePlaceholder(placeholder.Layout, placeholder.Value, bodyFont, placeholderLayout.HasLabeledAttribution));
                            continue;
                        }
                        var item = layers.Layer()
                            .PaddingLeft((float)placeholder.Layout.Xmm, Unit.Millimetre)
                            .PaddingTop((float)placeholder.Layout.Ymm, Unit.Millimetre)
                            .Width((float)placeholder.Layout.WidthMm, Unit.Millimetre)
                            .Height((float)placeholder.Layout.HeightMm, Unit.Millimetre);
                        item = placeholder.Layout.Alignment switch
                        {
                            "left" => item.AlignLeft(),
                            "center" => item.AlignCenter(),
                            _ => item.AlignRight()
                        };
                        RenderScopedPlaceholder(item, placeholder.Layout, placeholder.Value, bodyFont, placeholderLayout.HasLabeledAttribution);
                    }
                });

                if (flowLayout)
                {
                    page.Header().Column(header =>
                    {
                        header.Item().ShowOnce().Height((float)placeholderContentStartMm, Unit.Millimetre);
                        header.Item().SkipOnce().Height((float)continuationTopMm, Unit.Millimetre);
                    });
                }
                page.Content()
                    .PaddingTop(flowLayout ? 0 : (float)placeholderContentStartMm, Unit.Millimetre)
                    .PaddingLeft(20, Unit.Millimetre)
                    .PaddingRight(20, Unit.Millimetre)
                    .PaddingBottom((float)Math.Max(0, placeholderContentBottomMm - footerHeightMm), Unit.Millimetre)
                    .Column(column =>
                    {
                        column.Spacing(flowLayout ? 3 : 8);
                        RenderChildren(column, bodyRoot.ChildNodes, webRoot, contentImageRoot);
                    });
                var pageNumber = page.Footer().Height((float)footerHeightMm, Unit.Millimetre);
                pageNumber = flowLayout ? pageNumber.PaddingRight(20, Unit.Millimetre).PaddingTop(3, Unit.Millimetre).AlignRight()
                    : pageNumber.AlignCenter().PaddingBottom(6, Unit.Millimetre);
                pageNumber.Text(text =>
                    {
                        text.Span("Page ").FontFamily("Satoshi").FontSize(7);
                        text.CurrentPageNumber().FontFamily("Satoshi").FontSize(7);
                        text.Span(" of ").FontFamily("Satoshi").FontSize(7);
                        text.TotalPages().FontFamily("Satoshi").FontSize(7);
                    });
            }
            else
            {
                page.MarginHorizontal(20, Unit.Millimetre);
                var fallbackHeaderHeightMm = headerStrip is { Length: > 0 } ? 37d : Math.Max(9d, (hasGroupedShowroom ? 8 : fallbackHeaderLines.Length) * 4d + 2d);
                page.MarginTop((float)Math.Max(0, placeholderContentStartMm - fallbackHeaderHeightMm), Unit.Millimetre);
                page.MarginBottom((float)placeholderContentBottomMm, Unit.Millimetre);
                page.Background().Layers(layers =>
                {
                    if (watermark is { Length: > 0 })
                        layers.PrimaryLayer().AlignRight().AlignMiddle().PaddingRight(5, Unit.Millimetre)
                            .Width(118, Unit.Millimetre).Image(watermark).FitArea();
                    foreach (var placeholder in placeholders.Where(x =>
                        x.Layout.Binding != "showroom.addressBlock" && (!x.Layout.Binding.StartsWith("showroom.", StringComparison.Ordinal) || headerStrip is not { Length: > 0 } || x.Layout.Ymm >= 34)))
                    {
                        if (placeholder.Layout.PageScope == "last")
                        {
                            // The page-aware component owns the full-size background layer.
                            // Putting it under Width/Height triggers a zero-size probe in QuestPDF 2024.
                            layers.Layer().Dynamic(new FinalPagePlaceholder(placeholder.Layout, placeholder.Value, bodyFont, placeholderLayout.HasLabeledAttribution));
                            continue;
                        }
                        var item = layers.Layer()
                            .PaddingLeft((float)placeholder.Layout.Xmm, Unit.Millimetre)
                            .PaddingTop((float)placeholder.Layout.Ymm, Unit.Millimetre)
                            .Width((float)placeholder.Layout.WidthMm, Unit.Millimetre)
                            .Height((float)placeholder.Layout.HeightMm, Unit.Millimetre);
                        item = placeholder.Layout.Alignment switch
                        {
                            "left" => item.AlignLeft(),
                            "center" => item.AlignCenter(),
                            _ => item.AlignRight()
                        };
                        RenderScopedPlaceholder(item, placeholder.Layout, placeholder.Value, bodyFont, placeholderLayout.HasLabeledAttribution);

                    }
                });

                page.Header().Column(headerColumn =>
                {
                    if (headerStrip is { Length: > 0 })
                    {
                        headerColumn.Item().Height(34, Unit.Millimetre).Layers(layers =>
                        {
                            layers.PrimaryLayer().Image(headerStrip).FitArea();
                            foreach (var placeholder in placeholders.Where(x => x.Layout.Binding.StartsWith("showroom.", StringComparison.Ordinal) && x.Layout.Binding != "showroom.addressBlock" && x.Layout.Ymm < 34))
                            {
                                var item = layers.Layer()
                                    .PaddingLeft((float)placeholder.Layout.Xmm, Unit.Millimetre)
                                    .PaddingTop((float)placeholder.Layout.Ymm, Unit.Millimetre)
                                    .Width((float)placeholder.Layout.WidthMm, Unit.Millimetre)
                                    .Height((float)placeholder.Layout.HeightMm, Unit.Millimetre);
                                item = placeholder.Layout.Alignment switch
                                {
                                    "left" => item.AlignLeft(),
                                    "center" => item.AlignCenter(),
                                    _ => item.AlignRight()
                                };
                                RenderScopedPlaceholder(item, placeholder.Layout, placeholder.Value, bodyFont, placeholderLayout.HasLabeledAttribution);
                            }
                            if (groupedShowroom.Layout is not null)
                            {
                                var group = groupedShowroom.Layout;
                                layers.Layer().AlignRight().PaddingRight(3, Unit.Millimetre).AlignMiddle()
                                    .Width(67, Unit.Millimetre).Height(29, Unit.Millimetre).ScaleToFit()
                                    .Text(groupedShowroom.Value).FontFamily(bodyFont)
                                    .FontSize((float)LetterheadPlaceholderLayout.ResolveFontSizePt(group, groupedShowroom.Value))
                                    .FontColor(Color.FromHex(group.Color));
                            }
                            if (fallbackHeaderLines.Length > 0)
                            layers.Layer().AlignRight().PaddingRight(9, Unit.Millimetre)
                                .AlignMiddle().Width(67, Unit.Millimetre).Column(details =>
                                {
                                    details.Spacing(0);
                                    foreach (var (line, index) in fallbackHeaderLines.Select((value, index) => (value, index)))
                                    {
                                        var item = details.Item().Text(line!).FontFamily("Satoshi").FontSize(index == 0 ? 8.4f : 7.3f)
                                            .FontColor(Colors.White);
                                        if (index == 0) item.Bold();
                                        if (index == 1) item.SemiBold();
                                    }
                                });
                        });
                        headerColumn.Item().PaddingHorizontal(15, Unit.Millimetre)
                            .PaddingTop(2, Unit.Millimetre).LineHorizontal(0.6f).LineColor(Colors.Orange.Lighten2);
                    }
                    else
                    {
                        headerColumn.Item().PaddingBottom(4).Column(details =>
                        {
                            if (groupedShowroom.Layout is not null)
                                details.Item().Text(groupedShowroom.Value).FontFamily(bodyFont).FontSize(7);
                            foreach (var line in fallbackHeaderLines)
                                details.Item().Text(line!).FontFamily("Satoshi").FontSize(9).Bold();
                        });
                        headerColumn.Item().LineHorizontal(0.8f).LineColor(Colors.Orange.Lighten2);
                    }
                });

                page.Content().PaddingTop(7, Unit.Millimetre).Column(column =>
                {
                    column.Spacing(flowLayout ? 3 : 8);
                    RenderChildren(column, bodyRoot.ChildNodes, webRoot, contentImageRoot);
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().AlignCenter().Text(footerLocations)
                        .FontFamily("Clash Grotesk").SemiBold().FontSize(9).FontColor(Colors.Grey.Darken4);
                    footer.Item().PaddingTop(2, Unit.Millimetre).LineHorizontal(0.6f).LineColor(Colors.Orange.Lighten2);
                    footer.Item().PaddingTop(3, Unit.Millimetre).Row(row =>
                    {
                        row.RelativeItem().AlignCenter().Text($"GST No. {companyGstin}")
                            .FontFamily("Satoshi").FontSize(8.5f).FontColor(Colors.Grey.Darken4);
                        row.RelativeItem().AlignCenter().Text($"CIN : {companyCin}")
                            .FontFamily("Satoshi").FontSize(8.5f).FontColor(Colors.Grey.Darken4);
                    });
                    footer.Item().PaddingTop(2, Unit.Millimetre).AlignCenter().Text(text =>
                    {
                        text.Span("Page ").FontFamily("Satoshi").FontSize(7);
                        text.CurrentPageNumber().FontFamily("Satoshi").FontSize(7);
                        text.Span(" of ").FontFamily("Satoshi").FontSize(7);
                        text.TotalPages().FontFamily("Satoshi").FontSize(7);
                    });
                });
            }
        })).GeneratePdf();
    }

    private static void RenderScopedPlaceholder(IContainer container, LetterheadPlaceholder layout, string value, string bodyFont, bool labeled)
    {
        if (layout.PageScope == "first")
            container = container.ShowOnce();
        RenderPlaceholderContent(container, layout, value, bodyFont, labeled);
    }

    private sealed class FinalPagePlaceholder(LetterheadPlaceholder layout, string value, string bodyFont, bool labeled) : IDynamicComponent
    {
        public DynamicComponentComposeResult Compose(DynamicContext context)
        {
            // Equal-size parent geometry on every page avoids changing pagination
            // between the measurement and final rendering passes.
            var content = context.CreateElement(element =>
            {
                if (context.PageNumber != context.TotalPages || context.AvailableSize.Width <= 0 || context.AvailableSize.Height <= 0)
                    return;
                var box = element.PaddingLeft((float)layout.Xmm, Unit.Millimetre)
                    .PaddingTop((float)layout.Ymm, Unit.Millimetre)
                    .Width((float)layout.WidthMm, Unit.Millimetre)
                    .Height((float)layout.HeightMm, Unit.Millimetre);
                box = layout.Alignment switch
                {
                    "right" => box.AlignRight(),
                    "center" => box.AlignCenter(),
                    _ => box.AlignLeft()
                };
                RenderPlaceholderContent(box, layout, value, bodyFont, labeled);
            });
            return new DynamicComponentComposeResult { Content = content, HasMoreContent = false };
        }
    }

    private static void RenderPlaceholderContent(IContainer item, LetterheadPlaceholder layout, string value, string bodyFont, bool labeled)
    {
        if (layout.Overflow == "shrink" && (layout.Binding == "showroom.addressBlock" ||
            (labeled && layout.Binding is ("letter.reference" or "letter.date" or "letter.subject" or "letter.preparedBy" or "letter.approvedBy" or "letter.printedBy"))))
            item = item.ScaleToFit();
        var fontSize = (float)LetterheadPlaceholderLayout.ResolveFontSizePt(layout, value);
        if (layout.Binding == "showroom.addressBlock" && labeled)
        {
            var lines = value.Split('\n', 2);
            item.Text(content =>
            {
                content.DefaultTextStyle(style => style.FontFamily(bodyFont).FontSize(fontSize).FontColor(Color.FromHex(layout.Color)));
                content.Span(lines[0]).Bold();
                if (lines.Length > 1) content.Span("\n" + lines[1]);
            });
        }
        else
        {
            var text = item.Text(value).FontFamily(bodyFont).FontSize(fontSize).FontColor(Color.FromHex(layout.Color));
            if (layout.PageScope != "every")
            {
                if (layout.Alignment == "right") text.AlignRight();
                else if (layout.Alignment == "center") text.AlignCenter();
                else text.AlignLeft();
            }
        }
    }

    private void RegisterBrandFonts()
    {
        if (fontsRegistered) return;
        lock (FontRegistrationLock)
        {
            if (fontsRegistered) return;
            var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
            var regular = Path.Combine(webRoot, "fonts", "Satoshi-Regular.otf");
            var clash = Path.Combine(webRoot, "fonts", "ClashGrotesk-Semibold.ttf");
            if (File.Exists(regular))
            {
                using var stream = File.OpenRead(regular);
                FontManager.RegisterFont(stream);
            }
            if (File.Exists(clash))
            {
                using var stream = File.OpenRead(clash);
                FontManager.RegisterFont(stream);
            }
            fontsRegistered = true;
        }
    }

    private static void RenderChildren(ColumnDescriptor column, HtmlNodeCollection nodes, string webRoot, string contentImageRoot)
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
                var bytes = ResolveImage(node.GetAttributeValue("src", ""), webRoot, contentImageRoot);
                if (bytes is { Length: > 0 }) column.Item().MaxHeight(420).Image(bytes).FitArea();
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
                        var bytes = ResolveImage(image.GetAttributeValue("src", ""), webRoot, contentImageRoot);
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
            if (node.HasChildNodes) RenderChildren(column, node.ChildNodes, webRoot, contentImageRoot);
        }
    }

    private static byte[]? ResolveImage(string source, string webRoot, string contentImageRoot)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        try
        {
            const string imageRoute = "/Letters/ContentImage/";
            if (source.StartsWith(imageRoute, StringComparison.Ordinal))
            {
                var fileName = source[imageRoute.Length..];
                if (fileName.Length is < 10 or > 80 ||
                    fileName.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '.') ||
                    !(fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)))
                    return null;
                var storedPath = Path.GetFullPath(Path.Combine(contentImageRoot, fileName));
                var root = Path.GetFullPath(contentImageRoot);
                if (!storedPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(storedPath))
                    return null;
                var bytes = File.ReadAllBytes(storedPath);
                return ContentImageStorage.TryValidate(bytes, out _, out _) ? bytes : null;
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
        if (headerRows.Count == 0 && parsedRows.Count > 1) headerRows.Add(parsedRows[0]);
        var bodyRows = parsedRows.Skip(headerRows.Count).ToList();
        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns => { for (var i = 0; i < count; i++) columns.RelativeColumn(); });
            if (headerRows.Count > 0)
                table.Header(header => { foreach (var row in headerRows) RenderTableHeaderRow(header, row, count); });
            foreach (var row in bodyRows) RenderTableRow(table, row, false, count);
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
                    AddParts(t, GetTextParts(cell).Select(p => p with { Bold = true })));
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
