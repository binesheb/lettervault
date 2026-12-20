using System.Buffers.Binary;

namespace LetterVault.Services;

public static class ContentImageStorage
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxDimension = 8000;
    private const long MaxPixels = 25_000_000;

    public static bool TryValidate(ReadOnlySpan<byte> bytes, out string extension, out string contentType)
    {
        extension = "";
        contentType = "";
        if (bytes.Length is < 24 or > MaxFileBytes) return false;

        if (bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            var width = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16, 4));
            var height = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(20, 4));
            if (!ValidDimensions(width, height)) return false;
            extension = ".png";
            contentType = "image/png";
            return true;
        }

        if (bytes[0] == 0xff && bytes[1] == 0xd8 && TryReadJpegDimensions(bytes, out var jpegWidth, out var jpegHeight)
            && ValidDimensions(jpegWidth, jpegHeight))
        {
            extension = ".jpg";
            contentType = "image/jpeg";
            return true;
        }

        return false;
    }

    public static string GetDirectory(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var root = configuration["LETTERVAULT_STORAGE_PATH"]
            ?? Path.Combine(environment.ContentRootPath, "App_Data", "letters");
        return Path.Combine(Path.GetFullPath(root), "content-images");
    }

    public static bool IsOwnedFileName(string fileName, int userId) =>
        fileName.StartsWith(userId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-", StringComparison.Ordinal)
        && fileName.Length <= 80
        && fileName.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '.')
        && (fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));

    private static bool ValidDimensions(uint width, uint height) =>
        width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension &&
        (long)width * height <= MaxPixels;

    private static bool TryReadJpegDimensions(ReadOnlySpan<byte> bytes, out uint width, out uint height)
    {
        width = height = 0;
        var offset = 2;
        while (offset + 4 <= bytes.Length)
        {
            if (bytes[offset] != 0xff) return false;
            while (offset < bytes.Length && bytes[offset] == 0xff) offset++;
            if (offset >= bytes.Length) return false;
            var marker = bytes[offset++];
            if (marker is 0xd8 or 0xd9 or 0x01 || marker is >= 0xd0 and <= 0xd7) continue;
            if (offset + 2 > bytes.Length) return false;
            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));
            if (length < 2 || offset + length > bytes.Length) return false;
            if (marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf)
            {
                if (length < 7) return false;
                height = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset + 3, 2));
                width = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset + 5, 2));
                return true;
            }
            offset += length;
        }
        return false;
    }
}
