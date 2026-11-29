using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// The staged settings screen: its messages are FlAlert content inside regions that exist before the messages do.
public sealed class SettingsFeedbackTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task TheScreenHasItsLiveRegionsBeforeAnyMessageAndTheyAreEmpty(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings");
        IPage page = sample.Page;

        await Expect(page.Locator("#settings-save-status[role=status]")).ToHaveAttributeAsync("aria-label", "Save status");
        await Expect(page.Locator("#settings-reset-status[role=status]")).ToHaveAttributeAsync("aria-label", "Reset status");
        await Expect(page.Locator("#settings-error-region[role=alert]")).ToHaveCountAsync(1);
        foreach (string region in new[] { "#settings-save-status", "#settings-reset-status", "#settings-error-region" })
        {
            Assert.Equal(0, await page.Locator(region + " > *").CountAsync());
            Assert.True(await page.Locator(region).EvaluateAsync<bool>("el => el.getBoundingClientRect().height === 0"), region + " takes room before it has a message.");
        }

        Assert.Equal(0, await page.Locator("#settings-saved, #settings-discarded, #settings-error").CountAsync());
        // Three regions for the messages; the only other live role of the screen is the preview note of the danger zone.
        Assert.Equal(3, await page.Locator("#settings-save-status, #settings-reset-status, #settings-error-region").CountAsync());
        Assert.Equal(["settings-error-region", "settings-preview-result", "settings-reset-status", "settings-save-status"],
            (await page.Locator("main [role=status], main [role=alert], main [aria-live]").EvaluateAllAsync<string[]>("els => els.map(el => el.id)")).Order(StringComparer.Ordinal));
        Assert.Equal(0, await page.Locator("#settings-save-status [role], #settings-reset-status [role], #settings-error-region [role], #settings-save-status [aria-live], #settings-error-region [aria-live], #settings-reset-status [aria-live]").CountAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ErrorCorrectionSaveAndResetUpdateTheSameRegionsWithPlainContent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings");
        IPage page = sample.Page;
        await page.EvaluateAsync("() => { for (const [i, id] of ['save', 'reset', 'error'].entries()) document.querySelector(id === 'error' ? '#settings-error-region' : `#settings-${id}-status`).flMark = i + 1; }");

        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The settings were not saved" })).ToHaveCountAsync(1);
        await Expect(page.Locator("#settings-error-region #settings-error")).ToBeVisibleAsync();
        Assert.Equal(0, await page.Locator("#settings-error [role], #settings-error [aria-live]").CountAsync());
        Assert.False(await page.Locator("#settings-error").EvaluateAsync<bool>("el => el.hasAttribute('role')"));

        await page.Locator("#settings-go-to-error").ClickAsync();
        await Expect(page.Locator("#set-page-size")).ToBeFocusedAsync();
        await page.Locator("#set-page-size").FillAsync("45");
        await page.Locator("#settings-save").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Save status" })).ToContainTextAsync("Settings saved");
        await Expect(page.Locator("#settings-save-status #settings-saved")).ToBeVisibleAsync();
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(1);
        Assert.False(await page.Locator("#settings-error-region").EvaluateAsync<bool>("el => el.hasAttribute('aria-labelledby')"));

        await page.Locator("#set-name").FillAsync("Something else");
        await page.Locator("#settings-discard").ClickAsync();
        await Expect(page.Locator("#settings-reset-status #settings-discarded")).ToHaveTextAsync("Changes discarded.");
        await Expect(page.Locator("#settings-saved")).ToHaveCountAsync(0);

        int[] marks = await page.EvaluateAsync<int[]>("() => [document.querySelector('#settings-save-status').flMark, document.querySelector('#settings-reset-status').flMark, document.querySelector('#settings-error-region').flMark]");
        Assert.Equal([1, 2, 3], marks);
        Assert.Equal(4, await page.Locator("main [role=status], main [role=alert], main [aria-live]").CountAsync());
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
        Assert.Equal(4, await page.Locator("main [role=status], main [role=alert], main [aria-live]").CountAsync());
    }
}
