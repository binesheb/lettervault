using Ganss.Xss;
using LetterVault.Services;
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

    [Fact]
    public void ContentImageStorageAcceptsBoundedPngAndRejectsSpoofedFiles()
    {
        var png = new byte[24];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.CopyTo(png, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16, 4), 1200);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20, 4), 800);
        Assert.True(ContentImageStorage.TryValidate(png, out var extension, out var contentType));
        Assert.Equal(".png", extension);
        Assert.Equal("image/png", contentType);
        Assert.False(ContentImageStorage.TryValidate(System.Text.Encoding.UTF8.GetBytes("not an image"), out _, out _));
    }

    [Fact]
    public void ContentImageStorageRejectsOversizedDimensions()
    {
        var png = new byte[24];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.CopyTo(png, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16, 4), 8000);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20, 4), 8000);
        Assert.False(ContentImageStorage.TryValidate(png, out _, out _));
    }

    [Fact]
    public void ContentImageStorageScopesUploaderFileNames()
    {
        Assert.True(ContentImageStorage.IsOwnedFileName("42-0123456789abcdef0123456789abcdef.png", 42));
        Assert.False(ContentImageStorage.IsOwnedFileName("43-0123456789abcdef0123456789abcdef.png", 42));
        Assert.False(ContentImageStorage.IsOwnedFileName("42-../../outside.png", 42));
    }

    [Fact]
    public void SanitizerPreservesOnlyRelativeStoredImageUrls()
    {
        var sanitizer = new HtmlSanitizer();
        var safe = sanitizer.Sanitize("<p><img src='/Letters/ContentImage/42-0123456789abcdef0123456789abcdef.png' alt='Attachment'></p><img src='data:image/png;base64,AAAA'><img src='https://example.com/remote.png'>");
        Assert.Contains("/Letters/ContentImage/42-0123456789abcdef0123456789abcdef.png", safe);
        Assert.DoesNotContain("data:image", safe, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://example.com/remote.png", safe, StringComparison.OrdinalIgnoreCase);
    }
}
