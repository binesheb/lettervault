using System.Text.Json;
using LetterVault.Models;
using Xunit;

namespace LetterVault.Tests;

public class ShowroomAddressTests
{
    [Fact]
    public void GroupedAddressHasTheRequestedLineOrder()
    {
        var showroom = new Showroom { Name = "Test showroom", Address = "Main road", AddressLine2 = "Kochi",
            State = "Kerala", PinCode = "682028", Phone = "0484-0000000", Email = "test@example.com",
            Website = "www.example.com", Location = "Not part of the printed state line" };
        Assert.Equal("JAYALAKSHMI SILKS PRIVATE LIMITED\nTest showroom\nMain road\nKochi\nKerala, 682028\n0484-0000000\ntest@example.com\nwww.example.com",
            Showroom.FormatLetterheadAddress(showroom));
    }

    [Fact]
    public void ExistingUnstructuredAddressIsRetainedWithoutInventingMissingFields()
    {
        var showroom = new Showroom { Name = "Existing", Address = "Full legacy address", State = "Kerala" };
        Assert.Equal("JAYALAKSHMI SILKS PRIVATE LIMITED\nExisting\nFull legacy address\nKerala", Showroom.FormatLetterheadAddress(showroom));
    }

    [Fact]
    public void CurrentLayoutsGroupOldFieldsButHistoricalSnapshotsKeepThem()
    {
        var legacy = new LetterheadPlaceholderLayout(1,
        [
            new("showroom.name", "Name", "showroom.name", "Example", "every", 145, 6, 60, 5, 7, "right", true, "wrap", "#FFFFFF"),
            new("showroom.address", "Address", "showroom.address", "Example", "every", 145, 11, 60, 7, 7, "right", true, "wrap", "#FFFFFF")
        ]);
        var json = JsonSerializer.Serialize(legacy);
        var active = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(LetterheadPlaceholderLayout.NormalizeJson(json))!;
        var block = Assert.Single(active.Elements.Where(x => x.Binding.StartsWith("showroom.")));
        Assert.Equal("showroom.addressBlock", block.Binding);
        Assert.Equal(140d, block.Xmm);
        Assert.Equal(8.5d, block.FontSizePt);
        Assert.True(active.HasLabeledAttribution);
        Assert.Contains(active.Elements, x => x.Binding == "letter.printedBy" && x.Visible);
        Assert.True(LetterheadPlaceholderLayout.IsValid(active));
        Assert.Equal(json, LetterheadPlaceholderLayout.NormalizeSnapshotJson(json));
    }

    [Fact]
    public void ApprovedAddressRemainsPinnedAfterShowroomEdit()
    {
        var showroom = new Showroom { Name = "Test showroom", Address = "Original address" };
        var snapshot = LetterheadRenderSnapshot.From(null) with { ShowroomAddressBlock = Showroom.FormatLetterheadAddress(showroom) };
        showroom.Address = "Changed address";
        var restored = LetterheadRenderSnapshot.FromJson(JsonSerializer.Serialize(snapshot), null);
        Assert.Contains("Original address", restored.ShowroomAddressBlock);
        Assert.DoesNotContain("Changed address", restored.ShowroomAddressBlock);
    }
}
