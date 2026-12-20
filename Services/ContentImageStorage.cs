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

        if (bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            TryValidatePng(bytes, out var pngWidth, out var pngHeight) && ValidDimensions(pngWidth, pngHeight))
        {
            extension = ".png";
            contentType = "image/png";
            return true;
        }

        if (bytes[0] == 0xff && bytes[1] == 0xd8 &&
            TryReadJpegDimensions(bytes, out var jpegWidth, out var jpegHeight) && ValidDimensions(jpegWidth, jpegHeight))
        {
            extension = ".jpg";
            contentType = "image/jpeg";
            return true;
        }

        return false;
    }

    private static bool TryValidatePng(ReadOnlySpan<byte> bytes, out uint width, out uint height)
    {
        width = height = 0;
        var offset = 8;
        var sawHeader = false;
        var sawData = false;
        var sawEnd = false;
        while (offset + 12 <= bytes.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset, 4));
            if (length > MaxFileBytes || offset + 12L + length > bytes.Length) return false;
            var type = bytes.Slice(offset + 4, 4);
            var data = bytes.Slice(offset + 8, (int)length);
            var storedCrc = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(offset + 8 + (int)length, 4));
            if (Crc32(bytes.Slice(offset + 4, 4 + (int)length)) != storedCrc) return false;

            if (!sawHeader)
            {
                if (!type.SequenceEqual("IHDR"u8) || length != 13) return false;
                width = BinaryPrimitives.ReadUInt32BigEndian(data[..4]);
                height = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4, 4));
                sawHeader = true;
            }
            else if (type.SequenceEqual("IDAT"u8)) sawData = true;
            else if (type.SequenceEqual("IEND"u8))
            {
                if (length != 0 || offset + 12 != bytes.Length) return false;
                sawEnd = true;
                break;
            }
            offset += 12 + (int)length;
        }
        return sawHeader && sawData && sawEnd;
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xffffffffu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1;
        }
        return ~crc;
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
        var sawStartOfFrame = false;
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
                sawStartOfFrame = true;
            }
            if (marker == 0xda)
                return sawStartOfFrame && bytes.Length >= 2 && bytes[^2] == 0xff && bytes[^1] == 0xd9;
            offset += length;
        }
        return false;
    }
}
