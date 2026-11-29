using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class FeedbackAccessibilityTests(GalleryFixture gallery)
{
    private const string Targets = "main .fl-alert a, main .fl-alert button, main .fl-empty-state a, main .fl-empty-state button";

    [Theory]
    [ModeData(Pages = ["alert", "empty-state", "progress", "settings"], Check = PageCheck.Axe)]
    public Task PagesPassAxe(RenderMode mode, string path) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, path);

    [Theory]
    [ModeData(Pages = ["alert", "empty-state"], Check = PageCheck.Look)]
    public async Task BothDensitiesKeepEveryActionableTargetAtLeast24By24(RenderMode mode, string path)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            string[] small = await page.Locator(Targets).EvaluateAllAsync<string[]>("""
                targets => targets.flatMap(target => {
                  const {width, height} = target.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${target.outerHTML.slice(0, 80)}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData(Pages = ["alert", "empty-state", "progress"], Check = PageCheck.Look)]
    public async Task AtThreeHundredTwentyPixelsInBothDirectionsNothingScrollsThePage(RenderMode mode, string path)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new GalleryOptions { Direction = direction, Density = "compact", Width = 320, Height = 640 });
            await Wcag.AssertNoHorizontalScrollAsync(sample.Page);
            await Wcag.AssertTargetSizesAsync(sample.Page);
        }
    }

    [Theory]
    [ModeData(Page = "alert", Check = PageCheck.Look)]
    public async Task ForcedColoursKeepTheAlertBorderTheCloseFocusAndTheBarTrack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator alert = page.Locator("#alert-plan");
        await Expect(alert).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await alert.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        ILocator close = alert.Locator("button.fl-alert__close");
        await page.Keyboard.PressAsync("Shift");
        await close.FocusAsync();
        Assert.NotEqual("none", await close.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));

        await using GalleryPage bars = await gallery.OpenAsync(mode, "progress");
        await bars.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator bar = bars.Page.Locator("#progress-more");
        Assert.NotEqual("0px", await bar.EvaluateAsync<string>("el => getComputedStyle(el).outlineWidth"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", await bar.EvaluateAsync<string>("el => getComputedStyle(el).outlineColor"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ReducedMotionHoldsWhileAnAlertIsClosed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.Locator("#alert-callback button.fl-alert__close").ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#alert-callback button.fl-alert__close").ClickAsync();
            await Expect(page.Locator("#alert-callback")).ToHaveCountAsync(0);
        });
    }

    [Theory]
    [ModeData(Page = "alert", Check = PageCheck.Look)]
    public async Task OnlyTheStateMatrixForcesCloseStatesAndTheyLookDifferent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        await Expect(page.Locator("[data-force]")).ToHaveCountAsync(6);
        await Expect(page.Locator("#alert-states [data-force]")).ToHaveCountAsync(6);
        await page.WaitForFunctionAsync("""
            () => {
              const cells = [...document.querySelectorAll('#alert-states tbody tr:first-child td button.fl-alert__close')];
              const paint = el => getComputedStyle(el).backgroundColor;
              return cells.length === 4 && paint(cells[0]) !== paint(cells[1]) && paint(cells[1]) !== paint(cells[3])
                && getComputedStyle(cells[2]).outlineStyle !== 'none';
            }
            """);
        Assert.True(await page.Locator("#alert-plan button.fl-alert__close").EvaluateAsync<bool>("""
            el => {
              const paint = () => getComputedStyle(el).backgroundColor + getComputedStyle(el).outlineStyle;
              const rest = paint();
              el.setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state rules also affected a close button outside the matrix.");
    }
}
