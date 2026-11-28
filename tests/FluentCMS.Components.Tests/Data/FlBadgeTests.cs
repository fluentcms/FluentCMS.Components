using Bunit;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlBadgeTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void DefaultsToANeutralSpanThatIsOnlyText()
    {
        var cut = _context.Render<FlBadge>(p => p.AddChildContent("Draft"));

        cut.MarkupMatches("""<span class="fl-badge">Draft</span>""");
        Assert.Equal(FlBadgeTone.Neutral, cut.Instance.Tone);
        Assert.Empty(cut.FindAll("button, a, [tabindex]"));
    }

    [Theory]
    [InlineData(FlBadgeTone.Neutral, "fl-badge")]
    [InlineData(FlBadgeTone.Accent, "fl-badge fl-badge--accent")]
    [InlineData(FlBadgeTone.Success, "fl-badge fl-badge--success")]
    [InlineData(FlBadgeTone.Warning, "fl-badge fl-badge--warning")]
    [InlineData(FlBadgeTone.Danger, "fl-badge fl-badge--danger")]
    [InlineData(FlBadgeTone.Info, "fl-badge fl-badge--info")]
    [InlineData(FlBadgeTone.Pending, "fl-badge fl-badge--pending")]
    public void ToneMapsToItsClass(FlBadgeTone tone, string classes)
    {
        var cut = _context.Render<FlBadge>(p => p.Add(b => b.Tone, tone).AddChildContent("State"));

        Assert.Equal(classes, cut.Find("span").ClassName);
    }

    [Fact]
    public void DotAndSquareAddTheirModifiersAndHostClassesAndAttributesMerge()
    {
        var host = new Dictionary<string, object> { ["CLASS"] = "extra", ["id"] = "state", ["data-x"] = "1" };
        var cut = _context.Render<FlBadge>(p => p.Add(b => b.Dot, true).Add(b => b.Square, true)
            .Add(b => b.AdditionalAttributes, host).AddChildContent("3"));

        var badge = cut.Find("span#state[data-x='1']");
        Assert.Equal("fl-badge fl-badge--dot fl-badge--square extra", badge.ClassName);
        Assert.Equal(3, host.Count);
    }

    [Fact]
    public void IconComesBeforeTheTextAsADecorativeDrawing()
    {
        var cut = _context.Render<FlBadge>(p => p.Add(b => b.Icon, FlIcons.Check).Add(b => b.Tone, FlBadgeTone.Success).AddChildContent("Paid"));

        var badge = cut.Find("span.fl-badge");
        Assert.Equal("svg", badge.FirstElementChild!.LocalName);
        Assert.Equal("true", badge.FirstElementChild.GetAttribute("aria-hidden"));
        Assert.Contains("fl-icon--s", badge.FirstElementChild.ClassName, StringComparison.Ordinal);
        Assert.Equal("Paid", badge.TextContent);
    }

    [Fact]
    public void ACountCarriesWhatItCountsInHiddenTextThatTheCallerSupplies()
    {
        var cut = _context.Render<FlBadge>(p => p.Add(b => b.Square, true)
            .AddChildContent("128<span class=\"fl-visually-hidden\"> invoices</span>"));

        Assert.Equal("128 invoices", cut.Find("span.fl-badge").TextContent);
        Assert.Equal(" invoices", cut.Find(".fl-visually-hidden").TextContent);
    }

    [Fact]
    public void DotAndIconAreMutuallyExclusive()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlBadge>(p => p
            .Add(b => b.Dot, true).Add(b => b.Icon, FlIcons.Check).AddChildContent("Paid")));
        Assert.Contains("Dot", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABadgeWithoutContentIsRejectedBecauseItWouldHaveNoText()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlBadge>(p => p.Add(b => b.Dot, true)));
        Assert.Contains("ChildContent", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();
}
