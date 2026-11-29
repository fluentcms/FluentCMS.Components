using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// A group opened in a rail expands the navigation where nothing else holds the state: the script of the package does it
// on the same markup, in static rendering and in an interactive mode alike. A navigation whose host binds CollapsedChanged
// leaves it to the host.
public sealed class NavigationRailTests(GalleryFixture gallery)
{
    private static readonly Regex Collapsed = new(@"\bfl-navigation--collapsed\b");

    private const string CountExpansions = """
        () => {
          window.__expansions = 0;
          document.addEventListener('fl-navigation-expand', () => window.__expansions++);
        }
        """;

    [Theory]
    [ModeData]
    public async Task KeyboardOpeningAGroupExpandsAnUnboundRailAndKeepsFocusOnTheSameSummary(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        await AssertKeyboardExpansionAsync(sample.Page);
    }

    [Theory]
    [ModeData]
    public async Task PointerOpeningAGroupExpandsAnUnboundRailOnce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await page.EvaluateAsync(CountExpansions);
        ILocator nav = page.Locator("#nav-rail");

        await Expect(nav).ToHaveClassAsync(Collapsed);
        await page.Locator("#nav-rail-group summary").ClickAsync();

        await Expect(nav).Not.ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#nav-rail-group")).ToHaveAttributeAsync("open", "");
        await Expect(page.Locator("#nav-rail-group .fl-navigation__children")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.__expansions"));
        Assert.Equal(256, Math.Round((await page.Locator("#nav-rail").Locator("xpath=ancestor::div[contains(@class,'gallery-nav-side')]").BoundingBoxAsync())!.Width));
    }

    [Theory]
    [ModeData]
    public async Task TheRailStillExpandsAfterAnEnhancedOrClientNavigation(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button");
        IPage page = sample.Page;
        await page.Locator("header.gallery-header nav a[href='navigation']").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/{mode.Segment()}/navigation$"));
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Navigation");

        await AssertKeyboardExpansionAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostThatBindsTheRailGetsOneRequestAndTheScriptDoesNotExpandItToo(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync(CountExpansions);

        await page.Locator("#nav-shell-toggle").ClickAsync();
        await Expect(page.Locator("#nav-shell")).ToHaveClassAsync(Collapsed);
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#nav-shell-group summary", maxPresses: 150);
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-shell-requests")).ToHaveTextAsync("1");
        await Expect(page.Locator("#nav-shell")).Not.ToHaveClassAsync(Collapsed);
        await page.WaitForTimeoutAsync(300);
        Assert.Equal("1", await page.Locator("#nav-shell-requests").InnerTextAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.__expansions"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ARerenderOfTheHostKeepsTheExpandedRailAndItsFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await AssertKeyboardExpansionAsync(page);

        // The page renders again: the rail, which no host holds, stays as the user left it.
        await page.Locator("#nav-shell-toggle").ClickAsync();
        await Expect(page.Locator("#nav-shell-state")).ToHaveTextAsync("yes");
        await Expect(page.Locator("#nav-rail")).Not.ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#nav-rail-group")).ToHaveAttributeAsync("open", "");
    }

    // Opens the group of the rail from the keyboard and checks that the one summary keeps focus and the links can be reached.
    private static async Task AssertKeyboardExpansionAsync(IPage page)
    {
        KeyboardDriver keys = page.Keys();
        ILocator nav = page.Locator("#nav-rail");
        ILocator children = page.Locator("#nav-rail-group .fl-navigation__children");
        await page.EvaluateAsync(CountExpansions);
        await Expect(nav).ToHaveClassAsync(Collapsed);

        await keys.StartAtTopAsync();
        await keys.TabToAsync("#nav-rail-group summary", maxPresses: 150);
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(nav).Not.ToHaveClassAsync(Collapsed);
        await Expect(page.Locator("#nav-rail-group")).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-rail-group summary[data-same=yes]");
        await Expect(children).ToBeVisibleAsync();
        // In the expanded navigation the links follow the summary in the flow; they are not the panel of a rail.
        Assert.NotEqual("fixed", await children.EvaluateAsync<string>("el => getComputedStyle(el).position"));
        Assert.True((await children.Locator(".fl-navigation__label").First.BoundingBoxAsync())!.Width > 20);
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.__expansions"));

        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-rail-general");
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#nav-rail-group summary[data-same=yes]");
    }
}
