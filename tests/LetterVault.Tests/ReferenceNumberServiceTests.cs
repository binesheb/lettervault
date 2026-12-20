using LetterVault.Services;
using Xunit;

namespace LetterVault.Tests;

public class ReferenceNumberServiceTests
{
    [Theory]
    [InlineData(2026, 4, 1, 2026)]
    [InlineData(2026, 3, 31, 2025)]
    [InlineData(2027, 1, 1, 2026)]
    [InlineData(2027, 12, 31, 2027)]
    public void Financial_year_starts_on_first_of_April(int year, int month, int day, int expectedStart)
    {
        var date = new DateTime(year, month, day);
        Assert.Equal(expectedStart, ReferenceNumberService.GetFinancialYearStart(date));
    }

    [Fact]
    public void Scope_key_is_independent_for_each_showroom_and_department_pair()
    {
        var palarivattomHr = ReferenceNumberService.BuildScopeKey("Palarivattom", "Human Resources");
        var palarivattomAccounts = ReferenceNumberService.BuildScopeKey("Palarivattom", "Accounts");
        var thrissurHr = ReferenceNumberService.BuildScopeKey("Thrissur", "Human Resources");

        Assert.NotEqual(palarivattomHr, palarivattomAccounts);
        Assert.NotEqual(palarivattomHr, thrissurHr);
        Assert.Equal(palarivattomHr, ReferenceNumberService.BuildScopeKey(" PALARIVATTOM ", "human-resources"));
    }

    [Fact]
    public void Name_segments_are_uppercase_and_strip_spaces_and_punctuation()
    {
        Assert.Equal("HUMANRESOURCES", ReferenceNumberService.ToCode("Human Resources"));
        Assert.Equal("PALARIVATTOM", ReferenceNumberService.ToCode("Palarivattom"));
    }

    [Fact]
    public void Reference_uses_JSPL_prefix_financial_year_and_six_digit_sequence()
    {
        Assert.Equal("JSPL/PALARIVATTOM/HUMANRESOURCES/2026-27/000001",
            ReferenceNumberService.FormatReference("Palarivattom", "Human Resources", 2026, 1));
        Assert.Equal("JSPL/TSR/ACCOUNTS/2026-27/000042",
            ReferenceNumberService.FormatReference("TSR", "Accounts", 2026, 42));
    }

    [Fact]
    public void Sequence_above_six_digits_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ReferenceNumberService.FormatReference("TSR", "Accounts", 2026, 1000000));
    }

    [Theory]
    [InlineData("Human Resources", "HR")]
    [InlineData("Accounts", "ACC")]
    [InlineData("Palarivattom", "PAL")]
    public void Shortcode_suggestion_uses_initials_or_first_three_letters(string name, string expected)
    {
        Assert.Equal(expected, OrganizationShortCode.Suggest(name));
    }

    [Fact]
    public void Configured_shortcodes_form_independent_sequence_scopes()
    {
        var showroomCode = OrganizationShortCode.Suggest("Palarivattom");
        var departmentCode = OrganizationShortCode.Suggest("Human Resources");
        Assert.Equal("PAL|HR", ReferenceNumberService.BuildScopeKeyFromCodes(showroomCode, departmentCode));
        Assert.NotEqual("PAL|HR", ReferenceNumberService.BuildScopeKeyFromCodes("THR", "HR"));
        Assert.NotEqual("PAL|HR", ReferenceNumberService.BuildScopeKeyFromCodes("PAL", "ACC"));
    }

    [Theory]
    [InlineData("HR", true)]
    [InlineData("A1", true)]
    [InlineData("Human Resources", false)]
    [InlineData("H", false)]
    [InlineData("ABCDEFGHIJKLM", false)]
    [InlineData("", false)]
    public void Shortcode_validation_accepts_only_two_to_twelve_alphanumeric_characters(string code, bool expected)
    {
        Assert.Equal(expected, OrganizationShortCode.IsValid(code));
    }

    [Fact]
    public void Default_company_reference_template_formats_expected_reference()
    {
        Assert.True(ReferenceNumberService.IsValidFormat("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}"));
        Assert.Equal("JSPL/PALARIVATTOM/HUMANRESOURCES/2026-27/000001",
            ReferenceNumberService.FormatConfiguredReference(
                "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}", "JSPL",
                "Palarivattom", "Human Resources", "2026-27", 1, 6));
    }

    [Fact]
    public void Superadmin_custom_template_can_change_prefix_and_sequence_width()
    {
        Assert.Equal("JLS/PLV/HR/2026-27/00042",
            ReferenceNumberService.FormatConfiguredReference(
                "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}", "JLS",
                "PLV", "HR", "2026-27", 42, 5));
    }

    [Theory]
    [InlineData("{PREFIX}/{SHOWROOM}/{YEAR}/{SEQ}")]
    [InlineData("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}")]
    [InlineData("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}/{UNKNOWN}")]
    [InlineData("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}/{SEQ}")]
    [InlineData("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{YEAR}/{SEQ}")]
    [InlineData("")]
    public void Invalid_reference_templates_are_rejected(string format)
    {
        Assert.False(ReferenceNumberService.IsValidFormat(format));
        Assert.Throws<InvalidOperationException>(() =>
            ReferenceNumberService.FormatConfiguredReference(format, "JSPL", "PAL", "HR", "2026-27", 1, 6));
    }

    [Theory]
    [InlineData("JSPL", true)]
    [InlineData("JLS_1", true)]
    [InlineData("A-B", true)]
    [InlineData("", false)]
    [InlineData("JSPL/HR", false)]
    [InlineData("JSPL{SEQ}", false)]
    [InlineData("JSPL\n", false)]
    public void Reference_prefix_allows_only_safe_identifier_characters(string prefix, bool expected)
    {
        Assert.Equal(expected, ReferenceNumberService.IsValidPrefix(prefix));
    }

    [Fact]
    public void Reference_format_rejects_control_characters()
    {
        Assert.False(ReferenceNumberService.IsValidFormat("{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}\n"));
        Assert.Throws<InvalidOperationException>(() =>
            ReferenceNumberService.FormatConfiguredReference(
                "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}", "JSPL/INJECT",
                "PAL", "HR", "2026-27", 1, 6));
    }

    [Fact]
    public void Empty_name_segment_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ReferenceNumberService.ToCode(" /- "));
    }
}
