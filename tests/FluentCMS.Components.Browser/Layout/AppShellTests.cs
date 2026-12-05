using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class AppShellTests(GalleryFixture gallery)
{
    private static readonly Regex Collapsed = new(@"\bfl-app-shell--collapsed\b");
    private static readonly Regex NavCollapsed = new(@"\bfl-navigation--collapsed\b");

    private const string CountExpansions = """
        () => {
          window.__expansions = 0;
          document.addEventListener('fl-navigation-expand', () => window.__expansions++);
        }
        """;

    private static Task<bool> IsModalAsync(IPage page) => page.EvaluateAsync<bool>("() => document.querySelector('#shell-drawer').matches(':modal')");

    private static Task<bool> IsOpenAsync(IPage page) => page.EvaluateAsync<bool>("() => document.querySelector('#shell-drawer').open");

    private static async Task SetWidthAsync(IPage page, int width, int height = 800) => await page.SetViewportSizeAsync(width, height);

    // The script of the package is a module that Blazor loads after the page is shown; a click before then reaches nothing.
    private static Task<IJSHandle> ScriptLoadedAsync(IPage page) => page.WaitForFunctionAsync(
        "() => performance.getEntriesByType('resource').some(entry => /FluentCMS\\.Components(\\.\\w+)?\\.lib\\.module\\.js/.test(entry.name) && entry.responseEnd > 0)");

    [Theory]
    [ModeData]
    public async Task OneMainOneBannerOneNavigationAndNoIdTwiceInTheWholeDocument(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;

        await Expect(page.Locator("main")).ToHaveCountAsync(1);
        await Expect(page.Locator("main")).ToHaveIdAsync("shell-main");
        await Expect(page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Banner)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Complementary)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Gallery pages" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb" })).ToHaveCountAsync(1);
        // Also in the document, hidden or not: the navigation is in it once.
        Assert.Equal(1, await page.Locator("nav[aria-label='Gallery pages']").CountAsync());
        Assert.Equal(1, await page.Locator("#shell-nav").CountAsync());
        string[] duplicated = await page.EvaluateAsync<string[]>("""
            () => { const seen = new Map(); for (const el of document.querySelectorAll('[id]')) seen.set(el.id, (seen.get(el.id) ?? 0) + 1);
                    return [...seen].filter(([, n]) => n > 1).map(([id]) => id); }
            """);
        Assert.Empty(duplicated);
        // A walk through the whole Tab order meets each link of the navigation once.
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        List<string> seen = [];
        for (int i = 0; i < 120; i++)
        {
            await keys.TabAsync();
            // One lap: the walk is over when it is back at the skip link.
            if (i > 0 && await page.EvaluateAsync<bool>("() => document.activeElement.matches('.fl-app-shell__skip')"))
            {
                break;
            }
            string? key = await page.EvaluateAsync<string?>("() => { const a = document.activeElement; return a && a.closest('#shell-nav') && a.tagName === 'A' ? a.getAttribute('href') + ' ' + a.textContent.trim() : null; }");
            if (key is not null)
            {
                seen.Add(key);
            }
        }
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.NotEmpty(seen);
    }

    [Theory]
    [ModeData]
    public async Task KeyboardSkipLinkIsTheFirstStopAndMovesFocusToTheVisibleMainRegion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        await AssertSkipAsync(sample.Page, mode);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheSkipLinkStillMovesFocusToTheMainRegion(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/app-shell?theme=dark").AbsoluteUri))?.Ok);
        await AssertSkipAsync(page, mode);
        // The query of the page is kept: the skip link did not leave the document.
        StringAssert(page.Url, "theme=dark");
    }

    private static void StringAssert(string actual, string expected) => Assert.Contains(expected, actual, StringComparison.Ordinal);

    private static async Task AssertSkipAsync(IPage page, RenderMode mode)
    {
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync(".fl-app-shell__skip");
        var box = await page.Locator(".fl-app-shell__skip").BoundingBoxAsync();
        Assert.NotNull(box);
        Assert.True(box.Width > 40 && box.Height >= 24, $"The skip link is {box.Width} x {box.Height} with focus.");
        string before = page.Url.Split('#')[0];

        await keys.PressAsync("Enter");

        await page.WaitForFunctionAsync("() => location.hash === '#shell-main'");
        Assert.Equal(before, page.Url.Split('#')[0]);
        await keys.AssertFocusAsync("#shell-main");
        Assert.NotEqual("none", await page.Locator("#shell-main").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        Assert.Equal(mode.Segment(), new Uri(page.Url).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)[0]);
    }

    [Theory]
    [ModeData]
    public async Task OpeningAGroupInTheRailExpandsTheSameNavigationAndTheShellAndKeepsFocusOnTheSummary(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell?rail=1");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await ScriptLoadedAsync(page);
        await page.EvaluateAsync(CountExpansions);
        await Expect(page.Locator("#shell")).ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#shell-nav")).ToHaveClassAsync(NavCollapsed);
        Assert.Equal(56, Math.Round((await page.Locator("aside.fl-app-shell__sidebar").BoundingBoxAsync())!.Width));

        await page.Locator("#shell-nav-forms summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#shell")).Not.ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#shell-nav")).Not.ToHaveClassAsync(NavCollapsed);
        await Expect(page.Locator("#shell-nav-forms")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#shell-nav-forms summary[data-same=yes]");
        // The sidebar changes its width over a short transition.
        await page.WaitForFunctionAsync("() => Math.round(document.querySelector('aside.fl-app-shell__sidebar').getBoundingClientRect().width) === 256");
        await page.WaitForTimeoutAsync(300);
        // Static: the script answered once. Live: the host got one request and the script was not involved.
        Assert.Equal(mode == RenderMode.Static ? 1 : 0, await page.EvaluateAsync<int>("() => window.__expansions"));
        if (mode.IsInteractive())
        {
            Assert.Equal("1", await page.Locator("#shell-requests").InnerTextAsync());
        }
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Field");
        Assert.True((await page.Locator("#shell-nav a:has-text('Field') .fl-navigation__label").BoundingBoxAsync())!.Width > 20);
    }

    [Theory]
    [ModeData]
    public async Task BelowTheBreakpointTheMenuButtonOpensTheDrawerAsAModalAndEscapeAndTheCloseButtonGiveFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(".fl-app-shell__menu");

        await Expect(menu).ToBeVisibleAsync();
        await Expect(page.Locator("#shell-nav")).ToBeHiddenAsync();
        Assert.False(await IsOpenAsync(page));
        await menu.FocusAsync();
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#shell-nav")).ToBeVisibleAsync();
        Assert.True(await IsModalAsync(page));
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('#shell-drawer').contains(document.activeElement)"));
        // The page behind it is inert: Tab stays inside the drawer.
        for (int i = 0; i < 40; i++)
        {
            await keys.TabAsync();
            // Past its last control Tab goes on to the browser's own interface, which leaves nothing focused in the page.
            Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body || !!document.activeElement.closest('#shell-drawer')"), "Tab reached the page behind the modal drawer.");
        }

        await keys.PressAsync("Escape");
        Assert.False(await IsOpenAsync(page));
        await keys.AssertFocusAsync(".fl-app-shell__menu");

        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await page.Locator("#shell-drawer .fl-drawer__close").ClickAsync();
        Assert.False(await IsOpenAsync(page));
        await keys.AssertFocusAsync(".fl-app-shell__menu");

        await menu.ClickAsync();
        Assert.True(await IsOpenAsync(page));
        // A click on the backdrop, outside the drawer, closes it.
        await page.Mouse.ClickAsync(312, 400);
        Assert.False(await IsOpenAsync(page));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheNarrowDrawerOpensClosesAndGoesToARealDestination(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 320, Height = 700 } });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/app-shell").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await keys.PressAsync("Escape");
        Assert.False(await IsOpenAsync(page));
        await keys.AssertFocusAsync(".fl-app-shell__menu");

        await keys.PressAsync("Enter");
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").FocusAsync();
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => keys.PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal($"/{mode.Segment()}/card", new Uri(response.Url).AbsolutePath);
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Card");
    }

    [Theory]
    [ModeData]
    public async Task WideningThePageWhileTheDrawerIsOpenReleasesModalityAndFocusStaysOnTheControlThatHadIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Button'))").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        Assert.True(await IsModalAsync(page));

        await SetWidthAsync(page, 1280);

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        await keys.AssertFocusAsync("#shell-nav a[data-same=yes]");
        // The navigation is the sidebar now, once, and the rest of the page is not inert.
        Assert.True((await page.Locator("#shell-nav").BoundingBoxAsync())!.X < 8);
        Assert.Equal(1, await page.Locator("nav[aria-label='Gallery pages']:visible").CountAsync());
        await page.Locator("#shell-search-input").FocusAsync();
        await keys.AssertFocusAsync("#shell-search-input");
        await page.Locator("#shell-main").ClickAsync(new() { Position = new() { X = 400, Y = 20 } });

        // Narrow again: the navigation leaves, and the drawer works as the first time.
        await SetWidthAsync(page, 320, 700);
        await Expect(page.Locator("#shell-nav")).ToBeHiddenAsync();
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await keys.PressAsync("Escape");
        Assert.False(await IsOpenAsync(page));
    }

    [Theory]
    [ModeData]
    public async Task WideningWhileFocusIsOnACloseButtonThatIsHiddenLeavesFocusSomewhereUsable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        await page.Locator("#shell-drawer .fl-drawer__close").FocusAsync();
        // The close event comes a task after the release. Focus must have its place before it, not from it.
        await page.EvaluateAsync("() => window.addEventListener('close', () => { window.focusedBeforeClose = document.activeElement !== document.body; }, { capture: true, once: true })");
        await SetWidthAsync(page, 1280);

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        Assert.True(await page.EvaluateAsync<bool>("() => !!document.activeElement && document.activeElement !== document.body"), "Focus is on the page itself.");
        await page.WaitForFunctionAsync("() => window.focusedBeforeClose !== undefined");
        Assert.True(await page.EvaluateAsync<bool>("() => window.focusedBeforeClose"), "Focus was on the page itself until the close event.");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.checkVisibility()"), "Focus is on something that cannot be seen.");
        await keys.TabAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement !== document.body"));
    }

    [Theory]
    [ModeData]
    public async Task TheShellFollowsItsOwnWidthNotTheWindowAndReleasesTheDrawerWhenItsContainerGrows(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync("() => { document.querySelector('#shell').style.inlineSize = '30rem'; }");

        await Expect(page.Locator(".fl-app-shell__menu")).ToBeVisibleAsync();
        await Expect(page.Locator("#shell-nav")).ToBeHiddenAsync();
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Table'))").FocusAsync();

        await page.EvaluateAsync("() => { document.querySelector('#shell').style.inlineSize = '60rem'; }");

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        await Expect(page.Locator(".fl-app-shell__menu")).ToBeHiddenAsync();
        await Expect(page.Locator("#shell-nav")).ToBeVisibleAsync();
        await keys.AssertFocusNameAsync("Table");
    }

    [Theory]
    [ModeData]
    public async Task FollowingALinkInTheDrawerClosesItAndLeavesFocusSomewhereUsable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await ScriptLoadedAsync(page);

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        // The link to this page: the document stays, and the drawer must not stay open over it.
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('App shell'))").ClickAsync();

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        await Expect(page.Locator("main h1")).ToHaveTextAsync("App shell");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement !== document.body"));
        await page.Locator("#shell-search-input").FocusAsync();
        await keys.AssertFocusAsync("#shell-search-input");
    }

    [Theory]
    [ModeData]
    public async Task TheSearchFormIsARealFormThatComesBackToThePageWithItsQueryAndAppearance(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Theme = "dark", Density = "compact" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        Assert.Equal("GET", (await page.Locator("form[role=search]").GetAttributeAsync("method"))!.ToUpperInvariant());
        await page.Locator("#shell-search-input").FocusAsync();
        await page.Keyboard.TypeAsync("two words");
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => keys.PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);

        Assert.True(response.Ok);
        Uri result = new(response.Url);
        Assert.Equal($"/{mode.Segment()}/app-shell", result.AbsolutePath);
        var query = System.Web.HttpUtility.ParseQueryString(result.Query);
        Assert.Equal("two words", query["q"]);
        Assert.Equal("dark", query["theme"]);
        Assert.Equal("compact", query["density"]);
        await Expect(page.Locator("#shell-search-result")).ToContainTextAsync("two words");
        await Expect(page.Locator("#shell-search-input")).ToHaveValueAsync("two words");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheSearchStillReachesItsResult(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        List<string> seen = [];
        page.Request += (_, request) => seen.Add($"request {request.Method} {request.Url}");
        page.Response += (_, response) => seen.Add($"response {response.Status} {response.Url}");
        page.RequestFailed += (_, request) => seen.Add($"failed {request.Url}: {request.Failure}");
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/app-shell").AbsoluteUri))?.Ok);
        await page.Locator("#shell-search-input").FocusAsync();
        await page.Keyboard.TypeAsync("native");
        // What is submitted is what the input holds, and the focus is on it.
        await Expect(page.Locator("#shell-search-input")).ToHaveValueAsync("native");
        await Expect(page.Locator("#shell-search-input")).ToBeFocusedAsync();

        // The wait is armed before the key: a navigation that commits on the way cannot be missed.
        IResponse response;
        try
        {
            response = await page.RunAndWaitForResponseAsync(
                () => page.Keyboard.PressAsync("Enter"),
                res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame && res.Url.Contains("q=", StringComparison.Ordinal));
        }
        catch (TimeoutException)
        {
            Assert.Fail($"The search was not answered. Address {page.Url}; the input holds '{await page.Locator("#shell-search-input").InputValueAsync()}'.\n{string.Join('\n', seen)}");
            throw;
        }

        Assert.True(response.Ok, $"The search was answered with {response.Status}.");
        Uri result = new(response.Url);
        Assert.Equal($"/{mode.Segment()}/app-shell", result.AbsolutePath);
        Assert.Equal("native", System.Web.HttpUtility.ParseQueryString(result.Query)["q"]);
        await Expect(page.Locator("#shell-search-result")).ToContainTextAsync("native");
        await Expect(page.Locator("#shell-search-input")).ToHaveValueAsync("native");
        Assert.Equal(result.AbsoluteUri, page.Url);
    }
    [Theory]
    [ModeData]
    public async Task ALongHeaderAtThreeHundredTwentyPixelsInRightToLeftAndCompactWrapsInsteadOfCuttingControls(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700, Direction = "rtl", Density = "compact" });
        IPage page = sample.Page;
        await Wcag.AssertNoHorizontalScrollAsync(page);

        string[] outside = await page.Locator("header.fl-app-shell__header *").EvaluateAllAsync<string[]>("""
            els => els.filter(el => el.checkVisibility()).flatMap(el => {
              const r = el.getBoundingClientRect();
              return r.left < -0.5 || r.right > document.documentElement.clientWidth + 0.5 ? [`${el.localName}.${el.className}: ${r.left}..${r.right}`] : [];
            })
            """);
        Assert.Empty(outside);
        // Every control of the header is reachable: nothing is hidden by clipping.
        foreach (string selector in new[] { ".fl-app-shell__menu", "#shell-search-input", "#shell-language", "#shell-tokens" })
        {
            var box = await page.Locator(selector).BoundingBoxAsync();
            Assert.NotNull(box);
            Assert.True(box.Width >= 24 && box.Height >= 24, $"{selector} is {box.Width} x {box.Height}.");
        }
    }

    // A long name beside the avatar of the account is cut, so that the breadcrumb keeps its room, and the account is
    // still named whole (#266). From 64 rem the breadcrumb shows, and the header holds one row.
    [Theory]
    [ModeData]
    public async Task ALongNameAtTheEndOfTheHeaderIsCutAndTheBreadcrumbKeepsItsRoom(RenderMode mode)
    {
        foreach (int width in new[] { 1440, 768 })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = width, Height = 800 });
            IPage page = sample.Page;
            ILocator account = page.Locator("#shell-account");
            await Expect(account).ToHaveAccessibleNameAsync(new Regex(@"^ada\.lindqvist\.editorial-review-team@northwind-traders\.example, Editor"));
            Assert.True(await account.Locator(".fl-avatar__text > span").EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), $"{width}: the name is not cut.");

            string[] faults = await page.Locator("header.fl-app-shell__header").EvaluateAsync<string[]>("""
                header => {
                  const faults = [];
                  const box = header.getBoundingClientRect();
                  for (const el of header.querySelectorAll('*')) {
                    if (!el.checkVisibility()) continue;
                    const r = el.getBoundingClientRect();
                    if (r.left < box.left - 0.5 || r.right > box.right + 0.5) faults.push(`${el.localName}.${el.className} is outside the header`);
                  }
                  for (const level of header.querySelectorAll('.fl-breadcrumb :is(.fl-breadcrumb__current, .fl-breadcrumb__text)')) {
                    if (level.checkVisibility() && level.scrollWidth > level.clientWidth) faults.push(`the level ${level.textContent} is cut`);
                  }
                  const start = header.querySelector(':scope > .fl-app-shell__start'), end = header.querySelector(':scope > .fl-app-shell__end');
                  if (start.checkVisibility() && Math.abs(start.getBoundingClientRect().top - end.getBoundingClientRect().top) > 8) faults.push('the end is on a row of its own');
                  return faults;
                }
                """);
            Assert.True(faults.Length == 0, $"{width}: {string.Join("; ", faults)}");
            if (width >= 1024)
            {
                await Expect(page.Locator(".fl-app-shell__start .fl-breadcrumb")).ToBeVisibleAsync();
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task TheAccessibilityTreeHoldsTheNavigationOnceInTheSidebarAndOnceInTheOpenDrawer(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        // Wide: complementary > dialog (the one element that is the drawer when narrow) > navigation. One of each.
        await Expect(page.GetByRole(AriaRole.Complementary)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Gallery pages" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Card", Exact = true })).ToHaveCountAsync(1);

        await SetWidthAsync(page, 320, 700);
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Gallery pages" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Card", Exact = true })).ToHaveCountAsync(1);
    }
}
