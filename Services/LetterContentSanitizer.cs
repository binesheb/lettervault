using Ganss.Xss;
using HtmlAgilityPack;

namespace LetterVault.Services;

public static class LetterContentSanitizer
{
    private const string StoredImagePrefix = "/Letters/ContentImage/";

    public static string Sanitize(string? html)
    {
        var sanitizer = new HtmlSanitizer();
        var safe = sanitizer.Sanitize(html ?? string.Empty);
        var document = new HtmlDocument();
        document.LoadHtml("<div>" + safe + "</div>");
        var images = document.DocumentNode.SelectNodes("//img");
        if (images is not null)
        {
            foreach (var image in images)
            {
                var source = image.GetAttributeValue("src", string.Empty);
                var fileName = source.StartsWith(StoredImagePrefix, StringComparison.Ordinal)
                    ? source[StoredImagePrefix.Length..] : string.Empty;
                var valid = fileName.Length is >= 10 and <= 80 &&
                    fileName.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '.') &&
                    (fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                     fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
                if (!valid) image.Remove();
            }
        }
        return document.DocumentNode.SelectSingleNode("//div")?.InnerHtml ?? string.Empty;
    }
}
