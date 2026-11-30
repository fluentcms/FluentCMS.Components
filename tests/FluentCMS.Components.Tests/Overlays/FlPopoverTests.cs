using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlPopoverTests : IDisposable
{
    private readonly BunitContext _context = new();

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private static Dictionary<string, object> Host(string id = "filters") => new() { ["id"] = id };

    [Fact]
    public void ATitleNamesThePanelAndTheHeaderHoldsItsActions()
    {
        Static();
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Title, "Filters")
            .Add(c => c.Actions, "<button type=\"button\">Reset</button>").AddChildContent("<p>Body</p>")
            .Add(c => c.Footer, "<button type=\"button\">Apply</button>"));

        var panel = cut.Find("div.fl-popover");
        Assert.Equal("fl-popover", panel.ClassName);
        Assert.Equal("filters", panel.Id);
        Assert.Equal("", panel.GetAttribute("popover"));
        Assert.Equal("dialog", panel.GetAttribute("role"));
        Assert.Equal("filters-title", panel.GetAttribute("aria-labelledby"));
        Assert.False(panel.HasAttribute("aria-label"));
        Assert.Equal(["fl-popover__header", "fl-popover__body", "fl-popover__footer"], panel.Children.Select(child => child.ClassName));
        var title = cut.Find(".fl-popover__header > h2.fl-popover__title");
        Assert.Equal("filters-title", title.Id);
        Assert.Equal("Filters", title.TextContent);
        Assert.Equal("Reset", cut.Find(".fl-popover__header > button").TextContent);
        Assert.Equal("Body", cut.Find(".fl-popover__body > p").TextContent);
        Assert.Equal("Apply", cut.Find(".fl-popover__footer > button").TextContent);
        // The browser and the script own these: none is rendered, and in static rendering a closed popover has no state.
        Assert.False(panel.HasAttribute("data-fl-overlay-open"));
        Assert.Empty(cut.FindAll("[aria-expanded], [aria-modal], [tabindex], [autofocus]"));
    }

    [Fact]
    public void ALabelNamesAPanelThatHasNoTitleAndNoHeaderOrFooterIsRendered()
    {
        Static();
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host("rename")).Add(c => c.Label, "Rename")
            .Add(c => c.Align, FlPopoverAlign.End).AddChildContent("Body"));

        var panel = cut.Find("div.fl-popover");
        Assert.Equal("fl-popover fl-popover--end", panel.ClassName);
        Assert.Equal("Rename", panel.GetAttribute("aria-label"));
        Assert.False(panel.HasAttribute("aria-labelledby"));
        Assert.Equal(["fl-popover__body"], panel.Children.Select(child => child.ClassName));
    }

    [Fact]
    public void TheHostNamesThePanelOnlyWhereTheComponentHasNoName()
    {
        Static();
        var named = new Dictionary<string, object> { ["id"] = "roles", ["ARIA-LABELLEDBY"] = "elsewhere", ["aria-label"] = "Other" };
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, named).AddChildContent("Body"));
        Assert.Equal("elsewhere", cut.Find("div.fl-popover").GetAttribute("aria-labelledby"));
        Assert.Equal("Other", cut.Find("div.fl-popover").GetAttribute("aria-label"));

        cut.Render(p => p.Add(c => c.Title, "Roles"));
        Assert.Equal("roles-title", cut.Find("div.fl-popover").GetAttribute("aria-labelledby"));
        Assert.False(cut.Find("div.fl-popover").HasAttribute("aria-label"));
        Assert.Equal(3, named.Count);
    }

    [Fact]
    public void OwnsItsNativeAttributesAndKeepsTheHostsClassAndData()
    {
        Static();
        var host = new Dictionary<string, object>
        {
            ["id"] = "filters", ["CLASS"] = "extra", ["data-x"] = "1", ["POPOVER"] = "manual", ["Role"] = "menu",
            ["DATA-FL-OVERLAY-OPEN"] = "1:9",
        };
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, host).Add(c => c.Label, "Filters"));

        var panel = cut.Find("div.fl-popover[data-x='1']");
        Assert.Equal("fl-popover extra", panel.ClassName);
        Assert.Equal("", panel.GetAttribute("popover"));
        Assert.Equal("dialog", panel.GetAttribute("role"));
        Assert.False(panel.HasAttribute("data-fl-overlay-open"));
        Assert.Equal(6, host.Count);
    }

    [Fact]
    public void InStaticRenderingOnlyAnOpenPopoverCarriesAStateForTheScript()
    {
        Static();
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Label, "Filters").Add(c => c.Open, true));

        Assert.Equal("1:0", cut.Find("div.fl-popover").GetAttribute("data-fl-overlay-open"));
        // Closed, it is the browser's alone: a state would let an update of the document close what the reader opened.
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.False(cut.Find("div.fl-popover").HasAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task WithNoBindingTheModelFollowsThePageUntilTheHostChangesOpen()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Label, "Filters"));
        var panel = cut.Find("div.fl-popover");

        Assert.Equal("0:0", panel.GetAttribute("data-fl-overlay-open"));
        await panel.TriggerEventAsync("onfloverlaytoggle", Request(1, true));
        Assert.Equal("1:1", panel.GetAttribute("data-fl-overlay-open"));
        // A render of the host that does not change Open leaves the state of the page alone.
        cut.Render(p => p.Add(c => c.Label, "All filters"));
        Assert.Equal("1:1", panel.GetAttribute("data-fl-overlay-open"));

        await panel.TriggerEventAsync("onfloverlaytoggle", Request(2, false));
        Assert.Equal("0:2", panel.GetAttribute("data-fl-overlay-open"));
        cut.Render(p => p.Add(c => c.Open, true));
        Assert.Equal("1:2", panel.GetAttribute("data-fl-overlay-open"));
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal("0:2", panel.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task EachToggleOfThePageIsHeardOnceAndTheHostMayKeepItsValue()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> heard = [];
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Label, "Filters")
            .Add(c => c.Open, true).Add(c => c.OpenChanged, heard.Add));
        var panel = cut.Find("div.fl-popover");

        Assert.Empty(heard);
        await panel.TriggerEventAsync("onfloverlaytoggle", Request(1, false));
        await panel.TriggerEventAsync("onfloverlaytoggle", Request(1, false));
        await panel.TriggerEventAsync("onfloverlaytoggle", new ChangeEventArgs { Value = "not a request" });
        Assert.Equal([false], heard);
        // The host kept Open: the answered number tells the script to show the popover again.
        Assert.Equal("1:1", panel.GetAttribute("data-fl-overlay-open"));

        await panel.TriggerEventAsync("onfloverlaytoggle", Request(2, true));
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal([false, true], heard);
        Assert.Equal("0:2", panel.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task AFailedNotificationDoesNotStopTheTogglesAfterIt()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> heard = [];
        bool fail = true;
        var cut = _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Label, "Filters")
            .Add(c => c.OpenChanged, open =>
            {
                if (fail)
                {
                    throw new InvalidOperationException("The host failed.");
                }
                heard.Add(open);
            }));
        var panel = cut.Find("div.fl-popover");

        await Assert.ThrowsAsync<InvalidOperationException>(() => panel.TriggerEventAsync("onfloverlaytoggle", Request(1, true)));
        fail = false;
        await panel.TriggerEventAsync("onfloverlaytoggle", Request(2, false));
        await panel.TriggerEventAsync("onfloverlaytoggle", Request(3, true));

        Assert.Equal([false, true], heard);
        Assert.Equal("0:3", panel.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public void RejectsWhatItCannotHonour()
    {
        Static();
        Assert.Contains("id", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlPopover>(p => p.Add(c => c.Label, "Filters"))).Message, StringComparison.Ordinal);
        Assert.Contains("name", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()))).Message, StringComparison.Ordinal);
        Assert.Contains("one of the two", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Title, "Filters").Add(c => c.Label, "Filters"))).Message, StringComparison.Ordinal);
        Assert.Contains("Title", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlPopover>(p => p.Add(c => c.AdditionalAttributes, Host()).Add(c => c.Label, "Filters").Add(c => c.Actions, "<button>Reset</button>"))).Message, StringComparison.Ordinal);
    }

    private static ChangeEventArgs Request(long sequence, bool open) => new()
    {
        Value = JsonSerializer.SerializeToElement(new { sequence, open }),
    };

    public void Dispose() => _context.Dispose();
}
