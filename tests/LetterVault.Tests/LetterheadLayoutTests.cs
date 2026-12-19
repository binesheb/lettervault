using System.ComponentModel.DataAnnotations;
using LetterVault.Models;
using Xunit;

namespace LetterVault.Tests;

public class LetterheadLayoutTests
{
    [Fact]
    public void NewLetterheadUsesTheSharedA4ShowroomPlaceholderDefaults()
    {
        var model = new LetterHead { Name = "Jayalakshmi Silks — Default" };

        Assert.Equal(66d, model.HeaderDetailsLeftPercent);
        Assert.Equal(2.2d, model.HeaderDetailsTopPercent);
        Assert.Equal(29d, model.HeaderDetailsWidthPercent);
        Assert.Equal(9.5d, model.HeaderDetailsHeightPercent);
        Assert.Equal(7.2d, model.HeaderDetailsFontSizePt);
        Assert.Equal("#FFFFFF", model.HeaderDetailsColor);
        Assert.Equal("right", model.HeaderDetailsAlignment);
        Assert.Equal(43d, model.BodyTopMarginMm);
        Assert.Equal(27d, model.BodyBottomMarginMm);
        Assert.Null(model.TemplateArtworkPath);
    }

    [Fact]
    public void LetterCalendarDateUsesUnspecifiedKindForPostgreSql()
    {
        var letter = new Letter { Department = "HR", Showroom = "Kochi", Subject = "Test", ContentHtml = "<p>Test</p>" };
        Assert.Equal(DateTimeKind.Unspecified, letter.LetterDate.Kind);
    }

    [Fact]
    public void DefaultPlaceholderGeometryPassesModelValidation()
    {
        var model = new LetterHead { Name = "Jayalakshmi Silks — Default" };
        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.True(valid, string.Join("; ", results.Select(x => x.ErrorMessage)));
    }
}
