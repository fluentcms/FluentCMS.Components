using FluentCMS.Components.Browser.Data;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class PopoverTooltipAccessibilityTests(GalleryFixture gallery)
{
    // The presses that open each popover, in order: one opens from inside a dialog.
    private static readonly (string Page, string[] Openers, string Overlay)[] Popovers =
    [
        ("popover", ["#popover-filter-open"], "#popover-filter"),
        ("popover", ["#popover-rename-open"], "#popover-rename"),
        ("popover", ["#popover-roles-open"], "#popover-roles"),
        ("popover", ["#popover-view-open"], "#popover-view"),
        ("popover", ["#popover-bound-open"], "#popover-bound"),
        ("popover", ["#popover-dialog-open", "#popover-dialog-note-open"], "#popover-dialog-note"),
        ("tooltip", ["#tooltip-filter-open"], "#tooltip-filter"),
    ];

    private static readonly string[] Tooltips = ["#tooltip-edit", "#tooltip-bold", "#tooltip-link", "#tooltip-publish", "#tooltip-start", "#tooltip-star"];

    // Comfortable in light, then compact in dark and right to left: both densities, both themes, both directions.
    private static readonly GalleryOptions[] Looks =
    [
        new() { ReducedMotion = true },
        new() { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" },
    ];

    [Theory]
    [ModeData(Pages = ["popover", "tooltip"])]
    public Task GalleryPassesAxe(RenderMode mode, string page) => Accessibility.AssertNoViolationsAsync(gallery, mode, page);

    // A closed popover is not in the accessibility tree, so each is scanned while it is open. The markup is the same
    // in every mode.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenPopoverPassesAxeAndKeepsItsTargetsLargeEnoughInBothDensities(RenderMode mode)
    {
        foreach ((string path, string[] openers, string overlay) in Popovers)
        {
            foreach (GalleryOptions options in Looks)
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, path, options);
                IPage page = sample.Page;
                foreach (string opener in openers)
                {
                    await page.Locator(opener).ClickAsync();
                }

                await Expect(page.Locator(overlay)).ToBeVisibleAsync();
                await Accessibility.AssertNoViolationsAsync(page);
                await Wcag.AssertTargetSizesAsync(page);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenTooltipPassesAxeAndThePageKeepsItsTargetsLargeEnoughInBothDensities(RenderMode mode)
    {
        foreach (GalleryOptions options in Looks)
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", options);
            IPage page = sample.Page;
            await Expect(page.Locator("#tooltip-filter-open")).ToHaveAttributeAsync("aria-expanded", "false");
            await Wcag.AssertTargetSizesAsync(page);
            foreach (string control in Tooltips)
            {
                await page.Locator(control).HoverAsync();
                await Expect(page.Locator($"[id='{await page.Locator(control).GetAttributeAsync("interestfor")}']")).ToBeVisibleAsync();
                await Accessibility.AssertNoViolationsAsync(page);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task BothPagesReflowAtThreeHundredTwentyPixelsWithAPanelOpen(RenderMode mode)
    {
        foreach ((string path, string opener, string overlay) in new[] { ("popover", "#popover-filter-open", "#popover-filter"), ("tooltip", "#tooltip-filter-open", "#tooltip-filter") })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new GalleryOptions { Width = 320, Height = 640, ReducedMotion = true });
            IPage page = sample.Page;
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            await page.Locator(opener).ClickAsync();
            await Expect(page.Locator(overlay)).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            var box = await page.Locator(overlay).BoundingBoxAsync() ?? throw new InvalidOperationException("The popover has no box.");
            Assert.True(box.X >= 0 && box.X + box.Width <= 320, $"{overlay} spans {box.X} to {box.X + box.Width} of 320 pixels.");
        }
    }

    [Theory]
    [ModeData]
    public async Task OpeningAndClosingIsStillUnderReducedMotionAndTheShapesHoldInForcedColours(RenderMode mode)
    {
        await using (GalleryPage sample = await gallery.OpenAsync(mode, "popover", new GalleryOptions { ReducedMotion = true }))
        {
            IPage page = sample.Page;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
            KeyboardDriver keys = page.Keys();
            ILocator opener = page.Locator("#popover-filter-open");
            ILocator popover = page.Locator("#popover-filter");
            await Expect(opener).ToHaveAttributeAsync("aria-expanded", "false");
            await opener.ScrollIntoViewIfNeededAsync();
            await TabStart.BeforeAsync(page, "#popover-filter-open");
            await keys.TabAsync();
            await Expect(opener).ToBeFocusedAsync();
            await Expect(opener).ToHaveCSSAsync("outline-style", "solid");

            await Wcag.AssertNoMotionAsync(page, async () =>
            {
                await keys.PressAsync("Enter");
                await Expect(popover).ToBeVisibleAsync();
                await Expect(page.Locator("#popover-filter-active")).ToBeFocusedAsync();
            });
            // The border carries the shape where the shadow and the surface are gone.
            await Expect(popover).ToHaveCSSAsync("border-top-style", "solid");
            await Expect(popover).ToHaveCSSAsync("border-top-width", "1px");
            await Expect(page.Locator("#popover-filter-active")).ToHaveCSSAsync("outline-style", "solid");
            await Wcag.AssertNoMotionAsync(page, async () =>
            {
                await keys.PressAsync("Escape");
                await Expect(popover).ToBeHiddenAsync();
                await Expect(opener).ToBeFocusedAsync();
            });
        }

        await using (GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true }))
        {
            IPage page = sample.Page;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
            KeyboardDriver keys = page.Keys();
            await Expect(page.Locator("#tooltip-filter-open")).ToHaveAttributeAsync("aria-expanded", "false");
            ILocator tooltip = page.Locator($"[id='{await page.Locator("#tooltip-bold").GetAttributeAsync("interestfor")}']");
            await TabStart.BeforeAsync(page, "#tooltip-edit");
            await keys.TabAsync();
            await Expect(page.Locator("#tooltip-edit")).ToBeFocusedAsync();

            await Wcag.AssertNoMotionAsync(page, async () =>
            {
                await keys.TabAsync();
                await Expect(tooltip).ToBeVisibleAsync();
            });
            await Expect(tooltip).ToHaveCSSAsync("border-top-style", "solid");
            await Expect(tooltip).ToHaveCSSAsync("border-top-width", "1px");
            if (RunSettings.Browser == "chromium")
            {
                // The transparent border of the tooltip is drawn in a system colour, which is its only edge here.
                Assert.NotEqual("rgba(0, 0, 0, 0)", await tooltip.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
            }

            await Wcag.AssertNoMotionAsync(page, async () =>
            {
                await keys.PressAsync("Escape");
                await Expect(tooltip).ToBeHiddenAsync();
            });
        }
    }
}
