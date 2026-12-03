using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TagAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "tag");

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepEveryRemoveTargetAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tag", new GalleryOptions { Density = density });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(page.Locator("#tag-wrap-list")).ToBeVisibleAsync();
            string[] small = await page.Locator("main .fl-tag__remove").EvaluateAllAsync<string[]>("""
                buttons => buttons.flatMap(button => {
                  const {width, height} = button.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${button.getAttribute('aria-label')}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task RowsWrapAtThreeHundredTwentyPixelsInRightToLeftAndLongValuesAreCut(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag", new GalleryOptions { Direction = "rtl" });
        IPage page = sample.Page;
        await Expect(page.Locator("#tag-wrap-list")).ToBeVisibleAsync();
        await page.SetViewportSizeAsync(320, 640);
        await page.WaitForFunctionAsync("() => document.documentElement.clientWidth <= 320");
        // Layout settles a frame after the resize; wait for it, then name the offenders if there still are any.
        const string outside = "tags => tags.filter(tag => !tag.closest('.gallery-scroll') && (tag.getBoundingClientRect().right > document.documentElement.clientWidth + 0.5 || tag.getBoundingClientRect().left < -0.5)).map(tag => tag.textContent)";
        try
        {
            await page.WaitForFunctionAsync($"() => ({outside})([...document.querySelectorAll('main .fl-tag')]).length === 0", null, new() { Timeout = 5000 });
        }
        catch (TimeoutException)
        {
            Assert.Empty(await page.Locator("main .fl-tag").EvaluateAllAsync<string[]>(outside));
            throw;
        }
        // The long value keeps its whole text in the DOM and shows an ellipsis. Its text is wider than its box: not
        // scrollWidth, which in Firefox leaves out what overflows on the box's start side, where an English value ends.
        ILocator label = page.Locator("#tag-wrap-list li:last-child .fl-tag__label");
        Assert.True(await label.EvaluateAsync<bool>("el => { const text = document.createRange(); text.selectNodeContents(el); return text.getBoundingClientRect().width > el.clientWidth; }"));
        await Expect(page.Locator("#tag-wrap-list li:last-child button")).ToHaveAccessibleNameAsync(
            new System.Text.RegularExpressions.Regex("^Remove A label that is much longer"));
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task OnlyTheMatrixForcesRemoveStatesAndTheyLookDifferent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        await Expect(page.Locator("#tag-states .fl-tag__remove")).ToHaveCountAsync(5);
        // The matrix is a picture: inert, so no simulated state is an operable button.
        await Expect(page.Locator("#tag-states-pictures")).ToHaveAttributeAsync("inert", "");
        await Expect(page.Locator("[data-force]")).ToHaveCountAsync(3);
        await page.WaitForFunctionAsync("""
            () => {
              const [rest, hover, focus, pressed] = document.querySelectorAll('#tag-states .fl-tag__remove');
              const fill = el => getComputedStyle(el).backgroundColor;
              return fill(rest) !== fill(hover) && fill(hover) !== fill(pressed) && getComputedStyle(focus).outlineStyle !== 'none';
            }
            """);
        Assert.True(await page.Locator("#tag-variant-design .fl-tag__remove").EvaluateAsync<bool>("""
            el => {
              const paint = () => getComputedStyle(el).backgroundColor + getComputedStyle(el).outlineStyle;
              const rest = paint();
              el.setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state rules also affected a remove button outside the matrix.");
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheFocusIndicatorAndTheDisabledTagBorder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        Assert.SkipUnless(await page.EvaluateAsync<bool>("() => matchMedia('(forced-colors: active)').matches"), "The forced-colors media query did not become active, so there is nothing forced to check.");
        KeyboardDriver keys = page.Keys();
        await TabStart.BeforeAsync(page, "#tag-plain");
        await keys.TabToAsync("#tag-variant-design .fl-tag__remove", maxPresses: 25);
        Assert.NotEqual("none", await page.Locator("#tag-variant-design .fl-tag__remove").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#tag-disabled").EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileARemoveButtonIsHoveredAndPressed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        ILocator button = page.Locator("#tag-variant-design .fl-tag__remove");
        await button.ScrollIntoViewIfNeededAsync();
        var resting = await button.BoundingBoxAsync();
        Assert.NotNull(resting);
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await button.HoverAsync();
            await page.Mouse.DownAsync();
            try
            {
                await Expect(page.Locator("#tag-variant-design .fl-tag__remove:hover:active")).ToBeVisibleAsync();
                var pressed = await button.BoundingBoxAsync();
                Assert.NotNull(pressed);
                Assert.Equal((resting.X, resting.Y, resting.Width, resting.Height), (pressed.X, pressed.Y, pressed.Width, pressed.Height));
            }
            finally
            {
                // Release away from the button, so the press does not become a click during the observation.
                await page.Mouse.MoveAsync(1, 1);
                await page.Mouse.UpAsync();
            }
        });
    }
}
