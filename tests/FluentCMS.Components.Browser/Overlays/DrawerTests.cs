using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class DrawerTests(GalleryFixture gallery)
{
    private const string Edit = "#drawer-edit";
    private const string EditOpen = "#drawer-edit-open";
    private const string Places = "#drawer-places";
    private const string PlacesOpen = "#drawer-places-open";
    private const string Bound = "#drawer-bound";
    private const string Model = "#drawer-bound-model";
    private const string Entry = "#drawer-entry";
    private const string EntryOpen = "#drawer-entry-open";
    private const string EntryCancel = "#drawer-entry-cancel";
    private const string Discard = "#drawer-discard";

    // The script of the package is a module that Blazor loads after the page is shown. Where a press gives a button
    // no focus, focus comes back through it.
    private static Task<IJSHandle> ScriptLoadedAsync(IPage page) => page.WaitForFunctionAsync(
        "() => performance.getEntriesByType('resource').some(entry => /FluentCMS\\.Components(\\.\\w+)?\\.lib\\.module\\.js/.test(entry.name) && entry.responseEnd > 0)");

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    // Opens the drawer, waits for it to arrive and reports where it started and where it came to rest.
    private const string Slide = """
        async selector => {
          const drawer = document.querySelector(selector);
          // The event says that a slide started, however long a frame takes on a busy machine.
          let moving = 0;
          const count = event => { if (event.target === drawer && event.propertyName === 'translate') moving++; };
          drawer.addEventListener('transitionrun', count);
          drawer.showModal();
          const first = drawer.getBoundingClientRect().x;
          await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
          await Promise.all(drawer.getAnimations().map(animation => animation.finished));
          const last = drawer.getBoundingClientRect().x;
          drawer.removeEventListener('transitionrun', count);
          drawer.close();
          return [moving, first, last];
        }
        """;

    [Theory]
    [ModeData]
    public async Task TheKeyboardOpensTheDrawerAsAModalOnItsFirstFieldAndEveryCloseGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Edit);

        await PressOnAsync(page, EditOpen);
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync("#drawer-edit-name");
        Assert.True(await Overlay.IsInertAsync(page.Locator(PlacesOpen)), "The page behind the modal drawer takes focus.");
        await Overlay.AssertTabStaysInsideAsync(page, Edit);

        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync(EditOpen);
        Assert.False(await Overlay.IsInertAsync(page.Locator(PlacesOpen)), "The page stayed inert after the drawer closed.");

        // It opens again, and the close button and a button of the footer close it from the keyboard.
        await keys.PressAsync("Space");
        await Expect(drawer).ToBeVisibleAsync();
        await PressOnAsync(page, $"{Edit} .fl-drawer__close");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);

        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeVisibleAsync();
        await PressOnAsync(page, "#drawer-edit-cancel", "Space");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);
    }

    // A press gives a button no focus in WebKit, so there the browser has no opener to go back to.
    [Theory]
    [ModeData]
    public async Task AfterAPointerOpeningEveryWayToCloseGivesFocusToTheButtonThatOpened(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Edit);

        await page.Locator(EditOpen).ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);

        await page.Locator(EditOpen).ClickAsync();
        await drawer.Locator(".fl-drawer__close").ClickAsync();
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);

        await page.Locator(EditOpen).ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        // On the backdrop: the drawer is at the end, and the start of the view is the page behind it.
        await page.Mouse.ClickAsync(8, 400);
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);

        await page.Locator(EditOpen).ClickAsync();
        await page.Locator("#drawer-edit-save").ClickAsync();
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EditOpen);
    }

    [Theory]
    [ModeData]
    public async Task ADrawerWithNoFieldOpensOnItsCloseButtonAndItsLinksFollow(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Places);

        await PressOnAsync(page, PlacesOpen);
        await Expect(drawer).ToBeVisibleAsync();
        await keys.AssertFocusAsync($"{Places} .fl-drawer__close");
        await keys.AssertFocusNameAsync("Close");
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Places" })).ToHaveCountAsync(1);
        // The WebKit build for Windows leaves links out of the Tab order.
        if (RunSettings.Browser != "webkit")
        {
            await keys.TabAsync();
            await keys.AssertFocusNameAsync("Drawer");
        }

        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(PlacesOpen);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheDrawerOpensHoldsFocusClosesAndGivesFocusBack(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/drawer").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Edit);

        await PressOnAsync(page, EditOpen);
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(page.Locator("#drawer-edit-name")).ToBeFocusedAsync();
        await Overlay.AssertTabStaysInsideAsync(page, Edit);
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(page.Locator(EditOpen)).ToBeFocusedAsync();

        await keys.PressAsync("Enter");
        await page.Locator("#drawer-edit-cancel").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(page.Locator(EditOpen)).ToBeFocusedAsync();
    }

    // The markup is the same in every mode (DrawerPrerenderTests), and the place of a drawer is the stylesheet's.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheEndAndTheStartAreLogicalSidesAndChangePlacesInRightToLeft(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { Direction = direction, ReducedMotion = true });
            IPage page = sample.Page;
            bool leftToRight = direction == "ltr";

            await page.Locator(EditOpen).ClickAsync();
            var end = await page.Locator(Edit).BoundingBoxAsync() ?? throw new InvalidOperationException("The drawer has no box.");
            Assert.Equal(480, end.Width, 1.0);
            Assert.Equal(800, end.Height, 1.0);
            Assert.Equal(leftToRight ? 1280 - 480 : 0, end.X, 1.0);
            // The edge towards the page carries the border.
            Assert.NotEqual("0px", await page.Locator(Edit).EvaluateAsync<string>("el => getComputedStyle(el).borderInlineStartWidth"));
            await page.Keyboard.PressAsync("Escape");

            await page.Locator(PlacesOpen).ClickAsync();
            var start = await page.Locator(Places).BoundingBoxAsync() ?? throw new InvalidOperationException("The drawer has no box.");
            Assert.Equal(320, start.Width, 1.0);
            Assert.Equal(leftToRight ? 0 : 1280 - 320, start.X, 1.0);
            // The close button is at the end of the header, on the side away from where the title starts.
            var close = await page.Locator($"{Places} .fl-drawer__close").BoundingBoxAsync() ?? throw new InvalidOperationException("The close button has no box.");
            var title = await page.Locator($"{Places} .fl-drawer__title").BoundingBoxAsync() ?? throw new InvalidOperationException("The title has no box.");
            Assert.True(leftToRight ? close.X > title.X : close.X < title.X, $"{direction}: the close button is at {close.X} and the title at {title.X}.");
            await page.Keyboard.PressAsync("Escape");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheSizesAreTwentyThirtyAndFortyRemAndTheBodyScrollsBetweenTheHeaderAndTheFooter(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;

        foreach ((string name, int width) in new[] { ("small", 320), ("medium", 480), ("large", 640) })
        {
            await page.Locator($"#drawer-{name}-open").ClickAsync();
            var box = await page.Locator($"#drawer-{name}").BoundingBoxAsync() ?? throw new InvalidOperationException("The drawer has no box.");
            Assert.Equal(width, box.Width, 1.0);
            if (name != "large")
            {
                await page.Keyboard.PressAsync("Escape");
            }
        }

        // The long text scrolls in the body alone.
        Assert.True(await page.Locator("#drawer-large .fl-drawer__body").EvaluateAsync<bool>("el => el.scrollHeight > el.clientHeight"));
        Assert.True(await page.Locator("#drawer-large").EvaluateAsync<bool>("el => el.scrollHeight <= el.clientHeight"));
        var footer = await page.Locator("#drawer-large .fl-drawer__footer").BoundingBoxAsync() ?? throw new InvalidOperationException("The footer has no box.");
        Assert.Equal(800, footer.Y + footer.Height, 1.0);
        await Expect(page.Locator("#drawer-large .fl-drawer__close")).ToHaveAttributeAsync("aria-label", "Close the large drawer");
        await page.Locator("#drawer-large-done").ClickAsync();
        await Expect(page.Locator("#drawer-large")).ToBeHiddenAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheDrawerSlidesInFromItsOwnSideInBothDirectionsAndAppearsInPlaceUnderReducedMotion(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { Direction = direction });
            IPage page = sample.Page;
            bool leftToRight = direction == "ltr";

            double[] end = await page.EvaluateAsync<double[]>(Slide, Edit);
            Assert.True(end[0] > 0, $"{direction}: the drawer at the end did not move.");
            // The end is the right in left to right: it comes from beyond that edge.
            Assert.True(leftToRight ? end[1] > end[2] : end[1] < end[2], $"{direction}: the drawer at the end went from {end[1]} to {end[2]}.");
            Assert.Equal(leftToRight ? 1280 - 480 : 0, end[2], 1.0);

            double[] start = await page.EvaluateAsync<double[]>(Slide, Places);
            Assert.True(start[0] > 0, $"{direction}: the drawer at the start did not move.");
            Assert.True(leftToRight ? start[1] < start[2] : start[1] > start[2], $"{direction}: the drawer at the start went from {start[1]} to {start[2]}.");
            Assert.Equal(leftToRight ? 0 : 1280 - 320, start[2], 1.0);

            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
            foreach (string selector in new[] { Edit, Places })
            {
                double[] still = await page.EvaluateAsync<double[]>(Slide, selector);
                Assert.Equal(0, still[0]);
                Assert.Equal(still[2], still[1]);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DotNetOpensAndClosesTheDrawerAndHearsOnlyWhatThePageDid(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Bound);
        ILocator model = page.Locator(Model);
        await Expect(model).ToHaveTextAsync("Drawer closed · Changes heard: 0 · Closed by the page: 0");

        await PressOnAsync(page, "#drawer-bound-set");
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        await Expect(model).ToHaveTextAsync("Drawer open · Changes heard: 0 · Closed by the page: 0");

        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Drawer closed · Changes heard: 1 · Closed by the page: 1");
        // .NET opened it with no invoker: the control that had focus is the opener.
        await keys.AssertFocusAsync("#drawer-bound-set");

        await PressOnAsync(page, "#drawer-bound-open");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(model).ToHaveTextAsync("Drawer open · Changes heard: 2 · Closed by the page: 1");
        await page.Locator("#drawer-bound-save").ClickAsync();
        await Expect(drawer).ToBeHiddenAsync();
        // The model closed it: nothing is reported back.
        await Expect(model).ToHaveTextAsync("Drawer closed · Changes heard: 2 · Closed by the page: 1");
        await keys.AssertFocusAsync("#drawer-bound-open");
        Assert.False(await Overlay.IsInertAsync(page.Locator(EditOpen)), "The page stayed inert after .NET closed the drawer.");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostThatRefusesTheCloseShowsTheDrawerAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Bound);
        ILocator model = page.Locator(Model);

        await PressOnAsync(page, "#drawer-bound-open");
        await Expect(model).ToHaveTextAsync("Drawer open · Changes heard: 1 · Closed by the page: 0");
        await PressOnAsync(page, "#drawer-bound-keep", "Space");
        await Expect(page.Locator("#drawer-bound-keep")).ToBeCheckedAsync();

        await keys.PressAsync("Escape");
        await Expect(model).ToHaveTextAsync("Drawer open · Changes heard: 2 · Closed by the page: 1");
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        Assert.True(await page.EvaluateAsync<bool>("selector => document.querySelector(selector).contains(document.activeElement)", Bound));

        await PressOnAsync(page, "#drawer-bound-keep", "Space");
        await Expect(page.Locator("#drawer-bound-keep")).Not.ToBeCheckedAsync();
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Drawer closed · Changes heard: 3 · Closed by the page: 2");
        await keys.AssertFocusAsync("#drawer-bound-open");
    }

    // While it has changes, the drawer is never closed to be shown again: Escape and the backdrop do nothing, and the
    // confirmation over it can be declined with every change in place.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ADrawerWithUnsavedChangesDeclinesDismissalAndAsksBeforeDiscarding(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Entry);
        ILocator discard = page.Locator(Discard);
        ILocator title = page.Locator("#drawer-entry-heading");
        ILocator model = page.Locator("#drawer-entry-model");
        await Expect(model).ToHaveTextAsync("Entry: Quarterly report · No changes · Saved: 0 · Discarded: 0");

        await PressOnAsync(page, EntryOpen);
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await Expect(drawer).ToHaveAttributeAsync("closedby", "any");
        await keys.AssertFocusAsync("#drawer-entry-heading");
        await keys.PressAsync("End");
        await keys.TypeAsync(" draft");
        await Expect(model).ToContainTextAsync("Unsaved changes");
        await Expect(drawer).ToHaveAttributeAsync("closedby", "none");
        await Expect(drawer.Locator(".fl-drawer__close")).ToHaveCountAsync(0);

        await keys.PressAsync("Escape");
        await Overlay.SettledAsync(page);
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync("#drawer-entry-heading");
        await page.Mouse.ClickAsync(8, 400);
        await Overlay.SettledAsync(page);
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("selector => !!document.activeElement?.closest(selector)", Entry), "The backdrop took focus out of the drawer.");
        await Expect(title).ToHaveValueAsync("Quarterly report draft");

        // Cancel asks. Escape in the question declines it, and focus goes back to Cancel in the drawer.
        await keys.TabToAsync(EntryCancel);
        await keys.PressAsync("Enter");
        await Expect(discard).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(discard));
        await Expect(discard).ToHaveRoleAsync(AriaRole.Alertdialog);
        await keys.AssertFocusAsync("#drawer-discard-keep");
        Assert.True(await Overlay.IsInertUnderAnotherModalAsync(title), "The drawer under the question takes focus.");
        await Expect(discard).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await keys.PressAsync("Escape");
        await Expect(discard).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EntryCancel);
        Assert.True(await Overlay.IsModalAsync(drawer));
        await Expect(title).ToHaveValueAsync("Quarterly report draft");

        // Keep editing, by the pointer, declines it as well.
        await page.Locator(EntryCancel).ClickAsync();
        await Expect(discard).ToBeVisibleAsync();
        await Expect(discard).ToHaveAttributeAsync("data-fl-overlay-open", "1:3");
        await page.Locator("#drawer-discard-keep").ClickAsync();
        await Expect(discard).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EntryCancel);
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(title).ToHaveValueAsync("Quarterly report draft");
        // The drawer was never closed and shown again: .NET heard its opening and nothing since.
        await Expect(drawer).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await Expect(model).ToHaveTextAsync("Entry: Quarterly report · Unsaved changes · Saved: 0 · Discarded: 0");

        // Discard closes both, and focus goes back to the button that opened the drawer.
        await keys.PressAsync("Enter");
        await Expect(discard).ToBeVisibleAsync();
        // A person is slower than the task that reports the opening: .NET hears it before the answer.
        await Expect(discard).ToHaveAttributeAsync("data-fl-overlay-open", "1:5");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#drawer-discard-confirm");
        await keys.PressAsync("Enter");
        await Expect(discard).ToBeHiddenAsync();
        await Expect(drawer).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync(EntryOpen);
        await Expect(model).ToHaveTextAsync("Entry: Quarterly report · No changes · Saved: 0 · Discarded: 1");

        // With nothing to lose it is an ordinary drawer again.
        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(title).ToHaveValueAsync("Quarterly report");
        await Expect(drawer).ToHaveAttributeAsync("closedby", "any");
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EntryOpen);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SavingADrawerWithUnsavedChangesClosesItOnceAndGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Entry);
        ILocator model = page.Locator("#drawer-entry-model");

        await page.Locator(EntryOpen).ClickAsync();
        await keys.AssertFocusAsync("#drawer-entry-heading");
        await keys.PressAsync("End");
        await keys.TypeAsync(" Q3");
        await Expect(drawer).ToHaveAttributeAsync("closedby", "none");
        await page.Locator("#drawer-entry-save").ClickAsync();
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EntryOpen);
        await Overlay.SettledAsync(page);
        await Expect(model).ToHaveTextAsync("Entry: Quarterly report Q3 · No changes · Saved: 1 · Discarded: 0");
    }

    // .NET knows what changed, so in static rendering the drawer is an ordinary one.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingTheEntryDrawerIsAnOrdinaryDrawer(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Entry);

        await PressOnAsync(page, EntryOpen);
        await Expect(drawer).ToBeVisibleAsync();
        await keys.TypeAsync("x");
        await Expect(drawer).ToHaveAttributeAsync("closedby", "any");
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(EntryOpen);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingTheInvokerOpensTheBoundDrawerAndTheDotNetButtonsAreDisabled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await Expect(page.Locator("#drawer-bound-set")).ToBeDisabledAsync();
        // A closed drawer has no state here, so an update of the document does not close one that the reader opened.
        Assert.Equal(0, await page.Locator("dialog.fl-drawer[data-fl-overlay-open]").CountAsync());
        await PressOnAsync(page, "#drawer-bound-open");
        await Expect(page.Locator(Bound)).ToBeVisibleAsync();
        await Expect(page.Locator("#drawer-bound-save")).ToBeDisabledAsync();
        await keys.PressAsync("Escape");
        await Expect(page.Locator(Bound)).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#drawer-bound-open");
    }
}
