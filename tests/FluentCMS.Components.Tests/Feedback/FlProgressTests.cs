using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Feedback;

public sealed class FlProgressTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void ADeterminateBarCarriesItsValueMaxAndTheFigureAsText()
    {
        using var culture = Culture("en-US", "en-US");
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 62).Add(b => b.Label, "Importing invoices"));

        var bar = cut.Find("progress.fl-progress");
        Assert.Equal("62", bar.GetAttribute("value"));
        Assert.Equal("100", bar.GetAttribute("max"));
        Assert.Equal("Importing invoices", bar.GetAttribute("aria-label"));
        Assert.Equal("62%", bar.TextContent);
        Assert.False(bar.HasAttribute("aria-valuetext"));
    }

    [Fact]
    public void ZeroIsAValueNotTheAbsenceOfOne()
    {
        using var culture = Culture("en-US", "en-US");
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 0).Add(b => b.Label, "Not started"));

        Assert.Equal("0", cut.Find("progress").GetAttribute("value"));
        Assert.Equal("0%", cut.Find("progress").TextContent);
    }

    [Fact]
    public void CompletionIsTheMaximum()
    {
        using var culture = Culture("en-US", "en-US");
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 20).Add(b => b.Max, 20).Add(b => b.Label, "Upload"));

        Assert.Equal("20", cut.Find("progress").GetAttribute("value"));
        Assert.Equal("20", cut.Find("progress").GetAttribute("max"));
        Assert.Equal("100%", cut.Find("progress").TextContent);
    }

    [Fact]
    public void WithNoValueTheBarIsIndeterminateAndSaysItIsWorking()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Label, "Preparing the export"));

        var bar = cut.Find("progress");
        Assert.False(bar.HasAttribute("value"));
        Assert.Equal("100", bar.GetAttribute("max"));
        Assert.Equal("Loading", bar.TextContent);
    }

    [Fact]
    public void ARealFractionKeepsItsDecimalsWhateverTheCulture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 17.2).Add(b => b.Max, 20).Add(b => b.Label, "Storage"));

            Assert.Equal("17.2", cut.Find("progress").GetAttribute("value"));
            Assert.Equal("20", cut.Find("progress").GetAttribute("max"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void AFigureThatIsNotAPercentageIsAlsoTheValueText()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 86).Add(b => b.Label, "Storage").Add(b => b.ValueText, "17.2 of 20 GB"));

        Assert.Equal("17.2 of 20 GB", cut.Find("progress").GetAttribute("aria-valuetext"));
        Assert.Equal("17.2 of 20 GB", cut.Find("progress").TextContent);
    }

    [Fact]
    public void ShowValueDrawsTheFigureBesideTheBarAndHidesItFromAssistiveTechnologyToAvoidReadingItTwice()
    {
        using var culture = Culture("en-US", "en-US");
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 40).Add(b => b.Label, "Budget spent").Add(b => b.ShowValue, true));

        var row = cut.Find("span.fl-cluster.fl-cluster--nowrap");
        Assert.Equal(["progress", "span"], row.Children.Select(c => c.LocalName).ToArray());
        var figure = row.Children[1];
        Assert.Equal("40%", figure.TextContent);
        Assert.Equal("true", figure.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void WithoutShowValueTheBarStandsAlone()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 40).Add(b => b.Label, "x"));

        Assert.Single(cut.Nodes);
        Assert.Empty(cut.FindAll("span"));
    }

    [Theory]
    [InlineData(FlBadgeTone.Accent, "fl-progress")]
    [InlineData(FlBadgeTone.Neutral, "fl-progress fl-progress--neutral")]
    [InlineData(FlBadgeTone.Success, "fl-progress fl-progress--success")]
    [InlineData(FlBadgeTone.Warning, "fl-progress fl-progress--warning")]
    [InlineData(FlBadgeTone.Danger, "fl-progress fl-progress--danger")]
    [InlineData(FlBadgeTone.Info, "fl-progress fl-progress--info")]
    [InlineData(FlBadgeTone.Pending, "fl-progress fl-progress--pending")]
    public void ToneSetsOnlyItsClass(FlBadgeTone tone, string classes)
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Tone, tone).Add(b => b.Value, 1).Add(b => b.Label, "x"));

        Assert.Equal(classes, cut.Find("progress").ClassName);
    }

    [Fact]
    public void SmallAddsItsModifierAndHostClassesAndAttributesAreKept()
    {
        var host = new Dictionary<string, object> { ["CLASS"] = "extra", ["id"] = "p1", ["value"] = "5", ["data-x"] = "1" };
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Size, FlSize.Small).Add(b => b.Value, 10).Add(b => b.Label, "Mine").Add(b => b.AdditionalAttributes, host));

        var bar = cut.Find("#p1");
        Assert.Equal("fl-progress fl-progress--s extra", bar.ClassName);
        Assert.Equal("10", bar.GetAttribute("value"));
        Assert.Equal("Mine", bar.GetAttribute("aria-label"));
        Assert.Equal("1", bar.GetAttribute("data-x"));
    }

    [Fact]
    public void ALabelElementCanNameTheBarThroughTheHostsId()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 62).AddUnmatched("id", "import"));

        Assert.Equal("import", cut.Find("progress").Id);
        Assert.False(cut.Find("progress").HasAttribute("aria-label"));
    }

    [Fact]
    public void TheIndeterminateTextIsLocalized()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchLoading());
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Label, "Export").Add(b => b.ShowValue, true));

        Assert.Equal("Chargement", cut.Find("progress").TextContent);
    }

    [Fact]
    public void ChangingFromIndeterminateToDeterminateAndBackUpdatesTheAttributes()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Label, "x"));
        cut.Render(p => p.Add(b => b.Label, "x").Add(b => b.Value, 30));
        Assert.Equal("30", cut.Find("progress").GetAttribute("value"));
        cut.Render(p => p.Add(b => b.Label, "x").Add(b => b.Value, (double?)null));
        Assert.False(cut.Find("progress").HasAttribute("value"));
        Assert.Equal("Loading", cut.Find("progress").TextContent);
    }

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(101, 100)]
    [InlineData(5, 0)]
    [InlineData(5, -3)]
    [InlineData(double.NaN, 100)]
    public void ValuesOutsideTheBoundsAreRejected(double value, double max) =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Value, value).Add(b => b.Max, max).Add(b => b.Label, "x")));

    [Fact]
    public void ABarWithNoNameIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Value, 1)));

    [Fact]
    public void ABlankLabelAndALargeSizeAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Label, " ")));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Label, "x").Add(b => b.Size, FlSize.Large)));
    }

    [Fact]
    public void AHostAriaLabelNamesTheBarWhenThereIsNoLabelEvenWithAnId()
    {
        var host = new Dictionary<string, object> { ["id"] = "p", ["aria-label"] = "Upload" };
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 0).Add(b => b.AdditionalAttributes, host));

        var bar = cut.Find("progress#p");
        Assert.Equal("Upload", bar.GetAttribute("aria-label"));
        Assert.Equal("0", bar.GetAttribute("value"));

        var indeterminate = _context.Render<FlProgress>(p => p.AddUnmatched("aria-label", "Preparing"));
        Assert.Equal("Preparing", indeterminate.Find("progress").GetAttribute("aria-label"));
        Assert.False(indeterminate.Find("progress").HasAttribute("value"));
    }

    [Fact]
    public void AHostAriaLabelledbyAlsoNamesTheBar()
    {
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 5).AddUnmatched("aria-labelledby", "heading"));

        Assert.Equal("heading", cut.Find("progress").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void ALabelAndAHostAriaLabelTogetherAreAmbiguousAndRejected() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Value, 5).Add(b => b.Label, "Mine").AddUnmatched("aria-label", "Theirs")));

    [Fact]
    public void ABlankHostAriaLabelDoesNotNameTheBar() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlProgress>(p => p.Add(b => b.Value, 5).AddUnmatched("aria-label", " ")));
    // The figure is library-owned text, so it follows the UI culture like every other library text, with that culture's own
    // percent convention. Each case names both cultures; nothing here depends on the machine's.
    [Theory]
    [InlineData("en-US", "en-US", "40%")]
    [InlineData("", "en-US", "40%")]
    [InlineData("en-US", "", "40 %")]
    [InlineData("", "", "40 %")]
    [InlineData("de-DE", "de-DE", null)]
    [InlineData("en-US", "de-DE", null)]
    [InlineData("fr-FR", "fr-FR", null)]
    [InlineData("tr-TR", "tr-TR", "%40")]
    public void TheFigureIsThePercentageInTheUiCulturesOwnConvention(string current, string ui, string? expected)
    {
        using var culture = Culture(current, ui);
        // Where the convention is the platform's own (spaces differ between ICU builds), it is the UI culture's, never another's.
        expected ??= 0.4.ToString("P0", System.Globalization.CultureInfo.GetCultureInfo(ui));
        if (ui is "de-DE" or "fr-FR")
        {
            Assert.NotEqual("40%", expected);
        }
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 40).Add(b => b.Label, "x"));

        Assert.Equal(expected, cut.Find("progress").TextContent);
        // The numeric attributes never follow a culture: they are the native value and maximum.
        Assert.Equal("40", cut.Find("progress").GetAttribute("value"));
        Assert.Equal("100", cut.Find("progress").GetAttribute("max"));
    }

    [Fact]
    public void AHostsValueTextKeepsItsOwnWordsWhateverTheCulture()
    {
        using var culture = Culture("de-DE", "de-DE");
        var cut = _context.Render<FlProgress>(p => p.Add(b => b.Value, 86).Add(b => b.Label, "Speicher").Add(b => b.ValueText, "17,2 von 20 GB"));

        Assert.Equal("17,2 von 20 GB", cut.Find("progress").TextContent);
        Assert.Equal("17,2 von 20 GB", cut.Find("progress").GetAttribute("aria-valuetext"));
    }

    private static CultureScope Culture(string current, string ui) => new(current, ui);

    private sealed class CultureScope : IDisposable
    {
        private readonly System.Globalization.CultureInfo _current = System.Globalization.CultureInfo.CurrentCulture;
        private readonly System.Globalization.CultureInfo _ui = System.Globalization.CultureInfo.CurrentUICulture;

        public CultureScope(string current, string ui)
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(current);
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(ui);
        }

        public void Dispose()
        {
            System.Globalization.CultureInfo.CurrentCulture = _current;
            System.Globalization.CultureInfo.CurrentUICulture = _ui;
        }
    }
    public void Dispose() => _context.Dispose();

    private sealed class FrenchLoading : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Loading ? "Chargement" : null;
    }
}