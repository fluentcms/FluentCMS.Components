using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class PopoverTests(GalleryFixture gallery)
{
    private const string FilterOpen = "#popover-filter-open";
    private const string Filter = "#popover-filter";
    private const string BoundOpen = "#popover-bound-open";
    private const string Bound = "#popover-bound";
    private const string Model = "#popover-bound-model";

    // The script gives a popover button its aria-expanded after it has added its listeners, so the attribute says
    // that a press will be heard. In static mode nothing else waits for the script.
    private static async Task<IPage> ReadyAsync(GalleryPage sample)
    {
        await Expect(sample.Page.Locator(FilterOpen)).ToHaveAttributeAsync("aria-expanded", "false");
        return sample.Page;
    }

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} has no box.");

    [Theory]
    [ModeData]
    public async Task TheKeyboardOpensAPanelThatIsNamedTakesFocusIsNotModalAndGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Filter);
        ILocator button = page.Locator(FilterOpen);

        await PressOnAsync(page, FilterOpen);
        await Expect(popover).ToBeVisibleAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" })).ToBeVisibleAsync();
        Assert.False(await Overlay.IsModalAsync(popover));
        Assert.False(await Overlay.IsInertAsync(page.Locator("#popover-rename-open")), "The page beside an open popover is inert.");
        await keys.AssertFocusAsync("#popover-filter-active");

        // Tab goes through the panel and out of it; it holds no focus.
        foreach (string stop in new[] { "#popover-filter-hold", "#popover-filter-archived", "#popover-filter-owner", "#popover-filter-cancel", "#popover-filter-apply", "#popover-rename-open" })
        {
            await keys.TabAsync();
            await keys.AssertFocusAsync(stop);
        }

        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("#popover-filter-owner").FocusAsync();
        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync(FilterOpen);

        await keys.PressAsync("Space");
        await Expect(popover).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-filter-active");
        await PressOnAsync(page, "#popover-filter-apply");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);
    }

    // A press gives a button no focus in WebKit, so there the script names the opener.
    [Theory]
    [ModeData]
    public async Task AfterAPointerOpeningEveryWayToCloseGivesFocusToTheButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Filter);

        await page.Locator(FilterOpen).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("#popover-filter-cancel").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);

        await page.Locator(FilterOpen).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);

        // A press on no control closes it, and the opener takes focus.
        await page.Locator(FilterOpen).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("main .gallery-lede").ClickAsync(new() { Position = new() { X = 4, Y = 4 } });
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);

        // A press on the button of another popover replaces this one, and that button keeps focus.
        await page.Locator(FilterOpen).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("#popover-rename-open").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await Expect(page.Locator("#popover-rename")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Rename" })).ToBeVisibleAsync();
        await Expect(page.Locator(FilterOpen)).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync("#popover-rename-name");
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync("#popover-rename-open");
    }

    [Theory]
    [ModeData]
    public async Task APopoverWithNoAutofocusLeavesFocusOnItsButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator("#popover-roles");

        await PressOnAsync(page, "#popover-roles-open");
        await Expect(popover).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Roles" })).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-roles-open");
        // The WebKit build for Windows leaves links out of the Tab order.
        if (RunSettings.Browser != "webkit")
        {
            await keys.TabAsync();
            await keys.AssertFocusAsync("#popover-roles a");
        }

        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#popover-roles-open");
    }

    [Theory]
    [ModeData]
    public async Task InsideAModalDialogEscapeClosesThePopoverFirstAndGivesFocusBackInsideTheDialog(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#popover-dialog");
        ILocator note = page.Locator("#popover-dialog-note");

        await page.Locator("#popover-dialog-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-dialog-note-open");
        await keys.PressAsync("Enter");
        await Expect(note).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        Assert.False(await Overlay.IsModalAsync(note));

        await keys.PressAsync("Escape");
        await Expect(note).ToBeHiddenAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-dialog-note-open");

        await page.Locator("#popover-dialog-note-open").ClickAsync();
        await Expect(note).ToBeVisibleAsync();
        await page.Locator("#popover-dialog-note-close").ClickAsync();
        await Expect(note).ToBeHiddenAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-dialog-note-open");

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#popover-dialog-open");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DotNetOpensAndClosesTheBoundPopoverAndHearsOnlyWhatThePageDid(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Bound);
        ILocator invoker = page.Locator(BoundOpen);
        ILocator model = page.Locator(Model);

        await page.Locator("#popover-bound-dotnet").ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        Assert.False(await Overlay.IsModalAsync(popover));
        await Expect(invoker).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(model).ToHaveTextAsync("Popover open · Changes heard: 0 · Links copied: 0");
        // Under its button and along its start edge, as after a press on the button.
        LocatorBoundingBoxResult button = await BoxAsync(invoker);
        LocatorBoundingBoxResult panel = await BoxAsync(popover);
        Assert.InRange(panel.Y - (button.Y + button.Height), 0, 16);
        Assert.InRange(panel.X - button.X, -1, 1);

        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await Expect(invoker).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(model).ToHaveTextAsync("Popover closed · Changes heard: 1 · Links copied: 0");
        await keys.AssertFocusAsync("#popover-bound-dotnet");

        // The browser opens it, and .NET closes it after its own work.
        await invoker.ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await Expect(model).ToHaveTextAsync("Popover open · Changes heard: 2 · Links copied: 0");
        await page.Locator("#popover-bound-copy").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        // A close that the model made is not reported back; a report would come a task after the close.
        await Overlay.SettledAsync(page);
        await Expect(model).ToHaveTextAsync("Popover closed · Changes heard: 2 · Links copied: 1");
        await keys.AssertFocusAsync(BoundOpen);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostThatKeepsItsValueShowsThePopoverAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Bound);
        ILocator model = page.Locator(Model);
        ILocator keep = page.Locator("#popover-bound-keep");

        await PressOnAsync(page, BoundOpen);
        await Expect(popover).ToBeVisibleAsync();
        await Expect(model).ToContainTextAsync("Popover open · Changes heard: 1");
        await keep.CheckAsync();
        await Expect(popover).ToBeVisibleAsync();

        await keys.PressAsync("Escape");
        await Expect(model).ToContainTextAsync("Popover open · Changes heard: 2");
        await Expect(popover).ToBeVisibleAsync();
        await Expect(page.Locator(BoundOpen)).ToHaveAttributeAsync("aria-expanded", "true");

        await keep.UncheckAsync();
        await page.Locator("#popover-bound-cancel").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await Expect(model).ToContainTextAsync("Popover closed · Changes heard: 3");
        await keys.AssertFocusAsync(BoundOpen);
    }

    // In static rendering no one hears the toggle, and the popover is the browser's alone.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingABoundPopoverOpensAndClosesFromItsButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        ILocator popover = page.Locator(Bound);

        // Closed, it carries no state: an update of the document must not close what the reader opened.
        Assert.Null(await popover.GetAttributeAsync("data-fl-overlay-open"));
        await PressOnAsync(page, BoundOpen);
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("#popover-bound-cancel").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await page.Keys().AssertFocusAsync(BoundOpen);
        await Expect(page.Locator(Model)).ToHaveTextAsync("Popover closed · Changes heard: 0 · Links copied: 0");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheFieldsOfAPopoverBindToTheModelOfTheHost(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "popover");
        IPage page = await ReadyAsync(sample);
        ILocator model = page.Locator("#popover-filter-model");

        await page.Locator(FilterOpen).ClickAsync();
        await page.Locator("#popover-filter-archived").CheckAsync();
        await page.Locator("#popover-filter-owner").FillAsync("Ada");
        await page.Locator("#popover-filter-apply").ClickAsync();
        await Expect(page.Locator(Filter)).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Status: Active, On hold, Archived · Owner: Ada");

        await page.Locator(FilterOpen).ClickAsync();
        await page.Locator("#popover-filter-reset").ClickAsync();
        // The action in the header runs .NET and leaves the popover open.
        await Expect(model).ToHaveTextAsync("Status: Active, On hold · Owner: anyone");
        await Expect(page.Locator(Filter)).ToBeVisibleAsync();
    }

    // Below the button along its start edge, or along its end edge for the popover at the end of the row. The edges
    // follow the direction of the text.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ThePanelOpensAlongTheEdgeItIsAlignedToInBothDirections(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "popover", new GalleryOptions { Direction = direction, ReducedMotion = true });
            IPage page = await ReadyAsync(sample);
            // Room below the buttons, so that no panel has to open above.
            await page.Locator("#content").EvaluateAsync("el => el.scrollIntoView({ block: 'start' })");
            foreach ((string opener, string overlay, bool end) in new[] { (FilterOpen, Filter, false), ("#popover-view-open", "#popover-view", true) })
            {
                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(overlay)).ToBeVisibleAsync();
                LocatorBoundingBoxResult button = await BoxAsync(page.Locator(opener));
                LocatorBoundingBoxResult panel = await BoxAsync(page.Locator(overlay));
                Assert.InRange(panel.Y - (button.Y + button.Height), 0, 16);
                // In right to left the start edge is the right one.
                bool leftEdges = end == (direction == "rtl");
                float offset = leftEdges ? panel.X - button.X : panel.X + panel.Width - (button.X + button.Width);
                Assert.True(Math.Abs(offset) <= 1, $"{overlay} in {direction} lies {offset} px from the {(leftEdges ? "left" : "right")} edge of its button.");
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator(overlay)).ToBeHiddenAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task APanelWithNoRoomBelowOpensAboveAndANarrowWindowKeepsEveryPanelInView(RenderMode mode)
    {
        await using (GalleryPage sample = await gallery.OpenAsync(mode, "popover", new GalleryOptions { ReducedMotion = true, Height = 600 }))
        {
            IPage page = await ReadyAsync(sample);
            // The button at the bottom edge of the view.
            await page.Locator(FilterOpen).EvaluateAsync("el => scrollBy(0, el.getBoundingClientRect().bottom - innerHeight + 8)");
            await page.Locator(FilterOpen).ClickAsync();
            await Expect(page.Locator(Filter)).ToBeVisibleAsync();
            LocatorBoundingBoxResult button = await BoxAsync(page.Locator(FilterOpen));
            LocatorBoundingBoxResult panel = await BoxAsync(page.Locator(Filter));
            Assert.InRange(button.Y - (panel.Y + panel.Height), 0, 16);
            Assert.InRange(panel.X - button.X, -1, 1);
        }

        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "popover", new GalleryOptions { Direction = direction, ReducedMotion = true, Width = 320, Height = 640 });
            IPage page = await ReadyAsync(sample);
            foreach ((string opener, string overlay) in new[] { (FilterOpen, Filter), ("#popover-rename-open", "#popover-rename"), ("#popover-roles-open", "#popover-roles"), ("#popover-view-open", "#popover-view") })
            {
                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(overlay)).ToBeVisibleAsync();
                LocatorBoundingBoxResult panel = await BoxAsync(page.Locator(overlay));
                Assert.True(panel.X >= 0 && panel.X + panel.Width <= 320, $"{overlay} in {direction} spans {panel.X} to {panel.X + panel.Width} of 320 pixels.");
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator(overlay)).ToBeHiddenAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AfterAnEnhancedNavigationToThePageThePopoverWorks(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tokens");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        await page.EvaluateAsync("() => Blazor.addEventListener('enhancedload', () => window.sawEnhancedLoad = true)");
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Popover" }).ClickAsync();
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        await ReadyAsync(sample);

        await page.Locator(FilterOpen).ClickAsync();
        await Expect(page.Locator(Filter)).ToBeVisibleAsync();
        await Expect(page.Locator(FilterOpen)).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("Escape");
        await Expect(page.Locator(Filter)).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);
    }

    // What the browser does alone: everything but aria-expanded, the opener after a press in WebKit, and the bound state.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptThePopoverOpensIsNamedAndGivesFocusBackAfterAKeyboardOpening(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/popover").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Filter);

        await PressOnAsync(page, FilterOpen);
        await Expect(popover).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" })).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#popover-filter-active");
        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(FilterOpen);

        await page.Locator(FilterOpen).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator("#popover-filter-cancel").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        Assert.Null(await page.Locator(FilterOpen).GetAttributeAsync("aria-expanded"));
    }
}
