using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// What the document is when the shell page is reached in other ways than the plain lowercase address, and what a person can do
// with the drawer when no script resizes it.
public sealed class AppShellRouteTests(GalleryFixture gallery)
{
    private static readonly Regex Collapsed = new(@"\bfl-app-shell--collapsed\b");

    // The script of the package is a module that Blazor loads after the page is shown; a click before then reaches nothing.
    private static Task<IJSHandle> ScriptLoadedAsync(IPage page) => page.WaitForFunctionAsync(
        "() => performance.getEntriesByType('resource').some(entry => /FluentCMS\\.Components(\\.\\w+)?\\.lib\\.module\\.js/.test(entry.name) && entry.responseEnd > 0)");

    // The address that a switch leads to, not the load of its page: what a test reads next waits for itself. On a slow runner
    // the address had changed and the load had not come after 30 seconds, three times in one hour.
    private static Task AddressAsync(IPage page, Regex address) => page.WaitForURLAsync(address, new() { WaitUntil = WaitUntilState.Commit });

    private static Task<bool> IsModalAsync(IPage page) => page.EvaluateAsync<bool>("() => document.querySelector('#shell-drawer').matches(':modal')");

    [Theory]
    [ModeData(Pages = ["App-Shell", "APP-SHELL?q=a", "app-shell/", "App-Shell/?rail=1"])]
    public async Task TheRouteMatchesWithoutRegardToCaseOrASlashAndTheDocumentHasOneOfEverything(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path);
        IPage page = sample.Page;

