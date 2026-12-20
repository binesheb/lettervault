using LetterVault.Models;
using Xunit;

namespace LetterVault.Tests;

public class LetterheadSnapshotTests
{
    [Fact]
    public void SnapshotPreservesTheActiveMasterAndPlaceholderGeometry()
    {
        var head = new LetterHead
        {
            Name = "Jayalakshmi Silks Pvt Ltd",
            TemplateArtworkPath = "letterhead-master-v1.png",
            HeaderDetailsLeftPercent = 64.5,
            HeaderDetailsTopPercent = 2.8,
            HeaderDetailsWidthPercent = 30,
            HeaderDetailsHeightPercent = 8.5,
            HeaderDetailsFontSizePt = 7.5,
            HeaderDetailsColor = "#FFFFFF",
            HeaderDetailsAlignment = "right",
            BodyTopMarginMm = 44,
            BodyBottomMarginMm = 26,
            FooterLocations = "KOCHI | CALICUT",
            CompanyGSTIN = "GST-EXAMPLE",
            CompanyCIN = "CIN-EXAMPLE"
        };

        var json = System.Text.Json.JsonSerializer.Serialize(LetterheadRenderSnapshot.From(head));
        var restored = LetterheadRenderSnapshot.FromJson(json, null);

        Assert.Equal(head.TemplateArtworkPath, restored.TemplateArtworkPath);
        Assert.Equal(head.HeaderDetailsLeftPercent, restored.HeaderDetailsLeftPercent);
        Assert.Equal(head.HeaderDetailsTopPercent, restored.HeaderDetailsTopPercent);
        Assert.Equal(head.HeaderDetailsWidthPercent, restored.HeaderDetailsWidthPercent);
        Assert.Equal(head.HeaderDetailsHeightPercent, restored.HeaderDetailsHeightPercent);
        Assert.Equal(head.HeaderDetailsFontSizePt, restored.HeaderDetailsFontSizePt);
        Assert.Equal(head.HeaderDetailsColor, restored.HeaderDetailsColor);
        Assert.Equal(head.HeaderDetailsAlignment, restored.HeaderDetailsAlignment);
        Assert.Equal(head.BodyTopMarginMm, restored.BodyTopMarginMm);
        Assert.Equal(head.BodyBottomMarginMm, restored.BodyBottomMarginMm);
        Assert.Equal(head.FooterLocations, restored.FooterLocations);
        Assert.Equal(head.CompanyGSTIN, restored.CompanyGSTIN);
        Assert.Equal(head.CompanyCIN, restored.CompanyCIN);
        Assert.Equal(head.PlaceholderLayoutJson, restored.PlaceholderLayoutJson);
    }

    [Fact]
    public void MissingOrInvalidSnapshotFallsBackToCurrentMaster()
    {
        var head = new LetterHead { Name = "Current Master", TemplateArtworkPath = "current.png" };

        Assert.Equal("current.png", LetterheadRenderSnapshot.FromJson(null, head).TemplateArtworkPath);
        Assert.Equal("current.png", LetterheadRenderSnapshot.FromJson("{invalid", head).TemplateArtworkPath);
    }
}
