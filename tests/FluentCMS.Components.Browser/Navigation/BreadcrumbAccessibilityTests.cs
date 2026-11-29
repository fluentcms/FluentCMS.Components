using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Navigation;

public sealed class BreadcrumbAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxeWithTheLongTrailsShortened(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "breadcrumb");

    [Theory]
    [ModeData]
    public async Task GalleryPassesAxeOnceTheLevelsAreShown(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { Theme = "dark", Direction = "rtl" });
        IPage page = sample.Page;
        await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
        await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").ClickAsync();
        await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='expanded']")).ToHaveCountAsync(1);

        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepEveryActionableTargetAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
            string[] small = await page.Locator("main .fl-breadcrumb a, main .fl-breadcrumb button").EvaluateAllAsync<string[]>("""
                targets => targets.flatMap(target => {
                  if (target.getClientRects().length === 0) return [];
                  const {width, height} = target.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${target.outerHTML}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);

            await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").ClickAsync();
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task AnAncestorWithAOneLetterNameStillHasAnAnchorOfAtLeast24By24(RenderMode mode)
    {
        foreach (int width in new[] { 320, 1280 })
        {
            foreach (string density in new[] { "comfortable", "compact" })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { Density = density, Width = width, Height = 640 });
                IPage page = sample.Page;
                await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
                string[] small = await page.Locator("#breadcrumb-short a, #breadcrumb-long a, #breadcrumb-narrow a, #breadcrumb-deep a").EvaluateAllAsync<string[]>("""
                    anchors => anchors.flatMap(a => {
                      if (a.getClientRects().length === 0) return [];
                      const {width, height} = a.getBoundingClientRect();
                      return width >= 24 && height >= 24 ? [] : [`${a.closest('nav').id} "${a.textContent}": ${width} x ${height}`];
                    })
                    """);
                Assert.Empty(small);
                Assert.Equal(2, await page.Locator("#breadcrumb-short a").CountAsync());
            }
        }
    }
    [Theory]
    [ModeData]
    public async Task AtThreeHundredTwentyPixelsTheTrailsHoldTheirTargetsInBothDirections(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { Direction = direction, Width = 320, Height = 640, Density = "compact" });
            IPage page = sample.Page;
            await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task OnlyTheStateMatrixForcesLinkStatesAndTheyLookDifferent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await Expect(page.Locator("[data-force]")).ToHaveCountAsync(6);
        await Expect(page.Locator("#breadcrumb-states [data-force]")).ToHaveCountAsync(6);
        await page.WaitForFunctionAsync("""
            () => {
              const paint = el => getComputedStyle(el).backgroundColor;
              const link = n => document.querySelectorAll('#breadcrumb-states tbody tr:first-child td')[n].querySelector('a');
              const more = n => document.querySelectorAll('#breadcrumb-states tbody tr:last-child td')[n].querySelector('button');
              return paint(link(0)) !== paint(link(1)) && paint(link(1)) !== paint(link(3))
                && getComputedStyle(link(2)).outlineStyle !== 'none'
                && paint(more(0)) !== paint(more(1)) && paint(more(1)) !== paint(more(3))
                && getComputedStyle(more(2)).outlineStyle !== 'none';
            }
            """);
        Assert.True(await page.Locator("#breadcrumb-trail a").First.EvaluateAsync<bool>("""
            el => {
              const paint = () => getComputedStyle(el).backgroundColor + getComputedStyle(el).outlineStyle;
              const rest = paint();
              el.closest('nav').setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.closest('nav').removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state rules also affected a trail outside the matrix.");
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheFocusIndicatorOfALinkAndOfTheButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        // Some engines leave links out of the Tab order, so the link is focused after a key press, which is what shows the indicator.
        await page.Keyboard.PressAsync("Shift");
        await page.Locator("#breadcrumb-trail a").First.FocusAsync();
        Assert.NotEqual("none", await page.Locator("#breadcrumb-trail a").First.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        Assert.NotEqual("0px", await page.Locator("#breadcrumb-trail a").First.EvaluateAsync<string>("el => getComputedStyle(el).outlineWidth"));
        await keys.TabToAsync("#breadcrumb-long button.fl-breadcrumb__more", maxPresses: 120);
        Assert.NotEqual("none", await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        Assert.NotEqual("0px", await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").EvaluateAsync<string>("el => getComputedStyle(el).outlineWidth"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileTheLevelsAreShown(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
        // Scrolling the button into view is the page's, not the breadcrumb's, and is not part of what is observed.
        await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").ScrollIntoViewIfNeededAsync();
        await Expect(page.Locator("#breadcrumb-long button.fl-breadcrumb__more")).ToBeInViewportAsync();

        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#breadcrumb-long button.fl-breadcrumb__more").ClickAsync();
            await Expect(page.Locator("#breadcrumb-long a[href$='#trail']")).ToBeFocusedAsync();
        });
    }
}
