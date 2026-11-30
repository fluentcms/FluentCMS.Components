using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlDrawerTests : IDisposable
{
    private readonly BunitContext _context = new();

    // A test adds its services before the first render.
    private BunitContext Ready
    {
        get
        {
            _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
            return _context;
        }
    }

    private IRenderedComponent<FlDrawer> Render(Action<ComponentParameterCollectionBuilder<FlDrawer>>? more = null) =>
        Ready.Render<FlDrawer>(p =>
        {
            p.AddUnmatched("id", "edit").Add(d => d.Title, "Edit member");
            more?.Invoke(p);
        });

    private static ChangeEventArgs Toggle(long sequence, bool open) => new() { Value = JsonSerializer.SerializeToElement(new { sequence, open }) };

    [Fact]
    public void ItIsAClosedDialogNamedByItsTitleWithAHeaderABodyAndACloseCommand()
    {
        var cut = Render(p => p.AddChildContent("<p>Body</p>"));

        var dialog = cut.Find("dialog#edit");
        Assert.Equal("fl-drawer", dialog.ClassName);
        Assert.Equal("edit-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.False(dialog.HasAttribute("open"));
        Assert.False(dialog.HasAttribute("role"));
        Assert.False(dialog.HasAttribute("aria-label"));
        Assert.Equal(["header", "div"], dialog.Children.Select(c => c.LocalName));

        var title = cut.Find("dialog > header.fl-drawer__header > h2.fl-drawer__title");
        Assert.Equal("edit-title", title.Id);
        Assert.Equal("Edit member", title.TextContent);

        var close = cut.Find("dialog > header > button.fl-drawer__close");
        Assert.Equal("button", close.GetAttribute("type"));
        Assert.Equal("Close", close.GetAttribute("aria-label"));
        Assert.Equal("close", close.GetAttribute("command"));
        Assert.Equal("edit", close.GetAttribute("commandfor"));
        Assert.Contains("fl-button--subtle", close.ClassName, StringComparison.Ordinal);
        Assert.Contains("fl-button--icon", close.ClassName, StringComparison.Ordinal);
        Assert.False(close.HasAttribute("autofocus"));

        Assert.Equal("Body", cut.Find("dialog > div.fl-drawer__body > p").TextContent);
    }

    [Fact]
    public void InStaticRenderingAClosedDrawerCarriesNoStateAndAnOpenOneOrAPrerenderDoes()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

        var closed = _context.Render<FlDrawer>(p => p.AddUnmatched("id", "a").Add(d => d.Title, "A"));
        Assert.False(closed.Find("dialog").HasAttribute("data-fl-overlay-open"));

        var open = _context.Render<FlDrawer>(p => p.AddUnmatched("id", "b").Add(d => d.Title, "B").Add(d => d.Open, true));
        Assert.Equal("1:0", open.Find("dialog").GetAttribute("data-fl-overlay-open"));
        Assert.False(open.Find("dialog").HasAttribute("open"));

        // The prerender of an interactive page is what the first interactive render replaces: the same markup.
        var prerendered = _context.Render<FlDrawer>(p => p.AddUnmatched("id", "c").Add(d => d.Title, "C").SetAssignedRenderMode(RenderMode.InteractiveServer));
        Assert.Equal("0:0", prerendered.Find("dialog").GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public void TheFooterIsRenderedOnlyWhenItIsGiven()
    {
        var cut = Render(p => p.Add(d => d.Footer, "<button type=\"button\">Save</button>"));

        Assert.Equal(["header", "div", "footer"], cut.Find("dialog").Children.Select(c => c.LocalName));
        Assert.Equal("Save", cut.Find("dialog > footer.fl-drawer__footer > button").TextContent);
    }

    [Theory]
    [InlineData(FlDrawerSide.End, FlSize.Medium, "fl-drawer")]
    [InlineData(FlDrawerSide.Start, FlSize.Medium, "fl-drawer fl-drawer--start")]
    [InlineData(FlDrawerSide.End, FlSize.Small, "fl-drawer fl-drawer--s")]
    [InlineData(FlDrawerSide.End, FlSize.Large, "fl-drawer fl-drawer--l")]
    [InlineData(FlDrawerSide.Start, FlSize.Large, "fl-drawer fl-drawer--start fl-drawer--l")]
    public void TheSideAndTheSizeSetTheClassesOfTheStylesheet(FlDrawerSide side, FlSize size, string expected)
    {
        var cut = Render(p => p.Add(d => d.Side, side).Add(d => d.Size, size));

        Assert.Equal(expected, cut.Find("dialog").ClassName);
    }

    [Fact]
    public void TheHostAddsClassesAndAttributesAndMayChangeTheDismissalButNotWhatTheDrawerOwns()
    {
        var host = new Dictionary<string, object>
        {
            ["id"] = "panel", ["CLASS"] = "wide", ["data-x"] = "1", ["closedby"] = "closerequest",
            ["OPEN"] = "", ["ARIA-LABELLEDBY"] = "other", ["DATA-FL-OVERLAY-OPEN"] = "1:9",
        };
        var cut = Ready.Render<FlDrawer>(p => p.Add(d => d.Title, "Panel").Add(d => d.AdditionalAttributes, host));

        var dialog = cut.Find("dialog#panel[data-x='1']");
        Assert.Equal("fl-drawer wide", dialog.ClassName);
        Assert.Equal("closerequest", dialog.GetAttribute("closedby"));
        Assert.False(dialog.HasAttribute("open"));
        Assert.Equal("panel-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal("panel", cut.Find("button.fl-drawer__close").GetAttribute("commandfor"));
        Assert.Equal(7, host.Count);
    }

    [Fact]
    public void TheCloseButtonIsNamedByTheTextProviderUnlessTheHostNamesIt()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchTexts());

        var cut = Render();
        Assert.Equal("Fermer", cut.Find(".fl-drawer__close").GetAttribute("aria-label"));

        cut.Render(p => p.Add(d => d.CloseLabel, "Close navigation"));
        Assert.Equal("Close navigation", cut.Find(".fl-drawer__close").GetAttribute("aria-label"));

        cut.Render(p => p.Add(d => d.CloseLabel, " "));
        Assert.Equal("Fermer", cut.Find(".fl-drawer__close").GetAttribute("aria-label"));
    }

    [Fact]
    public void ADrawerWithoutAnIdOrWithoutATitleIsRejected()
    {
        var noId = Assert.Throws<InvalidOperationException>(() => Ready.Render<FlDrawer>(p => p.Add(d => d.Title, "Edit")));
        Assert.Contains("id", noId.Message, StringComparison.Ordinal);

        var noTitle = Assert.Throws<InvalidOperationException>(() => Ready.Render<FlDrawer>(p => p.AddUnmatched("id", "edit").Add(d => d.Title, " ")));
        Assert.Contains("Title", noTitle.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADrawerThatRequiresAnActionHasNoCloseButtonAndOverridesTheHostsDismissal()
    {
        var cut = Render(p => p.Add(d => d.RequireAction, true).AddUnmatched("closedby", "any")
            .AddChildContent("<p>Body</p>").Add(d => d.Footer, "<button>Cancel</button>"));

        var dialog = cut.Find("dialog#edit");
        Assert.Equal("none", dialog.GetAttribute("closedby"));
        Assert.Empty(cut.FindAll(".fl-drawer__close"));
        Assert.Equal(["h2"], cut.Find(".fl-drawer__header").Children.Select(c => c.LocalName));

        // A dirty form asks for the action only while it is dirty: then the host's dismissal and the close button are back.
        cut.Render(p => p.Add(d => d.RequireAction, false));
        Assert.Equal("any", cut.Find("dialog#edit").GetAttribute("closedby"));
        Assert.Single(cut.FindAll(".fl-drawer__close"));
    }

    [Fact]
    public void ADrawerThatRequiresAnActionAndHasNoFooterIsRefused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(p => p.Add(d => d.RequireAction, true).AddChildContent("<p>Body</p>")));
        Assert.Contains("Footer", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutABindingThePageTogglesTheDrawerAndTheParameterMovesItOnlyWhenItChanges()
    {
        int closes = 0;
        var cut = Render(p => p.Add(d => d.Open, true).Add(d => d.OnClose, () => closes++));
        var dialog = cut.Find("dialog");
        Assert.Equal("1:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(0, closes);

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, false));
        Assert.Equal("0:1", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(1, closes);

        // The host renders again with the value it had: the drawer stays as the page left it.
        cut.Render(p => p.Add(d => d.Open, true));
        Assert.Equal("0:1", dialog.GetAttribute("data-fl-overlay-open"));

        cut.Render(p => p.Add(d => d.Open, false));
        cut.Render(p => p.Add(d => d.Open, true));
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));
        // A change that the host made is not reported to it.
        Assert.Equal(1, closes);

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(2, false));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(3, true));
        Assert.Equal("1:3", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(2, closes);
    }

    [Fact]
    public async Task ABoundHostHearsEachToggleOnceAndOwnsTheState()
    {
        var cut = Ready.Render<Host>();
        Host host = cut.Instance;
        var dialog = cut.Find("dialog");
        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        Assert.Equal([true], host.Heard);
        Assert.True(host.Open);
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(0, host.Closes);

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(2, false));
        Assert.Equal([true, false], host.Heard);
        Assert.Equal("0:2", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(1, host.Closes);

        // An answer to an older toggle changes nothing.
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        Assert.Equal([true, false], host.Heard);
        Assert.Equal("0:2", dialog.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task AHostThatKeepsItsValueRefusesTheCloseAndTheStateStaysOpen()
    {
        var cut = Ready.Render<Host>(p => p.Add(h => h.Open, true).Add(h => h.Refuse, true));
        Host host = cut.Instance;
        var dialog = cut.Find("dialog");

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, false));

        Assert.Equal([false], host.Heard);
        Assert.True(host.Open);
        // The state is still open, with the number of the toggle that was answered: the script shows the drawer again.
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));
        // The page did close it, and the host is told so, after it was asked.
        Assert.Equal(1, host.Closes);
    }

    [Fact]
    public async Task AChangeOfTheModelIsNotReportedBack()
    {
        var cut = Ready.Render<Host>();
        Host host = cut.Instance;

        await cut.InvokeAsync(() => host.Set(true));
        Assert.Equal("1:0", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
        await cut.InvokeAsync(() => host.Set(false));
        Assert.Equal("0:0", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));

        Assert.Empty(host.Heard);
        Assert.Equal(0, host.Closes);
    }

    [Fact]
    public async Task AFailedNotificationDoesNotStopTheTogglesAfterIt()
    {
        List<bool> heard = [];
        bool fail = true;
        var cut = Render(p => p.Add(d => d.Open, true).Add(d => d.OpenChanged, open =>
        {
            if (fail)
            {
                throw new InvalidOperationException("The host failed.");
            }
            heard.Add(open);
        }));
        var dialog = cut.Find("dialog");

        await Assert.ThrowsAsync<InvalidOperationException>(() => dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, false)));
        fail = false;
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(2, true));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(3, false));

        Assert.Equal([true, false], heard);
        Assert.Equal("1:3", dialog.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task AValueThatIsNotAToggleIsIgnored()
    {
        int closes = 0;
        var cut = Render(p => p.Add(d => d.Open, true).Add(d => d.OnClose, () => closes++));
        var dialog = cut.Find("dialog");

        await dialog.TriggerEventAsync("onfloverlaytoggle", new ChangeEventArgs { Value = "closed" });
        await dialog.TriggerEventAsync("onfloverlaytoggle", new ChangeEventArgs { Value = JsonSerializer.SerializeToElement(new { sequence = "1", open = false }) });

        Assert.Equal("1:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(0, closes);
    }

    public void Dispose() => _context.Dispose();

    private sealed class Host : ComponentBase
    {
        [Parameter] public bool Open { get; set; }
        [Parameter] public bool Refuse { get; set; }

        public List<bool> Heard { get; } = [];
        public int Closes { get; private set; }

        public void Set(bool open)
        {
            Open = open;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlDrawer>(0);
            builder.AddAttribute(1, "id", "bound");
            builder.AddAttribute(2, nameof(FlDrawer.Title), "Publish settings");
            builder.AddAttribute(3, nameof(FlDrawer.Open), Open);
            builder.AddAttribute(4, nameof(FlDrawer.OpenChanged), EventCallback.Factory.Create<bool>(this, OnOpenChanged));
            builder.AddAttribute(5, nameof(FlDrawer.OnClose), EventCallback.Factory.Create(this, () => Closes++));
            builder.CloseComponent();
        }

        private void OnOpenChanged(bool open)
        {
            Heard.Add(open);
            if (open || !Refuse)
            {
                Open = open;
            }
        }
    }

    private sealed class FrenchTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Close ? "Fermer" : null;
    }
}
