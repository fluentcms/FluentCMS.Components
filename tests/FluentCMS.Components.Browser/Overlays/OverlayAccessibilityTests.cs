using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class OverlayAccessibilityTests(GalleryFixture gallery)
{
    // The presses that open each overlay, in order: two of them open from inside another.
    private static readonly (string[] Openers, string Overlay)[] Overlays =
    [
        (["#overlay-invite"], "#overlay-dialog"),
        (["#overlay-invite", "#overlay-roles-open"], "#overlay-roles"),
        (["#overlay-rename"], "#overlay-popover"),
        (["#overlay-actions-open"], "#overlay-actions"),
        (["#overlay-actions-open", "#overlay-archive-open"], "#overlay-archive"),
        (["#overlay-controlled-native"], "#overlay-controlled"),
        (["#overlay-tip-invoker"], "#overlay-tip"),
        (["#overlay-discard-open"], "#overlay-discard"),
        (["#overlay-notice-open"], "#overlay-notice"),
    ];

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "overlays");

    // A closed overlay is not in the accessibility tree, so each is scanned while it is open. The markup is the same
    // in every mode.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenOverlayPassesAxeAndKeepsItsTargetsLargeEnough(RenderMode mode)
    {
        foreach ((string[] openers, string overlay) in Overlays)
        {
            foreach (GalleryOptions options in new[] { new GalleryOptions { ReducedMotion = true }, new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" } })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays", options);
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
    public async Task ThePageAndAnOpenDialogReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays", new GalleryOptions { Width = 320, Height = 640 });
        IPage page = sample.Page;
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
        await page.Locator("#overlay-invite").ClickAsync();
        await Expect(page.Locator("#overlay-dialog")).ToBeVisibleAsync();
        await Wcag.AssertNoHorizontalScrollAsync(page);
        ILocator dialog = page.Locator("#overlay-dialog");
        var box = await dialog.BoundingBoxAsync() ?? throw new InvalidOperationException("The dialog has no box.");
        Assert.True(box.X >= 0 && box.X + box.Width <= 320, $"The dialog spans {box.X} to {box.X + box.Width} of 320 pixels.");
    }
}
