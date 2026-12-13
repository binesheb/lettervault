namespace LetterVault.Services;

public static class OrganizationShortCode
{
    public static string Suggest(string name)
    {
        var words = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var code = words.Length > 1
            ? string.Concat(words.Select(w => char.ToUpperInvariant(w[0])))
            : new string(name.Where(char.IsLetterOrDigit).Take(3).Select(char.ToUpperInvariant).ToArray());
        return new string(code.Where(char.IsLetterOrDigit).Take(12).ToArray());
    }

    public static bool IsValid(string? code) =>
        !string.IsNullOrWhiteSpace(code) && code.Length is >= 2 and <= 12 &&
        code.All(char.IsLetterOrDigit);
}