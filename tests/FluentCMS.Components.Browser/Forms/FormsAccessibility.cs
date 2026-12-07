using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The density check every form input page passes. Each page has a class of its own, so the pages run in parallel.
internal static class FormsAccessibility
{
    internal static async Task AssertDensitiesAsync(GalleryFixture gallery, RenderMode mode, string path)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await FormsPage.FocusSettledAsync(page, mode);
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            string[] small = await page.Locator("main :is(.fl-input__control, .fl-input__action, .fl-number-input__step, .fl-slider__control, .fl-textarea)").EvaluateAllAsync<string[]>("""
                controls => controls.flatMap(control => {
                  if (getComputedStyle(control).display === 'none') return [];
                  const {width, height} = control.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${control.outerHTML}: ${width} × ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
        }
    }
}
