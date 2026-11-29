using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class TabsAccessibilityTests(GalleryFixture gallery)
{
    private static readonly (string Name, GalleryOptions Options)[] Looks =
    [
        ("light", new GalleryOptions { Theme = "light", Direction = "ltr" }),
        ("dark", new GalleryOptions { Theme = "dark", Direction = "ltr" }),
        ("right to left, compact", new GalleryOptions { Theme = "light", Direction = "rtl", Density = "compact" }),
    ];

    // Scanned once the script has made the tabs, since that is what a reader meets.
    [Theory]
    [ModeData]
    public async Task GalleryPassesAxeOnceTheTabsAreMade(RenderMode mode)
    {
        foreach ((string name, GalleryOptions options) in Looks)
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", options);
            await TabsTests.TabsReadyAsync(sample.Page);
            await Accessibility.AssertNoViolationsAsync(sample.Page);
            Assert.False(string.IsNullOrEmpty(name));
        }
    }

    // axe-core is a script, and a context with scripts off cannot run it. So the markup the server sends is
    // scanned in a page whose scripts never load: the links and the navigation landmarks are what a reader
    // without the script meets, though here the panels that are not selected stay hidden by the stylesheet.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheMarkupBeforeTheScriptPassesAxe(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        await page.RouteAsync("**/*.js", route => route.AbortAsync());
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/tabs?theme=dark").AbsoluteUri))?.Ok);
        await Expect(page.Locator("#tabs-project div.fl-tabs__panel")).ToHaveCountAsync(4);
        await Expect(page.GetByRole(AriaRole.Tab)).ToHaveCountAsync(0);
        await Expect(page.Locator("#tabs-project div.fl-tabs__panel:visible")).ToHaveTextAsync("The overview of the project");
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepEveryTabAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await TabsTests.TabsReadyAsync(page);
            string[] small = await page.Locator("main .fl-tabs__tab").EvaluateAllAsync<string[]>("""
                tabs => tabs.flatMap(tab => {
                  const {width, height} = tab.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${tab.outerHTML}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task At320PixelsTheListScrollsAndThePageDoesNot(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new GalleryOptions { Width = 320, Height = 640 });
        IPage page = sample.Page;
        await TabsTests.TabsReadyAsync(page);
        await Wcag.AssertNoHorizontalScrollAsync(page);
        ILocator list = page.Locator("#tabs-overflow > nav");
        Assert.True(await list.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"));
        await page.Locator("#tabs-overflow").GetByRole(AriaRole.Tab, new() { Name = "Overview", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("End");
        ILocator last = page.Locator("#tabs-overflow").GetByRole(AriaRole.Tab, new() { Name = "Settings", Exact = true });
        await Expect(last).ToBeFocusedAsync();
        // Focus scrolled the list itself to show the whole tab, within a rounding pixel.
        Assert.True(await last.EvaluateAsync<bool>("""
            tab => {
              const list = tab.parentElement.getBoundingClientRect();
              const own = tab.getBoundingClientRect();
              return own.left >= list.left - 1 && own.right <= list.right + 1;
            }
            """), "The focused last tab is not wholly inside the scrolled list.");
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheSelectedMarkAndTheFocusRing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await TabsTests.TabsReadyAsync(page);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator selected = page.Locator("#tabs-project [role='tab'][aria-selected='true']");
        ILocator other = page.Locator("#tabs-project").GetByRole(AriaRole.Tab, new() { Name = "Members", Exact = true });
        string mark = await selected.EvaluateAsync<string>("el => getComputedStyle(el, '::after').backgroundColor");
        Assert.NotEqual(await other.EvaluateAsync<string>("el => getComputedStyle(el, '::after').backgroundColor"), mark);
        Assert.Equal("solid", await page.Locator("#tabs-project > nav").EvaluateAsync<string>("el => getComputedStyle(el).borderBottomStyle"));
        await selected.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(other).ToBeFocusedAsync();
        Assert.NotEqual("none", await other.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileATabIsChosen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await TabsTests.TabsReadyAsync(page);
        ILocator files = page.Locator("#tabs-project").GetByRole(AriaRole.Tab, new() { Name = "Files", Exact = true });
        await files.ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await files.HoverAsync();
            await files.ClickAsync();
            await Expect(files).ToHaveAttributeAsync("aria-selected", "true");
        });
    }

    [Theory]
    [ModeData]
    public async Task OnlyTheStateMatrixForcesTabStatesAndTheyLookDifferent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-force]")).ToHaveCountAsync(9);
        await Expect(page.Locator("#tabs-matrix [data-force]")).ToHaveCountAsync(9);
        await page.WaitForFunctionAsync("""
            () => {
              const [rest, hover, focus, pressed] = document.querySelectorAll('#tabs-matrix tbody tr:first-child .fl-tabs__tab');
              const wash = el => getComputedStyle(el, '::before').backgroundColor;
              return wash(rest) !== wash(hover) && wash(hover) !== wash(pressed) && getComputedStyle(focus).outlineStyle !== 'none'
                && getComputedStyle(hover).color !== getComputedStyle(rest).color;
            }
            """);
        Assert.True(await page.Locator("#tabs-project").GetByRole(AriaRole.Tab, new() { Name = "Members", Exact = true }).EvaluateAsync<bool>("""
            el => {
              const paint = () => getComputedStyle(el, '::before').backgroundColor + getComputedStyle(el).outlineStyle;
              const rest = paint();
              el.setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state rules also affected a tab outside the matrix.");
    }
}
