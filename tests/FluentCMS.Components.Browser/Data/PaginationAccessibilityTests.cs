using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class PaginationAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "pagination");

    [Theory]
    [ModeData]
    public async Task NarrowRtlKeepsSizeAndStepsOperableInBothDensities(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Theme = "dark", Direction = "rtl",
            });
            IPage page = sample.Page;
            ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(pager.Locator(".fl-pagination__page:visible")).ToHaveCountAsync(1);
            await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 1");
            await Expect(pager.Locator(".fl-pagination__step svg").Last).ToHaveCSSAsync("transform", "matrix(-1, 0, 0, 1, 0, 0)");
            await Expect(pager.GetByLabel("Rows per page")).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);

            if (mode.IsInteractive())
            {
                await pager.GetByLabel("Rows per page").FocusAsync();
                await page.Keyboard.PressAsync("Tab");
                await Expect(pager.Locator("[aria-current=page]")).ToBeFocusedAsync();
                await page.Keyboard.PressAsync("Tab");
                await Expect(pager.Locator(".fl-pagination__step").Last).ToBeFocusedAsync();
            }
            else
            {
                ILocator previous = pager.Locator(".fl-pagination__step").First;
                await Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");
                Assert.Null(await previous.GetAttributeAsync("href"));
                Assert.Equal(-1, await previous.EvaluateAsync<int>("el => el.tabIndex"));
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task ForcedColourFocusAndReducedMotionHoldDuringAPress(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator next = pager.Locator(".fl-pagination__step").Last;
        await next.ScrollIntoViewIfNeededAsync();
        await page.Keyboard.PressAsync("Tab");
        await next.FocusAsync();
        await Expect(next).ToBeFocusedAsync();
        await Expect(next).ToHaveCSSAsync("outline-style", "solid");
        await Expect(pager.Locator("[aria-current=page]")).ToHaveCSSAsync("border-block-start-style", "solid");

        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await next.HoverAsync();
            await page.Mouse.DownAsync();
            try
            {
                await Expect(pager.Locator(".fl-pagination__step:active")).ToHaveCountAsync(1);
            }
            finally
            {
                await page.Mouse.MoveAsync(1, 1);
                await page.Mouse.UpAsync();
            }
        });
    }
}
