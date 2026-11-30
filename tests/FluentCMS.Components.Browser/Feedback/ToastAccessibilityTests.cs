using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// A toast is only there after code has raised it, so its look is checked in an interactive mode, with every variant
// raised first, and on the server alone: the markup of a toast is the same in WebAssembly, where the behaviour tests
// see it. The page with no toast is scanned in all three modes.
public sealed class ToastAccessibilityTests(GalleryFixture gallery)
{
    private const string Region = ".fl-toast-region";
    // The button that raises every tone and every shape, each until it is closed.
    private const int Variants = 6;

    private static readonly GalleryOptions Light = new() { ReducedMotion = true };
    private static readonly GalleryOptions DarkCompactRtl = new() { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" };

    private async Task<GalleryPage> OpenWithEveryVariantAsync(RenderMode mode, GalleryOptions options)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, "toast", options);
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        await sample.Page.Locator("#toast-all").ClickAsync();
        await Expect(sample.Page.Locator(".fl-toast")).ToHaveCountAsync(Variants);
        return sample;
    }

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "toast");

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task EveryVariantPassesAxeAndKeepsItsTargetsLargeEnoughInBothDensities(RenderMode mode)
    {
        foreach (GalleryOptions options in new[] { Light, DarkCompactRtl })
        {
            await using GalleryPage sample = await OpenWithEveryVariantAsync(mode, options);
            IPage page = sample.Page;
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            foreach (ILocator control in await page.Locator(".fl-toast button").AllAsync())
            {
                var box = await BoxAsync(control);
                Assert.True(box.Width >= 24 && box.Height >= 24, $"A control of a toast is {box.Width} by {box.Height} pixels.");
            }
        }
    }

    // The same toasts inside the open dialog, where the region is while the dialog is modal.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheToastsInAnOpenDialogPassAxeAndKeepTheirTargets(RenderMode mode)
    {
        foreach (GalleryOptions options in new[] { Light, DarkCompactRtl })
        {
            await using GalleryPage sample = await OpenWithEveryVariantAsync(mode, options);
            IPage page = sample.Page;
            await page.Locator("#toast-dialog-open").ClickAsync();
            await Expect(page.Locator("#toast-dialog")).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
            await page.Locator("#toast-dialog-remove").ClickAsync();
            await Expect(page.Locator($"#toast-dialog > {Region} .fl-toast")).ToHaveCountAsync(Variants + 1);
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task RightToLeftMirrorsTheCornerAndThePartsOfAToast(RenderMode mode)
    {
        await using GalleryPage sample = await OpenWithEveryVariantAsync(mode, new GalleryOptions { Direction = "rtl", ReducedMotion = true });
        IPage page = sample.Page;

        // The end of the line is the left.
        var region = await BoxAsync(page.Locator(Region));
        Assert.Equal(16, region.X, 0.5);
        ILocator failed = page.Locator(".fl-toast--danger");
        var icon = await BoxAsync(failed.Locator(":scope > .fl-icon"));
        var title = await BoxAsync(failed.Locator(".fl-toast__title"));
        var close = await BoxAsync(failed.Locator(".fl-toast__close"));
        Assert.True(close.X < title.X && title.X + title.Width <= icon.X + 0.5, "The icon, the text and the close button are not mirrored.");
        ILocator deleted = page.Locator(".fl-toast", new() { HasText = "Project deleted" });
        var action = await BoxAsync(deleted.Locator(".fl-toast__action"));
        Assert.True((await BoxAsync(deleted.Locator(".fl-toast__close"))).X < action.X, "The close button is not after the action.");

        await page.Locator("#toast-position-bottomstart").ClickAsync();
        await Expect(page.Locator(Region)).ToHaveClassAsync("fl-toast-region fl-toast-region--start");
        region = await BoxAsync(page.Locator(Region));
        Assert.Equal(await page.EvaluateAsync<int>("document.documentElement.clientWidth") - 16, region.X + region.Width, 0.5);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ForcedColoursKeepTheBorderOfAToastAndTheFocusOfItsButtons(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast", Light);
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        await FormsPage.FocusSettledAsync(page, mode);
        await page.Locator("#toast-static-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        ILocator toast = page.Locator(".fl-toast");
        await Expect(toast).ToBeVisibleAsync();
        await Expect(toast).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await toast.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));

        KeyboardDriver keys = page.Keys();
        await keys.TabToAsync(".fl-toast__close", maxPresses: 4);
        Assert.NotEqual("none", await toast.Locator(".fl-toast__close").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ThePageAndItsToastsReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await OpenWithEveryVariantAsync(mode, new GalleryOptions { Width = 320, Height = 900, Density = density, ReducedMotion = true });
            IPage page = sample.Page;
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            // The region keeps 16 pixels to both edges of the view, and no toast or control reaches past it.
            var region = await BoxAsync(page.Locator(Region));
            Assert.Equal(16, region.X, 0.5);
            Assert.Equal(await page.EvaluateAsync<int>("document.documentElement.clientWidth") - 32, region.Width, 0.5);
            foreach (ILocator part in await page.Locator(".fl-toast, .fl-toast button, .fl-toast p").AllAsync())
            {
                var box = await BoxAsync(part);
                Assert.True(box.X >= region.X - 0.5 && box.X + box.Width <= region.X + region.Width + 0.5, "A part of a toast reaches past the region.");
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ReducedMotionHoldsWhileAToastComesAndItsActionIsUsed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast", Light);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator toast = page.Locator(".fl-toast", new() { HasText = "Project deleted" });
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#toast-delete").ClickAsync();
            await Expect(toast).ToBeVisibleAsync();
            await Expect(toast).ToHaveCSSAsync("opacity", "1");
            await toast.Locator(".fl-toast__action").ClickAsync();
            await Expect(toast).ToBeHiddenAsync();
        });
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Undo ran 1 times");
    }

    // The positive control of the test above: without the preference a toast does fade in and rise.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task WithoutThePreferenceAToastComesWithATransition(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = sample.Page;
        await page.Locator("#toast-fail").ClickAsync();
        ILocator toast = page.Locator(".fl-toast");
        await Expect(toast).ToBeVisibleAsync();
        Assert.NotEqual(0, await toast.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
        Assert.Equal(0, await toast.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
