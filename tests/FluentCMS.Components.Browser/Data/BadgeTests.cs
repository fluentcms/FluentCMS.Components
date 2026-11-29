using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class BadgeTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(Page = "badge", Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "badge");

    [Theory]
    [ModeData]
    public async Task ABadgeIsTextThatTakesNoFocusAndACountSaysWhatItCounts(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "badge");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=static]")).ToBeVisibleAsync();
        Assert.Equal(0, await page.Locator(".fl-badge").EvaluateAllAsync<int>("""
            badges => badges.filter(b => b.matches('button, a, [tabindex]') || b.querySelector('button, a, [tabindex]')).length
            """));
        await Expect(page.Locator("#badge-count")).ToHaveTextAsync("128 invoices");
        // The hidden part is out of sight but still text for assistive technology.
        Assert.True(await page.Locator("#badge-count .fl-visually-hidden").EvaluateAsync<bool>("el => el.getBoundingClientRect().width <= 1"));
        // Every state is also a word, so removing every colour leaves them readable.
        Assert.Empty(await page.Locator("main .fl-badge").EvaluateAllAsync<string[]>("badges => badges.filter(b => !b.textContent.trim()).map(b => b.outerHTML)"));
    }

    [Theory]
    [ModeData(Page = "badge", Check = PageCheck.Look)]
    public async Task ForcedColoursKeepTheDotAndTheBorder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "badge");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        Assert.SkipUnless(await page.EvaluateAsync<bool>("() => matchMedia('(forced-colors: active)').matches"), "The forced-colors media query did not become active, so there is nothing forced to check.");
        ILocator dot = page.Locator(".fl-badge--dot").First;
        string mark = await dot.EvaluateAsync<string>("el => getComputedStyle(el, '::before').backgroundColor");
        Assert.NotEqual("rgba(0, 0, 0, 0)", mark);
        Assert.NotEqual("rgba(0, 0, 0, 0)", await dot.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
    }

    [Theory]
    [ModeData(Page = "badge", Check = PageCheck.Look)]
    public async Task BothDensitiesAndRightToLeftReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "badge", new GalleryOptions { Density = density, Direction = "rtl" });
            await Expect(sample.Page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Wcag.AssertTargetSizesAsync(sample.Page);
            await Wcag.AssertNoHorizontalScrollAsync(sample.Page);
        }
    }
}
