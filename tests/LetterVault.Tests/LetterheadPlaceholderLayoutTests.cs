using System.Text.Json;
using LetterVault.Models;
using Xunit;

namespace LetterVault.Tests;

public class LetterheadPlaceholderLayoutTests
{
    [Fact]
    public void DefaultLayoutContainsEverySupportedVariableField()
    {
        var bindings = LetterheadPlaceholderLayout.Default.Elements.Select(x => x.Binding).ToHashSet(StringComparer.Ordinal);
        var required = new[]
        {
            "letter.reference", "letter.date", "letter.department", "letter.showroom",
            "letter.subject", "letter.preparedBy", "letter.approvedBy", "letter.printedBy",
            "showroom.addressBlock"
        };

        Assert.All(required, binding => Assert.Contains(binding, bindings));
        Assert.Single(bindings.Where(x => x.StartsWith("showroom.", StringComparison.Ordinal)));
    }

    [Fact]
    public void DefaultLayoutUsesUniqueSupportedA4CoordinatesAndRepeatsAcrossPages()
    {
        var layout = LetterheadPlaceholderLayout.Default;
        Assert.Equal(LetterheadPlaceholderLayout.CurrentSchemaVersion, layout.SchemaVersion);
        Assert.NotEmpty(layout.Elements);
        Assert.Equal(layout.Elements.Count, layout.Elements.Select(x => x.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.All(layout.Elements, item =>
        {
            Assert.Contains(item.PageScope, new[] { "first", "every", "last" });
            Assert.True(item.Xmm >= 0 && item.Ymm >= 0);
            Assert.True(item.WidthMm > 0 && item.HeightMm > 0);
            Assert.True(item.Xmm + item.WidthMm <= 210);
            Assert.True(item.Ymm + item.HeightMm <= 297);
        });
    }

    [Fact]
    public void EmptyOrInvalidStoredLayoutNormalisesToDefaults()
    {
        Assert.Equal(LetterheadPlaceholderLayout.DefaultJson, LetterheadPlaceholderLayout.NormalizeJson(null));
        Assert.Equal(LetterheadPlaceholderLayout.DefaultJson, LetterheadPlaceholderLayout.NormalizeJson("{invalid"));
        Assert.Equal(LetterheadPlaceholderLayout.DefaultJson,
            LetterheadPlaceholderLayout.NormalizeJson("{\"SchemaVersion\":1,\"Elements\":[]}"));
    }

    [Fact]
    public void DefaultLayoutPassesTheSameServerSideValidationRules()
    {
        Assert.True(LetterheadPlaceholderLayout.IsValid(LetterheadPlaceholderLayout.Default));
    }

    [Fact]
    public void InvalidBindingOrOutOfPageGeometryIsRejected()
    {
        var valid = LetterheadPlaceholderLayout.Default;
        var invalid = valid with
        {
            Elements = valid.Elements.Select((item, index) => index == 0
                ? item with { Binding = "letter.unknown" }
                : item).ToArray()
        };

        Assert.False(LetterheadPlaceholderLayout.IsValid(invalid));
    }

    [Fact]
    public void LayoutJsonRoundTripsAllElementGeometry()
    {
        var original = LetterheadPlaceholderLayout.Default;
        var restored = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.DefaultJson);

        Assert.NotNull(restored);
        Assert.Equal(original.SchemaVersion, restored!.SchemaVersion);
        Assert.Equal(original.Elements, restored.Elements);
    }

    [Fact]
    public void ContentStartsBelowTheLowestVisibleFixedPlaceholder()
    {
        var layout = LetterheadPlaceholderLayout.Default;
        var lowest = layout.Elements.Where(x => x.Visible && x.Binding is not ("letter.preparedBy" or "letter.approvedBy" or "letter.printedBy")).Max(x => x.Ymm + x.HeightMm);

        Assert.Equal(lowest + 4, layout.ResolveContentStartMm(43));
        Assert.Equal(120, layout.ResolveContentStartMm(120));
    }

    [Fact]
    public void SignaturePlaceholderCannotOverlapTheReservedFooter()
    {
        var source = LetterheadPlaceholderLayout.Default;
        var invalid = source with
        {
            Elements = source.Elements.Select(x => x.Binding == "letter.preparedBy"
                ? x with { Ymm = 270, HeightMm = 20 }
                : x).ToArray()
        };

        Assert.False(LetterheadPlaceholderLayout.IsValid(invalid));
    }

    [Fact]
    public void ContentEndReservesSpaceForVisibleSignaturePlaceholders()
    {
        var layout = LetterheadPlaceholderLayout.Default;
        Assert.Equal(36, layout.ResolveContentBottomMm(27));
        Assert.Equal(60, layout.ResolveContentBottomMm(60));
    }

    [Fact]
    public void ShrinkOverflowPolicyReducesFontSizeButNeverBelowFivePoints()
    {
        var element = new LetterheadPlaceholder("subject", "Subject", "letter.subject", "", "every",
            20, 20, 35, 5, 12, "left", true, "shrink");
        var fitted = LetterheadPlaceholderLayout.ResolveFontSizePt(element, new string('X', 250));

        Assert.InRange(fitted, 5, 12);
        Assert.Equal(12, LetterheadPlaceholderLayout.ResolveFontSizePt(element, "Short"));
    }

    [Fact]
    public void FlowLayoutAlignsMetadataAndContinuesBelowOnlyRepeatedHeader()
    {
        var layout = LetterheadPlaceholderLayout.Default;
        var fields = layout.Elements.ToDictionary(x => x.Binding);
        Assert.Equal(20d, fields["letter.reference"].Xmm);
        Assert.Equal(20d, fields["letter.subject"].Xmm);
        Assert.Equal(20d, fields["letter.preparedBy"].Xmm);
        Assert.Equal(190d, fields["letter.date"].Xmm + fields["letter.date"].WidthMm);
        Assert.Equal("first", fields["letter.reference"].PageScope);
        Assert.Equal("first", fields["letter.subject"].PageScope);
        Assert.Equal("every", fields["showroom.addressBlock"].PageScope);
        Assert.Equal("last", fields["letter.preparedBy"].PageScope);
        Assert.Equal("last", fields["letter.approvedBy"].PageScope);
        Assert.Equal("last", fields["letter.printedBy"].PageScope);
        Assert.Equal(80d, layout.ResolveContentStartMm(43));
        Assert.Equal(46d, layout.ResolveContinuationStartMm(43));
    }

    [Fact]
    public void HiddenOptionalPlaceholderDoesNotReserveBodySpace()
    {
        var layout = new LetterheadPlaceholderLayout(1,
        [
            new("optional", "Optional", "letter.printedBy", "", "every", 10, 260, 80, 10, 9, "left", false, "hide")
        ]);

        Assert.Equal(43, layout.ResolveContentStartMm(43));
    }

    [Fact]
    public void ActiveLayoutRestoresHiddenShowroomBlockWithoutMovingIt()
    {
        var layout = LetterheadPlaceholderLayout.Default;
        var hidden = layout with
        {
            Elements = layout.Elements.Select(x => x.Binding == "showroom.addressBlock"
                ? x with { Visible = false, PageScope = "first", Xmm = 138, FontSizePt = 8 }
                : x.Binding == "letter.department" ? x with { Visible = false } : x).ToArray()
        };
        var source = JsonSerializer.Serialize(hidden);
        var restored = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.NormalizeJson(source))!;
        var block = Assert.Single(restored.Elements, x => x.Binding == "showroom.addressBlock");
        Assert.True(block.Visible);
        Assert.Equal("every", block.PageScope);
        Assert.Equal(138d, block.Xmm);
        Assert.Equal(8d, block.FontSizePt);
        Assert.False(Assert.Single(restored.Elements, x => x.Binding == "letter.department").Visible);

        var snapshot = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.NormalizeSnapshotJson(source))!;
        Assert.False(Assert.Single(snapshot.Elements, x => x.Binding == "showroom.addressBlock").Visible);
        Assert.Equal("first", Assert.Single(snapshot.Elements, x => x.Binding == "showroom.addressBlock").PageScope);
    }

    [Fact]
    public void LegacyLayoutWithAllShowroomFieldsHiddenUpgradesToVisibleGroupedBlock()
    {
        var legacy = new LetterheadPlaceholderLayout(1,
        [
            new("showroom.name", "Showroom name", "showroom.name", "", "every", 140, 10, 60, 5, 8, "left", false, "wrap"),
            new("showroom.address", "Showroom address", "showroom.address", "", "every", 140, 15, 60, 5, 8, "left", false, "wrap")
        ]);
        var source = JsonSerializer.Serialize(legacy);
        var upgraded = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.NormalizeJson(source))!;
        var block = Assert.Single(upgraded.Elements, x => x.Binding.StartsWith("showroom.", StringComparison.Ordinal));
        Assert.Equal("showroom.addressBlock", block.Binding);
        Assert.True(block.Visible);
        Assert.Equal("every", block.PageScope);
        Assert.Equal(2, upgraded.SchemaVersion);
        var historical = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.NormalizeSnapshotJson(source))!;
        Assert.Equal(1, historical.SchemaVersion);
        Assert.All(historical.Elements, x => Assert.False(x.Visible));
    }
}
