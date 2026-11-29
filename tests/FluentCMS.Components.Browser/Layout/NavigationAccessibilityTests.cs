using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class NavigationAccessibilityTests(GalleryFixture gallery)
{
    private const string Targets = "main .fl-navigation a[href], main .fl-navigation summary, main .fl-navigation button";

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "navigation");

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepEveryActionableTargetAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation", new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await page.WaitForLiveAsync();
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(page.Locator("#nav-anatomy")).ToBeVisibleAsync();
            string[] small = await page.Locator(Targets).EvaluateAllAsync<string[]>("""
                targets => targets.flatMap(target => {
                  if (target.getClientRects().length === 0) return [];
                  const {width, height} = target.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${target.outerHTML.slice(0, 80)}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task TheRailStaysUsableInCompactDensity(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation", new GalleryOptions { Density = "compact" });
        IPage page = sample.Page;
        await page.WaitForLiveAsync();
        string[] small = await page.Locator("#nav-rail a, #nav-rail summary").EvaluateAllAsync<string[]>("""
            targets => targets.flatMap(target => {
              if (target.getClientRects().length === 0) return [];
                  if (target.getClientRects().length === 0) return [];
              const {width, height} = target.getBoundingClientRect();
              return width >= 24 && height >= 24 ? [] : [`${target.outerHTML.slice(0, 80)}: ${width} x ${height}`];
            })
            """);
        Assert.Empty(small);
    }

    [Theory]
    [ModeData]
    public async Task OnlyTheStateMatrixForcesStatesAndTheyLookDifferent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await page.WaitForLiveAsync();
        await Expect(page.Locator("#navigation-states")).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("""
            () => {
              const [rest, hover, focus, pressed, current] = [...document.querySelectorAll('#navigation-states tbody tr:first-child a')];
              const fill = el => getComputedStyle(el).backgroundColor;
              return fill(rest) !== fill(hover) && fill(hover) !== fill(pressed) && fill(current) !== fill(rest)
                && getComputedStyle(focus).outlineStyle !== 'none';
            }
            """);
        await page.WaitForFunctionAsync("""
            () => {
              const summaries = [...document.querySelectorAll('#navigation-states tbody tr:last-child summary')];
              const fill = el => getComputedStyle(el).backgroundColor;
              return summaries.length === 5 && fill(summaries[0]) !== fill(summaries[1]) && getComputedStyle(summaries[2]).outlineStyle !== 'none';
            }
            """);
        Assert.True(await page.Locator("#nav-anatomy a").First.EvaluateAsync<bool>("""
            el => {
              const paint = () => getComputedStyle(el).backgroundColor + getComputedStyle(el).outlineStyle;
              const rest = paint();
              el.setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state rules also affected a link outside the matrix.");
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheCurrentLinkAndTheFocusIndicatorApart(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await page.WaitForLiveAsync();
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator current = page.Locator("#nav-anatomy a[aria-current]");
        ILocator other = page.Locator("#nav-anatomy a:has(.fl-navigation__label:text-is('Members'))");
        Assert.NotEqual(await other.EvaluateAsync<string>("el => getComputedStyle(el).color"),
            await current.EvaluateAsync<string>("el => getComputedStyle(el).color"));
        Assert.Equal("GrayText", await page.Locator("#nav-disabled").EvaluateAsync<string>("""
            el => { const probe = document.createElement('i'); probe.style.color = 'GrayText'; document.body.append(probe);
                    const gray = getComputedStyle(probe).color; probe.remove();
                    return getComputedStyle(el).color === gray ? 'GrayText' : getComputedStyle(el).color; }
            """));
        await other.FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Tab");
        Assert.NotEqual("none", await other.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileAGroupIsOpenedAndALinkIsPressed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.WaitForLiveAsync();
        ILocator summary = page.Locator("#nav-group-closed summary");
        await summary.ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await summary.ClickAsync();
            await Expect(page.Locator("#nav-group-closed")).ToHaveAttributeAsync("open", "");
            await summary.ClickAsync();
            await Expect(page.Locator("#nav-group-closed")).Not.ToHaveAttributeAsync("open", "");
        });
    }

    [Theory]
    [ModeData]
    public async Task ThreeHundredTwentyPixelsInRightToLeftKeepsEverySampleInsideThePage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation", new GalleryOptions { Direction = "rtl", Width = 320, Height = 640 });
        IPage page = sample.Page;
        await page.WaitForLiveAsync();
        await Expect(page.Locator("#nav-anatomy")).ToBeVisibleAsync();
        string[] overflowing = await page.Locator("main .fl-navigation").EvaluateAllAsync<string[]>("""
            navs => navs.filter(nav => !nav.closest('.gallery-scroll')).flatMap(nav => {
              const root = document.documentElement;
              const box = nav.getBoundingClientRect();
              return box.left < 0 || box.right > root.clientWidth ? [nav.id || nav.getAttribute('aria-label')] : [];
            })
            """);
        Assert.Empty(overflowing);
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheRailPanelOpensOnTheEndSideInRightToLeft(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/navigation?dir=rtl").AbsoluteUri))?.Ok);
        await page.Locator("#nav-rail-group summary").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        ILocator children = page.Locator("#nav-rail-group .fl-navigation__children");
        await Expect(children).ToBeVisibleAsync();
        var rail = await page.Locator("#nav-rail").BoundingBoxAsync();
        var panel = await children.BoundingBoxAsync();
        Assert.NotNull(rail);
        Assert.NotNull(panel);
        Assert.True(panel.X + panel.Width <= rail.X + 1, "In right to left the panel lies at the left of the rail.");
    }
}
