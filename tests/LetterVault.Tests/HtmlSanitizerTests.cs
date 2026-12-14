using Ganss.Xss;
using Xunit;

namespace LetterVault.Tests;

public class HtmlSanitizerTests
{
    [Fact]
    public void RemovesScriptElementsAndEventHandlers()
    {
        var sanitizer = new HtmlSanitizer();
        const string hostile = "<p onclick=\"alert(1)\">Safe text</p><script>window.compromised=true</script>";

        var sanitized = sanitizer.Sanitize(hostile);

        Assert.Contains("Safe text", sanitized);
        Assert.DoesNotContain("<script", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("window.compromised", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RemovesJavascriptUrlsButPreservesSafeLinks()
    {
        var sanitizer = new HtmlSanitizer();
        const string hostile = "<a href=\"javascript:alert(1)\">Unsafe</a><a href=\"https://example.com\">Safe</a>";

        var sanitized = sanitizer.Sanitize(hostile);

        Assert.DoesNotContain("javascript:", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Safe", sanitized);
        Assert.Contains("https://example.com", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PreservesSupportedBasicFormatting()
    {
        var sanitizer = new HtmlSanitizer();

        var sanitized = sanitizer.Sanitize("<p><strong>Important</strong> <em>note</em></p>");

        Assert.Contains("<strong>Important</strong>", sanitized);
        Assert.Contains("<em>note</em>", sanitized);
    }
}
