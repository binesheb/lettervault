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

    [Fact]
    public void Empty_name_segment_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ReferenceNumberService.ToCode(" /- "));
    }
}
