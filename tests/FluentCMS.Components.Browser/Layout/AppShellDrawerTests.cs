using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// The navigation of a narrow shell is the drawer of the library. What the shell had before it stays in AppShellTests.
public sealed class AppShellDrawerTests(GalleryFixture gallery)
{
    private const string Drawer = "#shell-drawer";
    private const string Menu = ".fl-app-shell__menu";
    private const string Close = "#shell-drawer .fl-drawer__close";

    private static readonly GalleryOptions Narrow = new() { Width = 320, Height = 700 };

    private static Task<IJSHandle> ScriptLoadedAsync(IPage page) => page.WaitForFunctionAsync(
        "() => performance.getEntriesByType('resource').some(entry => /FluentCMS\\.Components(\\.\\w+)?\\.lib\\.module\\.js/.test(entry.name) && entry.responseEnd > 0)");

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    // Follows the link of the drawer to the page it is on. In static rendering that is an enhanced navigation, and when it
    // lands the page is brought to the markup of the server, where every overlay is closed: wait for it, as a reader does.
    private static async Task FollowTheLinkToThisPageAsync(IPage page, RenderMode mode, Func<ILocator, Task> follow)
    {
        if (mode == RenderMode.Static)
        {
            await page.EvaluateAsync("() => { window.landed = new Promise(done => Blazor.addEventListener('enhancedload', done)); }");
        }
        await follow(page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('App shell'))"));
        if (mode == RenderMode.Static)
        {
            await page.EvaluateAsync("() => window.landed");
        }
    }

    // One lap of Tab from the top of the page: what took focus, in order. In Firefox and in the WebKit build a dialog that
    // is drawn while it is closed is a stop itself, so the sidebar is one there, on this markup and on the plain dialog
    // the shell had before.
    private static async Task<List<string>> TabOrderAsync(IPage page)
    {
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        List<string> stops = [];
        for (int press = 0; press < 150; press++)
        {
            await keys.TabAsync();
            string stop = await page.EvaluateAsync<string>("""
                () => {
                  const el = document.activeElement;
                  if (!el || el === document.body) return 'page';
                  const name = el.id ? '#' + el.id : el.localName + '.' + el.className + ' ' + (el.getAttribute('href') ?? '') + ' ' + el.textContent.trim().slice(0, 30);
                  return (el.checkVisibility() ? '' : 'hidden ') + name;
                }
                """);
            // Past the last stop Tab goes to the browser's own interface: the page has no focus, or, in Firefox, the last
            // element stays the active one.
            if (press > 0 && (stop == stops[0] || stop == "page" || stop == stops[^1]))
            {
                break;
            }
            stops.Add(stop);
        }
        return stops;
    }

