using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// FlToastRegion.Limit on the Limit section of the Toast page (decision record 0022). The insertions into the live
// regions are counted as in ToastAnnouncementTests; what a screen reader says is the manual pass of issue 99.
public sealed class ToastLimitTests(GalleryFixture gallery)
{
    private const string Region = ".fl-toast-region";

    private static async Task<IPage> LimitedAsync(GalleryPage sample, RenderMode mode)
    {
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        await page.Locator("#toast-limit").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#toast-limit")).ToHaveAttributeAsync("aria-pressed", "true");
        return page;
    }

    private static async Task<string[]> TitlesAsync(IPage page) =>
        [.. await page.Locator($"{Region} .fl-toast__title").AllTextContentsAsync()];

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheRegionDrawsThreeAndEveryToastIsInsertedIntoItsLiveRegionOnce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await LimitedAsync(sample, mode);
        await ToastAnnouncementTests.RecordAsync(page);

        // Five errors in one event: the two that leave before any render drew them are read, unseen, in their list.
        await page.Locator("#toast-burst").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(3);
        Assert.Equal(["Page 3 was not saved", "Page 4 was not saved", "Page 5 was not saved"], await TitlesAsync(page));
        await Expect(page.Locator($"{Region} [aria-live=assertive] > .fl-toast-region__announcement")).ToHaveTextAsync(["Page 1 was not saved", "Page 2 was not saved"]);
        await page.WaitForFunctionAsync("() => window.flInserted.length === 5");
        Assert.Equal(
            ["Page 1", "Page 2", "Page 3", "Page 4", "Page 5"],
            (await ToastAnnouncementTests.InsertedAsync(page)).Select(insertion =>
            {
                Assert.Equal("assertive", insertion.Live);
                return insertion.Text[..6];
            }).Order());

        // One more: the oldest drawn toast leaves, and only the new one is inserted.
        await page.Locator("#toast-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast", new() { HasText = "Project saved" })).ToBeVisibleAsync();
        Assert.Equal(["Page 4 was not saved", "Page 5 was not saved", "Project saved"], await TitlesAsync(page));
        ToastAnnouncementTests.Insertion[] inserted = await ToastAnnouncementTests.InsertedAsync(page);
        Assert.Equal(6, inserted.Length);
        Assert.Equal("polite", inserted[^1].Live);

        // The keyboard still reaches the close button of a drawn toast, and closing it brings back no older one.
        await page.Locator(".fl-toast", new() { HasText = "Page 4" }).Locator(".fl-toast__close").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(2);
        Assert.Equal(6, (await ToastAnnouncementTests.InsertedAsync(page)).Length);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ALimitedRegionPassesAxeAndReflowsAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (GalleryOptions options in new[] { new GalleryOptions { ReducedMotion = true }, new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" } })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "toast", options);
            IPage page = await LimitedAsync(sample, mode);
            await page.Locator("#toast-burst").ClickAsync();
            await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(3);
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }

        await using GalleryPage narrow = await gallery.OpenAsync(mode, "toast", new GalleryOptions { Width = 320, Height = 900, ReducedMotion = true });
        IPage small = await LimitedAsync(narrow, mode);
        await small.Locator("#toast-burst").ClickAsync();
        await Expect(small.Locator(".fl-toast")).ToHaveCountAsync(3);
        await Wcag.AssertNoHorizontalScrollAsync(small);
        await Wcag.AssertTargetSizesAsync(small);
    }
}
