using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Feedback;

public sealed class FlToastRegionTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly ManualTimeProvider _clock = new();

    // The renderer information locks the services, so they are registered first.
    private IFlToastService Interactive(Action<IServiceCollection>? more = null)
    {
        _context.Services.AddSingleton<TimeProvider>(_clock);
        more?.Invoke(_context.Services);
        _context.Services.AddFluentCmsComponents();
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        return _context.Services.GetRequiredService<IFlToastService>();
    }

    private EventCallback Callback(Action action) => EventCallback.Factory.Create(this, action);

    private static string[] Titles(IElement list) => [.. list.QuerySelectorAll(".fl-toast__title").Select(title => title.TextContent)];

    [Fact]
    public void WithNothingInteractiveTheRegionRendersNothingAndNeedsNoService()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

        var cut = _context.Render<FlToastRegion>();

        Assert.Equal("", cut.Markup.Trim());
    }

    [Fact]
    public void ThePrerenderOfAnInteractivePageDrawsTheEmptyRegionAlsoWhenAToastWasRaisedInIt()
    {
        _context.Services.AddFluentCmsComponents();
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        // A page that raises a toast while it is prerendered: its scope ends with the request.
        _context.Services.GetRequiredService<IFlToastService>().Show(new() { Title = "Not loaded", Tone = FlTone.Danger });

        var cut = _context.Render<FlToastRegion>(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer));

        IElement region = cut.Find(".fl-toast-region-home > .fl-toast-region");
        Assert.Equal(["assertive", "polite"], region.Children.Select(list => list.GetAttribute("aria-live")));
        Assert.Empty(cut.FindAll(".fl-toast"));
    }

    [Fact]
    public void ThePrerenderNeedsNoService()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

        var cut = _context.Render<FlToastRegion>(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer));

        Assert.Equal("Notifications", cut.Find(".fl-toast-region").GetAttribute("aria-label"));
    }

    [Fact]
    public void TheRegionIsANamedManualPopoverInItsHomeWithTwoLiveListsThatAreThereBeforeAnyToast()
    {
        Interactive();

        var cut = _context.Render<FlToastRegion>();

        IElement home = cut.Find("div.fl-toast-region-home");
        Assert.Equal(1, home.ChildElementCount);
        IElement region = cut.Find(".fl-toast-region-home > div.fl-toast-region");
        Assert.Equal("fl-toast-region", region.ClassName);
        Assert.Equal("region", region.GetAttribute("role"));
        Assert.Equal("Notifications", region.GetAttribute("aria-label"));
        Assert.Equal("manual", region.GetAttribute("popover"));
        Assert.False(region.HasAttribute("aria-live"));
        Assert.Equal(["assertive", "polite"], region.Children.Select(list => list.GetAttribute("aria-live")));
        Assert.All(region.Children, list =>
        {
            Assert.Equal("fl-toast-region__list", list.ClassName);
            Assert.False(list.HasAttribute("role"));
            Assert.Equal(0, list.ChildElementCount);
        });
    }

    [Theory]
    [InlineData(FlToastPosition.BottomEnd, "fl-toast-region")]
    [InlineData(FlToastPosition.BottomStart, "fl-toast-region fl-toast-region--start")]
    [InlineData(FlToastPosition.TopEnd, "fl-toast-region fl-toast-region--top")]
    [InlineData(FlToastPosition.TopStart, "fl-toast-region fl-toast-region--top fl-toast-region--start")]
    public void PositionSetsOnlyTheClassesOfItsCorner(FlToastPosition position, string classes)
    {
        Interactive();

        var cut = _context.Render<FlToastRegion>(p => p.Add(r => r.Position, position));

        Assert.Equal(classes, cut.Find(".fl-toast-region").ClassName);
    }

    [Fact]
    public void TheHostNamesTheRegionAndItsOwnAttributesCannotUndoTheContract()
    {
        Interactive(services => services.AddSingleton<IFlTextProvider>(new French()));

        var cut = _context.Render<FlToastRegion>(p => p.Add(r => r.AdditionalAttributes, new Dictionary<string, object>
        {
            ["id"] = "toasts", ["class"] = "app-toasts", ["ROLE"] = "log", ["popover"] = "auto", ["aria-live"] = "off",
            ["aria-label"] = "Other", ["data-area"] = "shell",
        }));

        IElement region = cut.Find(".fl-toast-region");
        Assert.Equal("toasts", region.Id);
        Assert.Equal("fl-toast-region app-toasts", region.ClassName);
        Assert.Equal("region", region.GetAttribute("role"));
        Assert.Equal("manual", region.GetAttribute("popover"));
        Assert.False(region.HasAttribute("aria-live"));
        Assert.Equal("shell", region.GetAttribute("data-area"));
        Assert.Equal("Notifications (fr)", region.GetAttribute("aria-label"));

        cut.Render(p => p.Add(r => r.Label, "Messages"));
        Assert.Equal("Messages", cut.Find(".fl-toast-region").GetAttribute("aria-label"));
    }

    [Fact]
    public void WithoutTheServiceOfTheLibraryAnInteractiveRegionSaysWhatIsMissing()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlToastRegion>());

        Assert.Contains("AddFluentCmsComponents()", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithAServiceOfTheHostTheRegionSaysThatItDrawsOnlyTheLibrarysOwn()
    {
        _context.Services.AddSingleton<IFlToastService>(new HostService());
        _context.Services.AddFluentCmsComponents();
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlToastRegion>());

        Assert.Contains("the library's own IFlToastService", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ErrorsGoToTheAssertiveListAndTheRestToThePoliteOneInTheOrderTheyCame()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();

        toasts.Show(new() { Title = "Link copied" });
        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });
        toasts.Show(new() { Title = "Project saved", Tone = FlTone.Success });
        toasts.Show(new() { Title = "Not sent", Tone = FlTone.Danger });

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["Not saved", "Not sent"], Titles(cut.Find("[aria-live=assertive]")));
            Assert.Equal(["Link copied", "Project saved"], Titles(cut.Find("[aria-live=polite]")));
        });
        // A toast is in a live list and is no live region of its own, so it is read once.
        Assert.All(cut.FindAll(".fl-toast"), toast => Assert.False(toast.HasAttribute("role") || toast.HasAttribute("aria-live")));
    }

    [Theory]
    [InlineData(FlTone.Neutral, "fl-toast", false)]
    [InlineData(FlTone.Info, "fl-toast fl-toast--info", true)]
    [InlineData(FlTone.Success, "fl-toast fl-toast--success", true)]
    [InlineData(FlTone.Warning, "fl-toast fl-toast--warning", true)]
    [InlineData(FlTone.Danger, "fl-toast fl-toast--danger", true)]
    public void EveryToneSetsItsClassAndADecorativeIconExceptTheNeutralOne(FlTone tone, string classes, bool icon)
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();

        toasts.Show(new() { Title = "Done", Tone = tone });

        IElement toast = cut.WaitForElement(".fl-toast");
        Assert.Equal(classes, toast.ClassName);
        Assert.Equal(icon ? ["svg", "div", "button"] : ["div", "button"], toast.Children.Select(child => child.LocalName));
        if (icon)
        {
            Assert.Equal("true", toast.QuerySelector(":scope > svg.fl-icon")!.GetAttribute("aria-hidden"));
        }
    }

    [Fact]
    public void AToastOfOneLineHasItsActionBesideTheTextAndACloseButtonNamedByTheTextProvider()
    {
        IFlToastService toasts = Interactive(services => services.AddSingleton<IFlTextProvider>(new French()));
        var cut = _context.Render<FlToastRegion>();

        toasts.Show(new() { Title = "Project deleted", ActionLabel = "Undo", OnAction = Callback(() => { }) });

        IElement toast = cut.WaitForElement(".fl-toast");
        Assert.Equal("Project deleted", toast.QuerySelector(":scope > .fl-toast__content > p.fl-toast__title")!.TextContent);
        Assert.Empty(toast.QuerySelectorAll(".fl-toast__text, .fl-toast__actions"));
        IElement action = toast.QuerySelector(":scope > button.fl-toast__action")!;
        Assert.Equal("fl-button fl-button--s fl-toast__action", action.ClassName);
        Assert.Equal("button", action.GetAttribute("type"));
        Assert.Equal("Undo", action.TextContent);
        IElement close = toast.QuerySelector(":scope > button.fl-toast__close")!;
        Assert.Equal("button", close.GetAttribute("type"));
        Assert.Equal("Fermer", close.GetAttribute("aria-label"));
        Assert.Same(close, toast.LastElementChild);
    }

    [Fact]
    public void AToastWithASecondLineHasItsActionUnderTheTextAndOneThatIsNotDismissibleHasNoCloseButton()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();

        toasts.Show(new()
        {
            Title = "A new version is ready", Text = "Reload the page to use it.", Tone = FlTone.Info,
            ActionLabel = "Reload", OnAction = Callback(() => { }), Dismissible = false,
        });

        IElement toast = cut.WaitForElement(".fl-toast");
        Assert.Equal(["p", "p", "div"], toast.QuerySelector(".fl-toast__content")!.Children.Select(child => child.LocalName));
        Assert.Equal("Reload the page to use it.", toast.QuerySelector("p.fl-toast__text")!.TextContent);
        Assert.Equal("fl-button fl-button--s", toast.QuerySelector(".fl-toast__content > .fl-toast__actions > button")!.ClassName);
        Assert.Empty(toast.QuerySelectorAll(".fl-toast__action, .fl-toast__close"));
    }

    [Fact]
    public void PressingTheActionRunsItOnceAndTakesTheToastAway()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        int undone = 0;
        toasts.Show(new() { Title = "Project deleted", ActionLabel = "Undo", OnAction = Callback(() => undone++) });
        toasts.Show(new() { Title = "Project saved" });

        IElement action = cut.WaitForElement(".fl-toast__action");
        action.Click();

        cut.WaitForAssertion(() => Assert.Equal(["Project saved"], Titles(cut.Find(".fl-toast-region"))));
        Assert.Equal(1, undone);
        Assert.Throws<ElementNotFoundException>(() => cut.Find(".fl-toast__action"));
    }

    [Fact]
    public void TheCloseButtonTakesTheToastAwayAndDoesNotRunItsAction()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        int retried = 0;
        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger, ActionLabel = "Try again", OnAction = Callback(() => retried++) });

        cut.WaitForElement(".fl-toast__close").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".fl-toast")));
        Assert.Equal(0, retried);
    }

    [Fact]
    public void TheRegionRendersAgainWhenTheTimeOfAToastEnds()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        toasts.Show(new() { Title = "Project saved" });
        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".fl-toast").Count));

        _clock.Advance(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() => Assert.Equal(["Not saved"], Titles(cut.Find(".fl-toast-region"))));
    }

    [Theory]
    [InlineData("onpointerenter", "onpointerleave")]
    [InlineData("onfocusin", "onfocusout")]
    public async Task ThePointerAndFocusHoldTheTimeOfAToastUntilTheyLeave(string enter, string leave)
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        toasts.Show(new() { Title = "Project saved" });
        EventArgs args = enter == "onfocusin" ? new FocusEventArgs() : new PointerEventArgs();

        await cut.WaitForElement(".fl-toast").TriggerEventAsync(enter, args);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Single(cut.FindAll(".fl-toast"));

        await cut.Find(".fl-toast").TriggerEventAsync(leave, args);
        _clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Single(cut.FindAll(".fl-toast"));
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".fl-toast")));
    }

    [Fact]
    public void AToastThatStaysSendsNothingForAPointerThatCrossesIt()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });

        IElement toast = cut.WaitForElement(".fl-toast");

        Assert.Throws<MissingEventHandlerException>(() => toast.TriggerEvent("onpointerenter", new PointerEventArgs()));
        Assert.Throws<MissingEventHandlerException>(() => toast.TriggerEvent("onfocusin", new FocusEventArgs()));
    }

    [Fact]
    public async Task OneRegionDrawsTheToastsOfAScopeAndTheNextTakesOverWhenItIsDisposed()
    {
        IFlToastService toasts = Interactive();
        var first = _context.Render<FlToastRegion>();
        var second = _context.Render<FlToastRegion>();
        toasts.Show(new() { Title = "Project saved" });
        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });

        first.WaitForAssertion(() => Assert.Equal(2, first.FindAll(".fl-toast").Count));
        Assert.Empty(second.FindAll(".fl-toast"));
        Assert.NotNull(second.Find(".fl-toast-region"));

        await _context.DisposeComponentsAsync();
        var third = _context.Render<FlToastRegion>();

        third.WaitForAssertion(() => Assert.Equal(["Not saved", "Project saved"], Titles(third.Find(".fl-toast-region"))));
        // The time of the toast ran on while no region drew it.
        _clock.Advance(TimeSpan.FromSeconds(5));
        third.WaitForAssertion(() => Assert.Equal(["Not saved"], Titles(third.Find(".fl-toast-region"))));
    }

    [Fact]
    public void AnAnnouncementIsHiddenTextInTheLiveListOfItsPolitenessWithNoToast()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();

        toasts.Show(new() { Title = "Project saved", Tone = FlTone.Success });
        Assert.True(toasts.Announce("Import half done"));
        Assert.True(toasts.Announce("Import stopped", assertive: true));

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".fl-toast-region__list > *").Count));
        IElement polite = cut.Find("[aria-live=polite]");
        IElement assertive = cut.Find("[aria-live=assertive]");
        Assert.Equal(["fl-toast", "fl-toast-region__announcement"], polite.Children.Select(child => child.ClassList[0]));
        IElement announced = polite.Children[1];
        Assert.Equal("p", announced.LocalName);
        Assert.Equal("fl-toast-region__announcement fl-visually-hidden", announced.ClassName);
        Assert.Equal("Import half done", announced.TextContent);
        Assert.Equal("Import stopped", Assert.Single(assertive.Children).TextContent);
        // Only the toast is drawn: the announcements have no role, no live attribute and nothing to press.
        Assert.Single(cut.FindAll(".fl-toast"));
        Assert.All(cut.FindAll(".fl-toast-region__announcement"), element =>
        {
            Assert.False(element.HasAttribute("role") || element.HasAttribute("aria-live"));
            Assert.Equal(0, element.ChildElementCount);
        });

        _clock.Advance(TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".fl-toast-region__list > *")));
    }

    // The elements are kept across renders by their key; the browser test checks that they are the same nodes.
    [Fact]
    public void AnAnnouncementLeavesByItsOwnTimeAndARenderDoesNotBringItBack()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        toasts.Announce("Import half done");
        _clock.Advance(TimeSpan.FromSeconds(2));
        toasts.Announce("Import done");
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".fl-toast-region__announcement").Count));

        _clock.Advance(TimeSpan.FromSeconds(3));
        cut.Render(p => p.Add(r => r.Position, FlToastPosition.TopEnd));

        cut.WaitForAssertion(() => Assert.Equal("Import done", Assert.Single(cut.FindAll(".fl-toast-region__announcement")).TextContent));
    }

    [Fact]
    public void WithNothingInteractiveAnAnnouncementIsRefusedAndNothingIsDrawn()
    {
        _context.Services.AddFluentCmsComponents();
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        var cut = _context.Render<FlToastRegion>(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer));

        Assert.False(_context.Services.GetRequiredService<IFlToastService>().Announce("Import half done"));

        Assert.Empty(cut.FindAll(".fl-toast-region__list > *"));
    }

    [Fact]
    public void ASecondRegionDrawsNoAnnouncementSoNothingIsReadTwice()
    {
        IFlToastService toasts = Interactive();
        var first = _context.Render<FlToastRegion>();
        var second = _context.Render<FlToastRegion>();

        toasts.Announce("Import half done");

        first.WaitForAssertion(() => Assert.Single(first.FindAll(".fl-toast-region__announcement")));
        Assert.Empty(second.FindAll(".fl-toast-region__list > *"));
    }

    [Fact]
    public void WithALimitTheRegionNeverDrawsMoreAndTheOldestLeaves()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>(p => p.Add(r => r.Limit, 2));

        toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });
        toasts.Show(new() { Title = "Link copied" });
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".fl-toast").Count));
        toasts.Show(new() { Title = "Project saved", Tone = FlTone.Success });

        cut.WaitForAssertion(() => Assert.Equal(["Link copied", "Project saved"], Titles(cut.Find(".fl-toast-region"))));
        // The error was drawn, and so read, when it came: it leaves with nothing to read in its place.
        Assert.Empty(cut.FindAll(".fl-toast-region__announcement"));
    }

    [Fact]
    public void ToastsBeyondTheLimitThatWereNeverDrawnAreStillReadInTheirList()
    {
        IFlToastService toasts = Interactive();
        // One event raises three toasts, and the region renders once after it.
        var cut = _context.Render(builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", Callback(() =>
            {
                toasts.Show(new() { Title = "Not saved", Tone = FlTone.Danger });
                toasts.Show(new() { Title = "Not sent", Tone = FlTone.Danger });
                toasts.Show(new() { Title = "Not published", Tone = FlTone.Danger });
            }));
            builder.CloseElement();
            builder.OpenComponent<FlToastRegion>(2);
            builder.AddComponentParameter(3, nameof(FlToastRegion.Limit), (int?)1);
            builder.CloseComponent();
        });

        cut.Find("button").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Not published"], Titles(cut.Find(".fl-toast-region"))));
        IElement assertive = cut.Find("[aria-live=assertive]");
        Assert.Equal(["Not saved", "Not sent"], assertive.QuerySelectorAll(".fl-toast-region__announcement").Select(element => element.TextContent));
        Assert.Equal(3, assertive.ChildElementCount);
    }

    [Fact]
    public void ALowerLimitTakesTheOldestAwayAndNoneDrawsEveryToast()
    {
        IFlToastService toasts = Interactive();
        var cut = _context.Render<FlToastRegion>();
        toasts.Show(new() { Title = "Link copied" });
        toasts.Show(new() { Title = "Project saved" });
        toasts.Show(new() { Title = "Page saved" });
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".fl-toast").Count));

        cut.Render(p => p.Add(r => r.Limit, 2));

        cut.WaitForAssertion(() => Assert.Equal(["Project saved", "Page saved"], Titles(cut.Find(".fl-toast-region"))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ALimitUnderOneIsRefused(int limit)
    {
        Interactive();

        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlToastRegion>(p => p.Add(r => r.Limit, limit)));

        Assert.Equal("Limit must be 1 or more; omit it to draw every toast.", error.Message);
    }

    public void Dispose() => _context.Dispose();

    private sealed class HostService : IFlToastService
    {
        public long Show(FlToastMessage message) => 0;

        public bool Dismiss(long id) => false;

        public bool Announce(string message, bool assertive = false) => false;
    }

    private sealed class French : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.Close => "Fermer",
            FlText.ToastRegionNotifications => "Notifications (fr)",
            _ => null,
        };
    }
}
