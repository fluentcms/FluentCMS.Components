using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// Who expands a rail when a group is opened in it: the host that is live, else the component, else the script.
public sealed class NavigationHostTests(GalleryFixture gallery)
{
    private static readonly Regex Collapsed = new(@"\bfl-navigation--collapsed\b");

    private const string CountExpansions = """
        () => {
          window.__expansions = 0;
          document.addEventListener('fl-navigation-expand', () => window.__expansions++);
        }
        """;

    private static async Task<double> SideWidthAsync(IPage page, string navigation) =>
        Math.Round((await page.Locator(navigation).Locator("xpath=ancestor::div[contains(@class,'gallery-nav-side')]").BoundingBoxAsync())!.Width);

    // The script of the package is a module that Blazor loads after the page is shown; a click before then reaches nothing.
    private static Task<IJSHandle> ScriptLoadedAsync(IPage page) => page.WaitForFunctionAsync("() => performance.getEntriesByType('resource').some(entry => /FluentCMS\\.Components(\\.\\w+)?\\.lib\\.module\\.js/.test(entry.name) && entry.responseEnd > 0)");

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingARailWithAHostCallbackIsExpandedByTheScriptAndTheCallbackNeverRuns(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await ScriptLoadedAsync(page);
        await page.EvaluateAsync(CountExpansions);
        await Expect(page.Locator("#nav-bound")).ToHaveClassAsync(Collapsed);

        await keys.StartAtTopAsync();
        await page.Locator("#nav-bound-group summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-bound")).Not.ToHaveClassAsync(Collapsed);
        Assert.Equal(256, await SideWidthAsync(page, "#nav-bound"));
        await Expect(page.Locator("#nav-bound-group")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-bound-group summary[data-same=yes]");
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.__expansions"));
        Assert.Equal("0", await page.Locator("#nav-bound-requests").InnerTextAsync());
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-bound-general");
        Assert.True((await page.Locator("#nav-bound-general .fl-navigation__label").BoundingBoxAsync())!.Width > 20);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingAPointerClickOnTheBoundRailExpandsItOnce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await ScriptLoadedAsync(page);
        await page.EvaluateAsync(CountExpansions);

        await page.Locator("#nav-bound-group summary").ClickAsync();

        await Expect(page.Locator("#nav-bound")).Not.ToHaveClassAsync(Collapsed);
        Assert.Equal(256, await SideWidthAsync(page, "#nav-bound"));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.__expansions"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InAnInteractiveModeTheHostOfTheBoundRailGetsOneRequestAndTheScriptStaysOut(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync(CountExpansions);

        await keys.StartAtTopAsync();
        await page.Locator("#nav-bound-group summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-bound-requests")).ToHaveTextAsync("1");
        await Expect(page.Locator("#nav-bound")).Not.ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#nav-bound-group")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-bound-group summary[data-same=yes]");
        Assert.Equal(256, await SideWidthAsync(page, "#nav-bound"));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal("1", await page.Locator("#nav-bound-requests").InnerTextAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__expansions"));
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-bound-general");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostThatRefusesKeepsTheRailAndItsGroupStaysReachableAsAPanel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync(CountExpansions);

        await keys.StartAtTopAsync();
        await page.Locator("#nav-reject-group summary").FocusAsync();
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-reject-requests")).ToHaveTextAsync("1");
        await page.WaitForTimeoutAsync(300);
        await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);
        Assert.Equal(56, await SideWidthAsync(page, "#nav-reject"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__expansions"));
        await keys.AssertFocusAsync("#nav-reject-group summary");
        await Expect(page.Locator("#nav-reject-group .fl-navigation__children")).ToBeVisibleAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-reject-general");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OneActivationOnAGroupThatWasOpenBeforeTheHostCollapsedExpandsAndKeepsItOpen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator group = page.Locator("#nav-shell-group");

        // The group holds the current link, so it is open in the expanded sidebar.
        await Expect(group).ToHaveAttributeAsync("open", "");
        await Expect(page.Locator("#nav-shell-group [aria-current='page']")).ToHaveCountAsync(1);
        await page.Locator("#nav-shell-toggle").ClickAsync();
        await Expect(page.Locator("#nav-shell")).ToHaveClassAsync(Collapsed);
        await keys.StartAtTopAsync();
        await page.Locator("#nav-shell-group summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-shell")).Not.ToHaveClassAsync(Collapsed);
        await Expect(group).ToHaveAttributeAsync("open", "");
        await Expect(page.Locator("#nav-shell-requests")).ToHaveTextAsync("1");
        await keys.AssertFocusAsync("#nav-shell-group summary[data-same=yes]");
        await Expect(page.Locator("#nav-shell-group .fl-navigation__children")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(300);
        Assert.Equal("1", await page.Locator("#nav-shell-requests").InnerTextAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ARailExpandedWithNoHostStaysExpandedWhenTheHostChangesItsClass(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        await page.Locator("#nav-rail-group summary").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-rail")).Not.ToHaveClassAsync(Collapsed);
        Assert.Equal(256, await SideWidthAsync(page, "#nav-rail"));

        await page.Locator("#nav-rail-restyle").ClickAsync();
        await Expect(page.Locator("#nav-rail")).ToHaveClassAsync(new Regex(@"\bgallery-restyled\b"));
        await Expect(page.Locator("#nav-rail")).Not.ToHaveClassAsync(Collapsed);
        Assert.Equal(256, await SideWidthAsync(page, "#nav-rail"));
        await Expect(page.Locator("#nav-rail-group")).ToHaveAttributeAsync("open", "");
    }

    [Theory]
    [ModeData]
    public async Task AHostTabindexAndActionNeverMakeADisabledLinkOperable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator archive = page.Locator("#nav-host-disabled");

        await Expect(archive).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
        await Expect(archive).Not.ToHaveAttributeAsync("href", new Regex(".*"));
        await Expect(archive).ToHaveAttributeAsync("aria-disabled", "true");
        // The next Tab stop after the last enabled control before the links is not the disabled link.
        await page.Locator("#nav-long-link").FocusAsync();
        for (int i = 0; i < 40; i++)
        {
            await keys.TabAsync();
            Assert.False(await page.EvaluateAsync<bool>("() => document.activeElement?.id === 'nav-host-disabled'"), "Tab reached the disabled link.");
            if (await page.EvaluateAsync<bool>("() => document.activeElement?.closest('#nav-host') !== null")) break;
        }
        await archive.ClickAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(200);
        Assert.Equal("0", await page.Locator("#nav-host-clicks").InnerTextAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnEnabledLinkThatBecomesDisabledLosesItsHostTabindexAndAction(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator reports = page.Locator("#nav-host-toggle");

        await Expect(reports).ToHaveAttributeAsync("href", "button");
        await reports.FocusAsync();
        await Expect(reports).ToBeFocusedAsync();
        await page.Locator("#nav-host-disable").ClickAsync();

        await Expect(reports).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(reports).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
        await Expect(reports).Not.ToHaveAttributeAsync("href", new Regex(".*"));
        await reports.FocusAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.activeElement?.id === 'nav-host-toggle'"), "The disabled link took focus.");
        await reports.ClickAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(200);
        Assert.Equal("0", await page.Locator("#nav-host-clicks").InnerTextAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ClosingTheOpenPanelOfARefusedRailAsksNothingMoreAndTheNextOpeningAsksAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.Locator("#nav-reject-group summary").FocusAsync();

        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-reject-requests")).ToHaveTextAsync("1");
        await Expect(page.Locator("#nav-reject-group")).ToHaveAttributeAsync("open", "");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-reject-general");
        await keys.ShiftTabAsync();
        await keys.PressAsync("Space");

        await Expect(page.Locator("#nav-reject-group")).Not.ToHaveAttributeAsync("open", "");
        await page.WaitForTimeoutAsync(400);
        Assert.Equal("1", await page.Locator("#nav-reject-requests").InnerTextAsync());
        await keys.AssertFocusAsync("#nav-reject-group summary");
        await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);

        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-reject-requests")).ToHaveTextAsync("2");
        await Expect(page.Locator("#nav-reject-group")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-reject-group summary");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APreviouslyCurrentGroupOnARefusingHostReportsItsCloseOnceAndAsksAgainWhenOpenedAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator group = page.Locator("#nav-refuse-group");
        ILocator reports = page.Locator("#nav-refuse-group-reports");

        await Expect(group).ToHaveAttributeAsync("open", "");
        await page.Locator("#nav-refuse-collapse").ClickAsync();
        await Expect(page.Locator("#nav-refuse")).ToHaveClassAsync(Collapsed);
        await Expect(group).Not.ToHaveAttributeAsync("open", "");

        await page.Locator("#nav-refuse-group summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-refuse-requests")).ToHaveTextAsync("1");
        await Expect(group).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-refuse-group summary[data-same=yes]");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-refuse-general");
        await keys.ShiftTabAsync();
        await keys.PressAsync("Space");

        await Expect(group).Not.ToHaveAttributeAsync("open", "");
        await Expect(reports).ToHaveTextAsync("close");
        await page.WaitForTimeoutAsync(400);
        Assert.Equal("1", await page.Locator("#nav-refuse-requests").InnerTextAsync());
        await keys.AssertFocusAsync("#nav-refuse-group summary[data-same=yes]");

        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-refuse-requests")).ToHaveTextAsync("2");
        await Expect(reports).ToHaveTextAsync("close open");
        await Expect(group).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-refuse-group summary[data-same=yes]");
    }

    private const string ActOnInsertion = """
        action => {
          window.__expansions = 0;
          window.__inserted = false;
          document.addEventListener('fl-navigation-expand', () => window.__expansions++);
          new MutationObserver((records, observer) => {
            const summary = document.querySelector('#nav-reject-group summary');
            if (!summary) return;
            observer.disconnect();
            window.__inserted = true;
            // The first thing that happens to the rail is this, in the same task as its insertion.
            if (action === 'click') summary.click(); else summary.focus();
          }).observe(document.body, { childList: true, subtree: true });
        }
        """;

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AClickAsTheRailIsInsertedByAClientNavigationReachesTheHostOnceAndTheScriptNever(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button");
        IPage page = sample.Page;
        await page.EvaluateAsync(ActOnInsertion, "click");

        await page.Locator("header.gallery-header nav a[href='navigation']").ClickAsync();
        await page.WaitForFunctionAsync("() => window.__inserted === true");

        await Expect(page.Locator("#nav-reject-requests")).ToHaveTextAsync("1");
        await page.WaitForTimeoutAsync(400);
        await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);
        Assert.Equal(56, await SideWidthAsync(page, "#nav-reject"));
        await Expect(page.Locator("#nav-reject-group")).ToHaveAttributeAsync("open", "");
        Assert.Equal("1", await page.Locator("#nav-reject-requests").InnerTextAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__expansions"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EnterAsTheRailIsInsertedByAClientNavigationReachesTheHostOnceKeepsFocusAndTheRailStaysARail(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync(ActOnInsertion, "focus");

        await page.Locator("header.gallery-header nav a[href='navigation']").ClickAsync();
        await page.WaitForFunctionAsync("() => window.__inserted === true");
        // The gallery moves focus to the title after a navigation; the key goes to the summary as soon as the page has done so.
        await page.Locator("#nav-reject-group summary").FocusAsync();
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-reject-requests")).ToHaveTextAsync("1");
        await page.WaitForTimeoutAsync(400);
        await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#nav-reject-group")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-reject-group summary");
        Assert.Equal("1", await page.Locator("#nav-reject-requests").InnerTextAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__expansions"));
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-reject-general");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task BeforeTheTakeoverAGroupOpensAsTheNativePanelAndTheHostIsNotAsked(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var intercepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            intercepted.TrySetResult();
            await resume.Task;
            await route.ContinueAsync();
        });

        try
        {
            Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/navigation").AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await page.Locator("#nav-reject-group summary").FocusAsync();
            await page.Keyboard.PressAsync("Enter");

            // Neither the script nor a component has started: the browser opens the group, and the rail shows it as a panel.
            await Expect(page.Locator("#nav-reject-group")).ToHaveAttributeAsync("open", "");
            await Expect(page.Locator("#nav-reject-group .fl-navigation__children")).ToBeVisibleAsync();
            await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);
            await page.Keyboard.PressAsync("Tab");
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.Equal("0", await page.Locator("#nav-reject-requests").InnerTextAsync());
        await Expect(page.Locator("#nav-reject")).ToHaveClassAsync(Collapsed);
    }
}