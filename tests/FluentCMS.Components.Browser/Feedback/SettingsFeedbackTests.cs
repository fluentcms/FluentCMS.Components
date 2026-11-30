using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// The settings screen: an error and the answer to a native submission are FlAlert content inside regions that exist
// before the messages do. Where the page is interactive, a save and a discard answer in the toast region of the frame,
// whose live regions are in the page before any toast as well.
public sealed class SettingsFeedbackTests(GalleryFixture gallery)
{
    // The live regions the screen itself has. A combobox, the list of a file drop zone, the toast region and the command
    // palette of the frame bring their own.
    private const string OwnLive = "main :is([role=status], [role=alert], [aria-live]):not(.fl-combobox *, .fl-file-drop-zone *, .fl-toast-region *, .fl-command-palette *)";

    [Theory]
    [ModeData]
    public async Task TheScreenHasItsLiveRegionsBeforeAnyMessageAndTheyAreEmpty(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings");
        IPage page = sample.Page;

        await Expect(page.Locator("#settings-save-status[role=status]")).ToHaveAttributeAsync("aria-label", "Save status");
        await Expect(page.Locator("#settings-error-region[role=alert]")).ToHaveCountAsync(1);
        foreach (string region in new[] { "#settings-save-status", "#settings-error-region" })
        {
            Assert.Equal(0, await page.Locator(region + " > *").CountAsync());
            Assert.True(await page.Locator(region).EvaluateAsync<bool>("el => el.getBoundingClientRect().height === 0"), region + " takes room before it has a message.");
        }

        Assert.Equal(0, await page.Locator("#settings-saved, #settings-error, .fl-toast").CountAsync());
        Assert.Equal(["settings-error-region", "settings-save-status"],
            (await page.Locator(OwnLive).EvaluateAllAsync<string[]>("els => els.map(el => el.id)")).Order(StringComparer.Ordinal));
        Assert.Equal(0, await page.Locator("#settings-save-status [role], #settings-error-region [role], #settings-save-status [aria-live], #settings-error-region [aria-live]").CountAsync());

        // The toasts have their two live regions from the start where the page can raise one, and none where it cannot.
        await Expect(page.Locator("main .fl-toast-region [aria-live]")).ToHaveCountAsync(mode.IsInteractive() ? 2 : 0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ErrorCorrectionSaveAndResetUpdateTheSameRegionsWithPlainContent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings");
        IPage page = sample.Page;
        await page.EvaluateAsync("""
            () => {
              for (const [i, selector] of ['#settings-save-status', '#settings-error-region', '.fl-toast-region [aria-live=polite]'].entries()) {
                document.querySelector(selector).flMark = i + 1;
              }
            }
            """);

        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The settings were not saved" })).ToHaveCountAsync(1);
        await Expect(page.Locator("#settings-error-region #settings-error")).ToBeVisibleAsync();
        Assert.Equal(0, await page.Locator("#settings-error [role], #settings-error [aria-live]").CountAsync());
        Assert.False(await page.Locator("#settings-error").EvaluateAsync<bool>("el => el.hasAttribute('role')"));
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);

        // A save that is accepted answers in the polite list of the toasts, and the status region of the page stays empty.
        await page.Locator("#settings-go-to-error").ClickAsync();
        await Expect(page.Locator("#set-page-size")).ToBeFocusedAsync();
        await page.Locator("#set-page-size").FillAsync("45");
        await page.Locator("#settings-save").ClickAsync();
        ILocator saved = page.Locator(".fl-toast-region [aria-live=polite] .fl-toast", new() { HasText = "Settings saved" });
        await Expect(saved).ToContainTextAsync("45 items per page");
        Assert.False(await saved.EvaluateAsync<bool>("toast => toast.hasAttribute('role') || toast.hasAttribute('aria-live')"));
        await Expect(page.Locator("#settings-save-status > *")).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        Assert.False(await page.Locator("#settings-error-region").EvaluateAsync<bool>("el => el.hasAttribute('aria-labelledby')"));

        await page.Locator("#set-name").FillAsync("Something else");
        await page.Locator("#settings-discard").ClickAsync();
        await Expect(page.Locator(".fl-toast-region [aria-live=polite] .fl-toast", new() { HasText = "Changes discarded" })).ToBeVisibleAsync();
        await Expect(page.Locator("#set-name")).ToHaveValueAsync("Northwind Journal");

        int[] marks = await page.EvaluateAsync<int[]>("""
            () => ['#settings-save-status', '#settings-error-region', '.fl-toast-region [aria-live=polite]'].map(selector => document.querySelector(selector).flMark)
            """);
        Assert.Equal([1, 2, 3], marks);
        Assert.Equal(2, await page.Locator(OwnLive).CountAsync());
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AfterAPostTheMessagesAreContentOfTheRegionsFromTheStart(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings");
        IPage page = sample.Page;

        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await Expect(page.Locator("#settings-error-region #settings-error")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The settings were not saved" })).ToHaveCountAsync(1);
        await page.Locator("#set-page-size").FillAsync("45");
        await page.Locator("#settings-save").ClickAsync();
        await Expect(page.Locator("#settings-save-status #settings-saved")).ToBeVisibleAsync();
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await Expect(page.Locator(".fl-toast, .fl-toast-region")).ToHaveCountAsync(0);
        Assert.Equal(2, await page.Locator(OwnLive).CountAsync());
    }
}
