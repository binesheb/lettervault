using System.Text.Json;
using LetterVault.Models;
using Xunit;

namespace LetterVault.Tests;

public class LetterheadLegacySnapshotTests
{
    [Fact]
    public void SnapshotWithoutSemanticLayoutKeepsLegacyRenderingMode()
    {
        var legacy = new LetterheadRenderSnapshot(
            "Legacy Company", null, 66, 2.2, 29, 9.5, 7.2, "#FFFFFF", "right",
            43, 27, "KOCHI | TRIVANDRUM", "GSTIN", "CIN", null);
        var restored = LetterheadRenderSnapshot.FromJson(JsonSerializer.Serialize(legacy), null);
        var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(restored.PlaceholderLayoutJson!);

        Assert.NotNull(layout);
        Assert.Empty(layout!.Elements);
        var restoredAgain = LetterheadRenderSnapshot.FromJson(JsonSerializer.Serialize(restored), null);
        var layoutAgain = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(restoredAgain.PlaceholderLayoutJson!);
        Assert.NotNull(layoutAgain);
        Assert.Empty(layoutAgain!.Elements);
    }

    [Fact]
    public void CustomPlaceholderCoordinatesSurviveApprovalSnapshotRoundTrip()
    {
        var head = new LetterHead { Name = "Snapshot Test" };
        var source = LetterheadPlaceholderLayout.Default;
        head.PlaceholderLayoutJson = JsonSerializer.Serialize(source with
        {
            Elements = source.Elements.Select((item, index) => index == 0
                ? item with { Xmm = 33.5, Ymm = 52.5 }
                : item).ToArray()
        });

        var snapshotJson = JsonSerializer.Serialize(LetterheadRenderSnapshot.From(head));
        var restored = LetterheadRenderSnapshot.FromJson(snapshotJson, null);
        var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(restored.PlaceholderLayoutJson!);

        Assert.NotNull(layout);
        Assert.Equal(33.5, layout!.Elements[0].Xmm);
        Assert.Equal(52.5, layout.Elements[0].Ymm);
    }

    [Fact]
    public void NewSnapshotsAlwaysCaptureTheCurrentSemanticLayout()
    {
        var head = new LetterHead { Name = "Current Company" };
        var snapshot = LetterheadRenderSnapshot.From(head);
        var layout = JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(snapshot.PlaceholderLayoutJson!);

        Assert.NotNull(layout);
        Assert.NotEmpty(layout!.Elements);
    }
}