        // The frame of the gallery is not drawn around the shell: no second header, no second main, no second marker.
        await Expect(page.Locator("main")).ToHaveCountAsync(1);
        await Expect(page.Locator("main")).ToHaveIdAsync("shell-main");
        await Expect(page.GetByRole(AriaRole.Banner)).ToHaveCountAsync(1);
        // The header of the drawer is a part of its dialog, not a header of the page.
        await Expect(page.Locator("header:not(.fl-drawer__header)")).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-render-mode]")).ToHaveCountAsync(1);
        await Expect(page.Locator(".gallery-header, .gallery-layout, .gallery-main, .gallery-toc")).ToHaveCountAsync(0);
        await Expect(page.Locator("nav[aria-label='Gallery pages']")).ToHaveCountAsync(1);
        string[] duplicated = await page.EvaluateAsync<string[]>("""
            () => { const seen = new Map(); for (const el of document.querySelectorAll('[id]')) seen.set(el.id, (seen.get(el.id) ?? 0) + 1);
                    return [...seen].filter(([, n]) => n > 1).map(([id]) => id); }
            """);
        Assert.Empty(duplicated);
        if (path.Contains("rail=1", StringComparison.Ordinal))
        {
            await Expect(page.Locator("#shell")).ToHaveClassAsync(Collapsed);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAModalDrawerThatTheWindowOutgrewKeepsItsCloseButtonAndAnyClickOutsideDismissesIt(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 320, Height = 700 } });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/app-shell").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page), "The menu button did not open the drawer as a modal.");

        await page.SetViewportSizeAsync(1280, 700);

        // No script releases it, so it is still a modal: it has to stay the drawer, not a sheet over the whole window.
        Assert.True(await IsModalAsync(page), "The window outgrew the drawer and it is not a modal any more with no script.");
        var drawer = await page.Locator("#shell-drawer").BoundingBoxAsync();
        Assert.NotNull(drawer);
        Assert.InRange(drawer.Width, 200, 272);
        await Expect(page.Locator("#shell-drawer .fl-drawer__close")).ToBeVisibleAsync();
        var close = await page.Locator("#shell-drawer .fl-drawer__close").BoundingBoxAsync();
        Assert.NotNull(close);
        Assert.True(close.Width >= 24 && close.Height >= 24, $"The close button is {close.Width} x {close.Height}.");
        // A pointer outside the drawer reaches its backdrop (which belongs to the dialog) and not a control of the page behind.
        string hit = await page.EvaluateAsync<string>("() => { const el = document.elementFromPoint(900, 300); return el.localName + '.' + el.className + ' in drawer=' + !!el.closest('#shell-drawer') + ' control=' + !!el.closest('a, summary, button'); }");
        Assert.True(hit.Contains("control=false", StringComparison.Ordinal), $"A pointer outside the drawer reaches {hit}.");

        await page.Mouse.ClickAsync(900, 300);
        Assert.False(await IsModalAsync(page));
        Assert.False(await page.EvaluateAsync<bool>("() => document.querySelector('#shell-drawer').open"));
        // Dismissed, the same element is the sidebar of the wide shell again, and its links are in reach.
        Assert.True((await page.Locator("#shell-nav").BoundingBoxAsync())!.X < 8, "The navigation is not the sidebar after the drawer was dismissed.");
        await AssertLinkReachableAsync(page, "Card");

        // The close button does it too.
        await page.SetViewportSizeAsync(320, 700);
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        await page.SetViewportSizeAsync(1280, 700);
        await page.Locator("#shell-drawer .fl-drawer__close").ClickAsync();
        Assert.False(await IsModalAsync(page));
        await AssertLinkReachableAsync(page, "Card");

        // A person then follows the link: the one real click of the test, and the document is the one that the link names.
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/card$"));
    }

    // The pointer would reach the link: the browser's own hit test at its centre finds it, or a part of it. A trial click of the driver is
    // not used for this; in WebKit it follows the link.
    private static async Task AssertLinkReachableAsync(IPage page, string label)
    {
        string hit = await page.Locator($"#shell-nav a:has(.fl-navigation__label:text-is('{label}'))").EvaluateAsync<string>("link => { const b = link.getBoundingClientRect(); const el = document.elementFromPoint(b.x + b.width / 2, b.y + b.height / 2); return el && link.contains(el) ? 'link' : (el ? el.localName + '.' + el.className : 'nothing'); }");
        Assert.True(hit == "link", $"A pointer at the centre of the {label} link reaches {hit}.");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AShellThatAnEnhancedNavigationMadeOutOfARetainedNodeStillReleasesTheDrawerWhenItGrowsAndLetsGoOnLeaving(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button", new GalleryOptions { Width = 320, Height = 700 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        var errors = new List<string>();
        page.PageError += (_, message) => errors.Add(message);
        await ScriptLoadedAsync(page);
        // The same document and the same node: an enhanced navigation patches what is there.
        await page.EvaluateAsync("() => { window.__sentinel = 'same document'; document.querySelector('.gallery-layout').__retained = true; }");

        await page.Locator("header.gallery-header nav a[href='app-shell']").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/{mode.Segment()}/app-shell$"));
        await Expect(page.Locator("#shell")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('#shell').__retained === true"), "The shell is not the node that the page had.");
        Assert.Equal("same document", await page.EvaluateAsync<string>("() => window.__sentinel"));

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Button'))").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await page.SetViewportSizeAsync(1280, 700);

        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        await keys.AssertFocusAsync("#shell-nav a[data-same=yes]");

        // Leaving: the node is a plain layout again, resizing does nothing to it and raises nothing; and the way back works.
        await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Button'))").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/{mode.Segment()}/button$"));
        await Expect(page.Locator("#shell")).ToHaveCountAsync(0);
        await page.SetViewportSizeAsync(320, 700);
        await page.SetViewportSizeAsync(1280, 700);
        await page.Locator("header.gallery-header nav a[href='app-shell']").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/{mode.Segment()}/app-shell$"));
        await page.SetViewportSizeAsync(320, 700);
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));
        await page.SetViewportSizeAsync(1280, 700);
        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.Empty(errors);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ChangingTheAppearanceOnThePageKeepsTheSearchTheRailAndTheOtherSettings(RenderMode mode)
    {
        // The address as a person left it: a search that needs encoding, the rail, and an appearance.
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        string address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/app-shell?q=a%20b%26c%3Dd&rail=1&density=compact").AbsoluteUri;
        Assert.True((await page.GotoAsync(address))?.Ok);
        await Expect(page.Locator("#shell-search-result")).ToContainTextAsync("a b&c=d");
        await Expect(page.Locator("#shell")).ToHaveClassAsync(Collapsed);

        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = "Dark", Exact = true }).ClickAsync();

        await AddressAsync(page, new Regex("theme=dark"));
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal("a b&c=d", query["q"]);
        Assert.Equal("1", query["rail"]);
        Assert.Equal("compact", query["density"]);
        Assert.Equal("dark", query["theme"]);
        Assert.Equal($"/{mode.Segment()}/app-shell", new Uri(page.Url).AbsolutePath);
        await Expect(page.Locator("#shell-search-result")).ToContainTextAsync("a b&c=d");
        await Expect(page.Locator("#shell-search-input")).ToHaveValueAsync("a b&c=d");
        await Expect(page.Locator("#shell")).ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");

        // A link to another page of the gallery carries the appearance, not this page's search or rail.
        string other = (await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").GetAttributeAsync("href"))!;
        Assert.DoesNotContain("q=", other, StringComparison.Ordinal);
        Assert.DoesNotContain("rail=", other, StringComparison.Ordinal);
        Assert.Contains("density=compact", other, StringComparison.Ordinal);
        Assert.Contains("theme=dark", other, StringComparison.Ordinal);

        // Back to the default of one setting: it leaves the address, the rest stays.
        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = "Auto", Exact = true }).ClickAsync();
        await AddressAsync(page, new Regex(@"^(?!.*theme=)"));
        query = System.Web.HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal("a b&c=d", query["q"]);
        Assert.Null(query["theme"]);
    }

    [Theory]
    [ModeData]
    public async Task ChangingTheRenderModeOnThePageOpensTheSamePageWithItsSearchAndRail(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell?q=kept&rail=1");
        IPage page = sample.Page;
        RenderMode other = mode == RenderMode.Static ? RenderMode.Server : RenderMode.Static;
        string label = other == RenderMode.Static ? "Static" : "Server";

        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).ClickAsync();

        await AddressAsync(page, new Regex($"/{other.Segment()}/app-shell"));
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal("kept", query["q"]);
        Assert.Equal("1", query["rail"]);
        await Expect(page.Locator("#shell-search-result")).ToContainTextAsync("kept");
        await Expect(page.Locator("#shell")).ToHaveClassAsync(Collapsed);
        await Expect(page.Locator($"[data-render-mode='{other.Segment()}']")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData]
    public async Task TheBreakpointIsTheContentBoxOfTheShellSoAPaddedShellStaysNarrowUntilItsContentIsWide(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        // 24 px of padding at each inline side: the box is 48 px wider than the content that the container query measures.
        await page.EvaluateAsync("() => { const s = document.querySelector('#shell'); s.style.boxSizing = 'content-box'; s.style.paddingInline = '24px'; s.style.inlineSize = '760px'; }");
        await Expect(page.Locator(".fl-app-shell__menu")).ToBeVisibleAsync();
        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        Assert.True(await IsModalAsync(page));

        // 750 px of content is narrow by the query, and its padding box (798 px) is wider than 48 rem: the drawer stays.
        await page.EvaluateAsync("() => { document.querySelector('#shell').style.inlineSize = '750px'; }");
        await page.WaitForTimeoutAsync(400);
        Assert.True(await IsModalAsync(page), "The drawer was released while the menu button still shows.");
        await Expect(page.Locator(".fl-app-shell__menu")).ToBeVisibleAsync();

        // 800 px of content is wide by the query: the menu button is gone and the modality with it.
        await page.EvaluateAsync("() => { document.querySelector('#shell').style.inlineSize = '800px'; }");
        await page.WaitForFunctionAsync("() => !document.querySelector('#shell-drawer').open");
        Assert.False(await IsModalAsync(page));
        await Expect(page.Locator(".fl-app-shell__menu")).ToBeHiddenAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server, RenderMode.Wasm)]
    public async Task TheMarkOfTheRenderModeIsTheOneThatIsInForce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;

        await Expect(page.Locator("[data-render-mode]")).ToHaveAttributeAsync("data-render-mode", mode.Segment());
        await Expect(page.Locator("[data-render-mode]")).ToHaveAttributeAsync("data-interactive", mode.IsInteractive() ? "true" : "false");
        // The switches mark the same mode as current.
        await Expect(page.Locator(".gallery-shell-switches [aria-label='Render mode'] [aria-current]")).ToHaveCountAsync(1);
        string expected = mode switch { RenderMode.Static => "Static", RenderMode.Server => "Server", _ => "WebAssembly" };
        await Expect(page.Locator(".gallery-shell-switches [aria-label='Render mode'] [aria-current]")).ToHaveTextAsync(expected);
    }

    [Fact]
    public async Task TheDesktopSidebarAndTheOpenDrawerAreInThePlatformAccessibilityTreeOnceEach()
    {
        Assert.SkipUnless(AxTree.Available, "The platform tree is read with the DevTools protocol, which Chromium has.");
        foreach (bool script in new[] { true, false })
        {
            await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = script, ViewportSize = new() { Width = 1280, Height = 700 } });
            IPage page = await context.NewPageAsync();
            Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, "static/app-shell").AbsoluteUri))?.Ok);
            // Settled: the sidebar has its width and its links are laid out.
            await page.WaitForFunctionAsync("() => Math.round(document.querySelector('aside.fl-app-shell__sidebar').getBoundingClientRect().width) === 256");
            await Expect(page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))")).ToBeVisibleAsync();

            await AssertCountsAsync(page, dialogs: 1, navigations: 1, cards: 1, $"wide, script {script}");
            if (script)
            {
                await page.SetViewportSizeAsync(320, 700);
                await Expect(page.Locator(".fl-app-shell__menu")).ToBeVisibleAsync();
                await AssertCountsAsync(page, dialogs: 0, navigations: 0, cards: 0, "narrow, closed");
                await page.Locator(".fl-app-shell__menu").FocusAsync();
                await page.Keyboard.PressAsync("Enter");
                await Expect(page.Locator("#shell-nav")).ToBeVisibleAsync();
                await AssertCountsAsync(page, dialogs: 1, navigations: 1, cards: 1, "narrow, open as a modal");
            }
        }
    }

    // The tree follows layout; a bounded number of looks lets it catch up.
    private static async Task AssertCountsAsync(IPage page, int dialogs, int navigations, int cards, string state)
    {
        (int, int, int) actual = default;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            actual = (await AxTree.CountAsync(page, "dialog", "Navigation"), await AxTree.CountAsync(page, "navigation", "Gallery pages"), await AxTree.CountAsync(page, "link", "Card"));
            if (actual == (dialogs, navigations, cards))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"{state}: the platform tree has dialog/navigation/Card link = {actual}, expected ({dialogs}, {navigations}, {cards}).");
    }

    // The settings are read without regard to the case of their names; so a name in another case is the setting, not a page parameter.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ASettingWrittenInAnotherCaseIsReplacedNotCopiedAndOtherParametersStayWhole(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        string address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/App-Shell?q=kept&rail=1&Theme=dark&tag=a&tag=b%20c&density=compact&DIR=rtl").AbsoluteUri;
        Assert.True((await page.GotoAsync(address))?.Ok);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");

        // Every query key of the address, one by one, as written: a duplicated owned key shows here.
        static string[] Keys(string url) => [.. new Uri(url).Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(part => part.Split('=')[0])];

        // The switch to Light: one theme, and it is Light.
        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = "Light", Exact = true }).ClickAsync();
        await AddressAsync(page, new Regex("theme=light", RegexOptions.IgnoreCase));
        Assert.Single(Keys(page.Url), key => key.Equals("theme", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("light", System.Web.HttpUtility.ParseQueryString(new Uri(page.Url).Query)["theme"]);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "light");
        AssertPageParameters(page.Url);

        // Auto: no theme key in any case. Density and direction written in another case are still the settings and are kept once.
        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = "Auto", Exact = true }).ClickAsync();
        await page.WaitForFunctionAsync("() => !/theme=/i.test(location.search)");
        Assert.DoesNotContain(Keys(page.Url), key => key.Equals("theme", StringComparison.OrdinalIgnoreCase));
        Assert.Single(Keys(page.Url), key => key.Equals("density", StringComparison.OrdinalIgnoreCase));
        Assert.Single(Keys(page.Url), key => key.Equals("dir", StringComparison.OrdinalIgnoreCase));
        AssertPageParameters(page.Url);

        // The link to another render mode carries the dark theme once, and every other parameter whole.
        await page.Locator(".gallery-shell-switches").GetByRole(AriaRole.Link, new() { Name = "Dark", Exact = true }).ClickAsync();
        await AddressAsync(page, new Regex("theme=dark", RegexOptions.IgnoreCase));
        string modeLink = (await page.Locator(".gallery-shell-switches [aria-label='Render mode'] a").First.GetAttributeAsync("href"))!;
        string[] modeKeys = [.. modeLink[(modeLink.IndexOf('?') + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries).Select(part => part.Split('=')[0])];
        Assert.Single(modeKeys, key => key.Equals("theme", StringComparison.OrdinalIgnoreCase));
        Assert.Single(modeKeys, key => key.Equals("density", StringComparison.OrdinalIgnoreCase));
        Assert.Single(modeKeys, key => key.Equals("dir", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, modeKeys.Count(key => key == "tag"));
        Assert.Contains("theme=dark", modeLink, StringComparison.Ordinal);

        // A link to another route carries the settings once and none of the page's parameters.
        string other = (await page.Locator("#shell-nav a:has(.fl-navigation__label:text-is('Card'))").GetAttributeAsync("href"))!;
        Assert.DoesNotContain("tag=", other, StringComparison.Ordinal);
        Assert.DoesNotContain("q=", other, StringComparison.Ordinal);

        static void AssertPageParameters(string url)
        {
            var query = System.Web.HttpUtility.ParseQueryString(new Uri(url).Query);
            Assert.Equal("kept", query["q"]);
            Assert.Equal("1", query["rail"]);
            Assert.Equal(["a", "b c"], query.GetValues("tag")!);
        }
    }
}