    [Theory]
    [ModeData]
    public async Task TheNarrowNavigationIsTheDrawerOfTheLibraryWithItsTitleAndOpensOnItsCloseButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Drawer);

        await Expect(drawer).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"^fl-drawer fl-drawer--start fl-app-shell__drawer$"));
        await PressOnAsync(page, Menu);
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Navigation", Exact = true, Level = 2 })).ToBeVisibleAsync();
        await keys.AssertFocusAsync(Close);
        await keys.AssertFocusNameAsync("Close navigation");
        Assert.True(await Overlay.IsInertAsync(page.Locator("#shell-search-input")), "The page behind the drawer takes focus.");

        // The links follow the close button, each once, and Tab does not leave the drawer.
        await keys.TabAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => !!document.activeElement.closest('#shell-nav')"));
        await Overlay.AssertTabStaysInsideAsync(page, Drawer, 30);

        // The navigation fills the drawer under its header and scrolls in itself.
        var header = await page.Locator($"{Drawer} > .fl-drawer__header").BoundingBoxAsync() ?? throw new InvalidOperationException("The header has no box.");
        var nav = await page.Locator("#shell-nav").BoundingBoxAsync() ?? throw new InvalidOperationException("The navigation has no box.");
        var box = await drawer.BoundingBoxAsync() ?? throw new InvalidOperationException("The drawer has no box.");
        Assert.Equal(header.Y + header.Height, nav.Y, 1.0);
        Assert.Equal(box.Width, nav.Width, 2.0);
        Assert.Equal(box.Y + box.Height, nav.Y + nav.Height, 1.0);
    }

    [Theory]
    [ModeData]
    public async Task WithTheKeyboardTheDrawerOpensGoesToAPageClosesAndOpensAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow);
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Drawer);

        await PressOnAsync(page, Menu);
        await Expect(drawer).ToBeVisibleAsync();
        // The link to this page: the document stays, and the drawer must not stay open over it.
        await FollowTheLinkToThisPageAsync(page, mode, async link =>
        {
            await link.FocusAsync();
            await keys.PressAsync("Enter");
        });
        await Expect(drawer).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(drawer));
        await Expect(page.Locator("main h1")).ToHaveTextAsync("App shell");
        await keys.AssertFocusAsync(Menu);
        Assert.False(await Overlay.IsInertAsync(page.Locator("#shell-search-input")), "The page stayed inert after the link was followed.");
        Assert.Equal(1, await page.Locator("nav[aria-label='Gallery pages']").CountAsync());
        Assert.Equal(1, await page.Locator("#shell-nav [aria-current=page]").CountAsync());

        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync(Close);
        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);

        await keys.PressAsync("Space");
        await Expect(drawer).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);
    }

    // A press gives a button no focus in WebKit: focus comes back to the menu button through the script.
    [Theory]
    [ModeData]
    public async Task WithThePointerTheDrawerOpensGoesToAPageClosesAndOpensAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow);
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Drawer);
        ILocator menu = page.Locator(Menu);

        await menu.ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await FollowTheLinkToThisPageAsync(page, mode, link => link.ClickAsync());
        await Expect(drawer).ToBeHiddenAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("App shell");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement !== document.body && document.activeElement.checkVisibility()"));
        Assert.Equal(1, await page.Locator("#shell-nav [aria-current=page]").CountAsync());

        await menu.ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await page.Locator(Close).ClickAsync();
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);

        await menu.ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        // The page beside the drawer is the backdrop.
        await page.Mouse.ClickAsync(312, 400);
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);

        await menu.ClickAsync();
        await Expect(drawer).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);
    }

    [Theory]
    [ModeData]
    public async Task WideningWhileTheDrawerIsOpenLeavesOneTabSequenceAndARegionThatScrollsAndTakesFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Drawer);

        await PressOnAsync(page, Menu);
        await Expect(drawer).ToBeVisibleAsync();
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").FocusAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));

        await page.SetViewportSizeAsync(1280, 800);

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusNameAsync("Card");
        // The script moves focus for an overlay that closed; this one became the sidebar and focus is still in it.
        await Overlay.SettledAsync(page);
        await keys.AssertFocusNameAsync("Card");

        // The drawer is the sidebar: no header, no close button, no backdrop, and it does not lie over the page.
        await Expect(page.Locator($"{Drawer} > .fl-drawer__header")).ToBeHiddenAsync();
        await Expect(page.Locator(Close)).ToBeHiddenAsync();
        await Expect(page.Locator(Menu)).ToBeHiddenAsync();
        var side = await drawer.BoundingBoxAsync() ?? throw new InvalidOperationException("The sidebar has no box.");
        var main = await page.Locator("#shell-main").BoundingBoxAsync() ?? throw new InvalidOperationException("The main region has no box.");
        Assert.Equal(0, side.X, 1.0);
        Assert.Equal(256, side.Width, 1.0);
        Assert.True(main.X >= side.X + side.Width, $"The main region starts at {main.X}, under the sidebar that ends at {side.X + side.Width}.");
        Assert.Equal("none", await drawer.EvaluateAsync<string>("el => getComputedStyle(el).translate"));
        Assert.Equal("none", await drawer.EvaluateAsync<string>("el => getComputedStyle(el).boxShadow"));

        // The page behind is not inert: it takes focus, a press and the wheel.
        Assert.False(await Overlay.IsInertAsync(page.Locator("#shell-search-input")), "The page is inert after the release.");
        await page.Mouse.MoveAsync(700, 400);
        await page.Mouse.WheelAsync(0, 400);
        await page.WaitForFunctionAsync("() => document.querySelector('#shell-main').scrollTop > 0");
        await page.Locator("#shell-main").EvaluateAsync("el => { el.scrollTop = 0; }");

        // One lap of Tab: every stop can be seen, none comes twice, and each link of the navigation is in it once.
        List<string> stops = await TabOrderAsync(page);
        Assert.DoesNotContain(stops, stop => stop.StartsWith("hidden ", StringComparison.Ordinal));
        Assert.True(stops.Count == stops.Distinct().Count(), "A stop comes twice in one lap of Tab: " + string.Join(" | ", stops));
        // The WebKit build for Windows leaves links out of the Tab order.
        if (RunSettings.Browser != "webkit")
        {
            Assert.Single(stops, stop => stop.EndsWith(" Card", StringComparison.Ordinal));
        }
        Assert.DoesNotContain(stops, stop => stop.Contains("fl-drawer__close", StringComparison.Ordinal) || stop.Contains("fl-app-shell__menu", StringComparison.Ordinal));
        Assert.Equal(1, await page.Locator("nav[aria-label='Gallery pages']").CountAsync());
        Assert.Equal(1, await page.Locator("#shell-nav [aria-current=page]").CountAsync());
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Gallery pages" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "App shell", Exact = true }).And(page.Locator("[aria-current=page]"))).ToHaveCountAsync(1);

        // Narrow again: the sidebar leaves at once, with no slide, and the drawer works as the first time.
        await page.SetViewportSizeAsync(320, 700);
        await Expect(page.Locator(Menu)).ToBeVisibleAsync();
        Assert.Equal(0, await drawer.EvaluateAsync<int>("el => el.getAnimations().length"));
        await Expect(page.Locator("#shell-nav")).ToBeHiddenAsync();
        await PressOnAsync(page, Menu);
        Assert.True(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync(Close);
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Menu);
    }

    // A smaller root text size moves the 48rem breakpoint under a shell whose width stays: 720 px is narrow at 16 px and
    // wide at 12 px. The drawer must be released as it is when the window grows.
    [Theory]
    [ModeData]
    public async Task ASmallerRootTextSizeThatCrossesTheBreakpointReleasesTheDrawer(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new() { Width = 720, Height = 700 });
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator(Drawer);
        const string ShellWidth = "() => document.querySelector('#shell').clientWidth";

        double width = await page.EvaluateAsync<double>(ShellWidth);
        Assert.InRange(width, 577, 767);
        await PressOnAsync(page, Menu);
        await Expect(drawer).ToBeVisibleAsync();
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").FocusAsync();
        Assert.True(await Overlay.IsModalAsync(drawer));

        await page.EvaluateAsync("() => { document.documentElement.style.fontSize = '12px'; }");

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.Equal(width, await page.EvaluateAsync<double>(ShellWidth));
        Assert.False(await Overlay.IsModalAsync(drawer));
        await Overlay.SettledAsync(page);
        await keys.AssertFocusNameAsync("Card");
        await Expect(page.Locator(Menu)).ToBeHiddenAsync();
        await Expect(page.Locator(Close)).ToBeHiddenAsync();
        Assert.False(await Overlay.IsInertAsync(page.Locator("#shell-search-input")), "The page is inert after the release.");

        // Back to 16 px the shell is narrow again, and the drawer opens as a modal from the menu button.
        await page.EvaluateAsync("() => { document.documentElement.style.fontSize = ''; }");
        await Expect(page.Locator(Menu)).ToBeVisibleAsync();
        await PressOnAsync(page, Menu);
        Assert.True(await Overlay.IsModalAsync(drawer));
        await keys.AssertFocusAsync(Close);
    }

    // An overlay that closed gives focus to the nearest thing around its opener that takes it. A shell inside such a
    // region must not lose focus to it when its drawer becomes the sidebar. The attribute is set by script, so static only.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WideningDoesNotGiveFocusToARegionAroundTheShellThatTakesFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow);
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        KeyboardDriver keys = page.Keys();
        await page.Locator("#shell").EvaluateAsync("shell => { shell.tabIndex = -1; }");

        await PressOnAsync(page, Menu);
        await Expect(page.Locator(Drawer)).ToBeVisibleAsync();
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Table'))").FocusAsync();
        await page.SetViewportSizeAsync(1280, 800);

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        await Overlay.SettledAsync(page);
        await keys.AssertFocusNameAsync("Table");

        // The same region does take focus for a drawer that closed while narrow and whose menu button is gone.
        await page.SetViewportSizeAsync(320, 700);
        await PressOnAsync(page, Menu);
        await Expect(page.Locator(Drawer)).ToBeVisibleAsync();
        await page.Locator(Menu).EvaluateAsync("menu => { menu.disabled = true; }");
        await keys.PressAsync("Escape");
        await Expect(page.Locator(Drawer)).ToBeHiddenAsync();
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync("#shell");
    }

    // The markup is the same in every mode (AppShellPrerenderTests), and the slide is the stylesheet's.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheDrawerSlidesInFromTheStartInBothDirectionsClosesAtOnceAndIsStillUnderReducedMotion(RenderMode mode)
    {
        const string slide = """
            async () => {
              const drawer = document.querySelector('#shell-drawer');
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
              await new Promise(done => requestAnimationFrame(done));
              return [moving, first, last, drawer.getAnimations().length, drawer.checkVisibility() ? 1 : 0];
            }
            """;

        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow with { Direction = direction });
            IPage page = sample.Page;
            bool leftToRight = direction == "ltr";

            double[] moved = await page.EvaluateAsync<double[]>(slide);
            Assert.True(moved[0] > 0, $"{direction}: the drawer did not move.");
            // The start is the left in left to right and the right in right to left: it comes from beyond that edge.
            Assert.True(leftToRight ? moved[1] < moved[2] : moved[1] > moved[2], $"{direction}: the drawer went from {moved[1]} to {moved[2]}.");
            Assert.Equal(leftToRight ? 0 : 320 - 256, moved[2], 1.0);
            // Closed, it is gone at once: the closed dialog is also the sidebar, and must not slide when the shell narrows.
            Assert.Equal(0, moved[3]);
            Assert.Equal(0, moved[4]);

            await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
            double[] still = await page.EvaluateAsync<double[]>(slide);
            Assert.Equal(0, still[0]);
            Assert.Equal(still[2], still[1]);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ForcedColoursKeepTheEdgeAndTheHeaderOfTheNarrowDrawer(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", Narrow with { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator drawer = page.Locator(Drawer);

        await PressOnAsync(page, Menu);
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer).ToHaveCSSAsync("border-inline-end-style", "solid");
        Assert.NotEqual("0px", await drawer.EvaluateAsync<string>("el => getComputedStyle(el).borderInlineEndWidth"));
        await Expect(page.Locator($"{Drawer} > .fl-drawer__header")).ToHaveCSSAsync("border-bottom-style", "solid");
        Assert.NotEqual("none", await page.Locator(Close).EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
    }
}
