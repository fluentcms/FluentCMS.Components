using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class DisclosureAccessibilityTests(GalleryFixture gallery)
{
    private const string LongName = "Webhook for members that join, with a name that is too long";

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "disclosure");

    [Theory]
    [ModeData]
    public async Task NarrowLayoutTruncatesOnlyThePaintAndActionsStayAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Theme = "dark", Direction = "rtl",
            });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(page.Locator("#disclosure-long summary")).ToHaveAccessibleNameAsync(LongName);
            await Expect(page.Locator("#disclosure-long .fl-disclosure__label")).ToHaveCSSAsync("text-overflow", "ellipsis");
            Assert.True(await page.Locator("#disclosure-long").EvaluateAsync<bool>("""
                details => {
                  const label = details.querySelector('.fl-disclosure__label');
                  const action = details.querySelector('.fl-disclosure__actions button').getBoundingClientRect();
                  const summary = details.querySelector('summary').getBoundingClientRect();
                  return label.scrollWidth > label.clientWidth && action.right <= summary.left &&
                    action.top < summary.bottom && action.bottom > summary.top;
                }
                """));
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task ForcedColourBorderAndFocusSurviveAndChevronTurnsWithoutMotion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        ILocator details = page.Locator("#disclosure-webhook");
        ILocator summary = details.Locator("summary");
        ILocator chevron = summary.Locator("svg");
        await Expect(details).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await details.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAndAssertPaintChangeAsync("#disclosure-webhook summary", 1);
        await Expect(summary).ToHaveCSSAsync("outline-style", "solid");
        await Expect(chevron).ToHaveCSSAsync("rotate", "none");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Space");
            await Expect(details).ToHaveJSPropertyAsync("open", true);
            await Expect(chevron).ToHaveCSSAsync("rotate", "90deg");
            await Expect(chevron).ToHaveCSSAsync("transition-duration", "0s");
        });
    }

    [Theory]
    [ModeData]
    public async Task StateMatrixPaintsHoverFocusPressedAndOpenWithoutChangingLiveStyles(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        IPage page = sample.Page;
        await Expect(page.Locator("#disclosure-states summary")).ToHaveCountAsync(10);
        await Expect(page.Locator("[data-force]")).ToHaveCountAsync(6);
        await page.WaitForFunctionAsync("""
            () => [...document.querySelectorAll('#disclosure-states tbody tr')].every(row => {
              const [rest, hover, focus, pressed] = row.querySelectorAll('summary');
              const fill = el => getComputedStyle(el).backgroundColor;
              return fill(rest) !== fill(hover) && fill(hover) !== fill(pressed) && getComputedStyle(focus).outlineStyle !== 'none';
            })
            """);
        await Expect(page.Locator("#disclosure-states details[open]")).ToHaveCountAsync(2);
        Assert.True(await page.Locator("#disclosure-plain").EvaluateAsync<bool>("""
            details => {
              const paint = () => {
                const css = getComputedStyle(details.querySelector('summary'));
                return css.backgroundColor + css.outlineStyle;
              };
              const rest = paint();
              details.dataset.force = 'hover focus-visible active';
              return paint() === rest;
            }
            """));
    }
}
