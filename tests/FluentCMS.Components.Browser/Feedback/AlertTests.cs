using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class AlertTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task RoutineAlertsAreStatusesAndAnUrgentOneIsAnAlertNamedByItsTitle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=static]")).ToBeVisibleAsync();

        await Expect(page.Locator("#tones .fl-alert[role=status]")).ToHaveCountAsync(6);
        await Expect(page.Locator("#alert-routine")).ToHaveAttributeAsync("role", "status");
        await Expect(page.Locator("#alert-urgent")).ToHaveAttributeAsync("role", "alert");
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The changes were not saved", Exact = true })).ToHaveCountAsync(1);
        await Expect(page.Locator("#alert-routine")).ToHaveAccessibleNameAsync("Saved");
        // Content that is in the page from the start is not an update: none of it sits inside a live region of the host's.
        Assert.Equal(0, await page.Locator("#alert-routine, #alert-urgent").EvaluateAllAsync<int>(
            "els => els.filter(el => el.parentElement.closest('[role=status], [role=alert], [aria-live]')).length"));
        // The only live roles of the page are alerts, empty states and the two regions that exist for updates, and none nests.
        Assert.Empty(await page.Locator("main").EvaluateAsync<string[]>("""
            main => [...main.querySelectorAll('[role=status], [role=alert], [aria-live]')]
              .filter(el => !el.classList.contains('fl-alert') && !el.classList.contains('fl-empty-state') && !el.id.startsWith('alert-live'))
              .map(el => el.outerHTML.slice(0, 80))
            """));
        Assert.Equal(0, await page.Locator("[role=status] [role=status], [role=status] [role=alert], [role=alert] [role=status], [role=alert] [role=alert], [aria-live] [role], [role] [aria-live]").CountAsync());
        Assert.Equal(0, await page.Locator(".fl-alert > svg:not([aria-hidden=true])").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task UpdatesGoIntoLiveRegionsThatExistBeforeTheMessagesAndNeverAddAnotherRegion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        ILocator routine = page.Locator("#alert-live");
        ILocator urgent = page.Locator("#alert-live-urgent");

        // At load: one polite and one assertive region, in the page and empty, with nothing visual to look at.
        await Expect(routine).ToHaveAttributeAsync("role", "status");
        await Expect(urgent).ToHaveAttributeAsync("role", "alert");
        Assert.Equal(0, await routine.Locator("> *").CountAsync());
        Assert.Equal(0, await urgent.Locator("> *").CountAsync());
        Assert.Equal("", (await routine.InnerTextAsync()).Trim());
        Assert.True(await routine.EvaluateAsync<bool>("el => el.getBoundingClientRect().height === 0"));

        if (!mode.IsInteractive())
        {
            await Expect(page.Locator("#alert-add-urgent")).ToBeDisabledAsync();
            await Expect(page.Locator("#alert-add-routine")).ToBeDisabledAsync();
            return;
        }

        await page.EvaluateAsync("() => { document.querySelector('#alert-live').flMark = 1; document.querySelector('#alert-live-urgent').flMark = 2; }");
        await page.Locator("#alert-add-routine").ClickAsync();
        await page.Locator("#alert-add-urgent").ClickAsync();

        // The same elements received the content: a screen reader sees a change in a region it already knows.
        int[] marks = await page.EvaluateAsync<int[]>("() => [document.querySelector('#alert-live').flMark, document.querySelector('#alert-live-urgent').flMark]");
        Assert.Equal([1, 2], marks);
        await Expect(routine.Locator("> .fl-alert")).ToHaveCountAsync(1);
        await Expect(urgent.Locator("> .fl-alert")).ToHaveCountAsync(1);
        await Expect(routine).ToContainTextAsync("The changes were saved (update 1).");
        await Expect(urgent).ToContainTextAsync("The connection was lost while saving (attempt 2).");
        // The messages are plain content: no role of their own, so nothing is announced twice.
        Assert.Equal(0, await page.Locator("#alert-live [role], #alert-live [aria-live], #alert-live-urgent [role], #alert-live-urgent [aria-live]").CountAsync());
        Assert.Equal(2, await page.Locator("main [id^=alert-live][role]").CountAsync());
        string tree = await routine.AriaSnapshotAsync();
        Assert.Contains("status", tree);
        Assert.Contains("The changes were saved (update 1).", tree);
        Assert.Contains("alert", await urgent.AriaSnapshotAsync());
        // A later update replaces the current message: a region holds one, so no earlier message is left to be read again.
        await page.Locator("#alert-add-routine").ClickAsync();
        await Expect(routine).ToContainTextAsync("The changes were saved (update 3).");
        await Expect(routine.Locator("> .fl-alert")).ToHaveCountAsync(1);
        Assert.DoesNotContain("update 1", await routine.InnerTextAsync());
        Assert.Equal(1, await page.EvaluateAsync<int>("() => document.querySelector('#alert-live').flMark"));
        Assert.Equal(2, await page.Locator("main [id^=alert-live][role]").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task ACallbackCloseButtonIsDrawnOnlyWhereTheCallbackCanRunAndFocusMovesToRestore(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;

        foreach ((string id, string restore, string role) in new[] { ("alert-callback", "alert-callback-restore", "status"), ("alert-urgent-callback", "alert-urgent-restore", "alert") })
        {
            ILocator alert = page.Locator("#" + id);
            await Expect(alert).ToHaveAttributeAsync("role", role);
            ILocator close = alert.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true });

            if (!mode.IsInteractive())
            {
                await Expect(close).ToHaveCountAsync(0);
                Assert.Equal(0, await alert.Locator("button").CountAsync());
                continue;
            }

            await Expect(close).ToHaveCountAsync(1);
            KeyboardDriver keys = page.Keys();
            await close.FocusAsync();
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#" + id)).ToHaveCountAsync(0);
            // The host hands focus to the next usable control, not to the page.
            await Expect(page.Locator("#" + restore)).ToBeFocusedAsync();
            await keys.PressAsync("Enter");
            await Expect(page.Locator($"#{id} button.fl-alert__close")).ToHaveCountAsync(1);
            await page.Locator($"#{id} button.fl-alert__close").FocusAsync();
            await keys.PressAsync("Space");
            await Expect(page.Locator("#" + id)).ToHaveCountAsync(0);
            await Expect(page.Locator("#" + restore)).ToBeFocusedAsync();
            await keys.PressAsync("Space");
            await Expect(page.Locator("#" + id)).ToHaveCountAsync(1);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ASubmitCloseWorksWithNoScriptAndKeepsTheLookOfThePage(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/alert?theme=dark&density=compact&dir=rtl").AbsoluteUri))?.Ok);
        ILocator close = page.Locator("#alert-plan").GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true });
        await Expect(close).ToHaveCountAsync(1);

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#alert-plan button.fl-alert__close", maxPresses: 120);
        IResponse response = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);

        Assert.True(response.Ok);
        var query = HttpUtility.ParseQueryString(new Uri(response.Url).Query);
        Assert.Equal("plan", query["alert-dismissed"]);
        Assert.Equal("dark", query["theme"]);
        Assert.Equal("compact", query["density"]);
        Assert.Equal("rtl", query["dir"]);
        await Expect(page.Locator("#alert-closed-result")).ToContainTextAsync("The alert was closed.");
        await Expect(page.Locator("#alert-plan")).ToHaveCountAsync(0);
        Assert.Equal("rtl", await page.Locator("html").GetAttributeAsync("dir"));
        await page.Locator("#alert-closed-result a").ClickAsync();
        await Expect(page.Locator("#alert-plan")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData]
    public async Task EveryCloseButtonHasTheNameCloseAndADecorativeIcon(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;

        ILocator buttons = page.Locator("main .fl-alert > button.fl-alert__close");
        Assert.True(await buttons.CountAsync() >= 9);
        string[] names = await buttons.EvaluateAllAsync<string[]>("els => els.map(el => el.getAttribute('aria-label'))");
        Assert.All(names, name => Assert.Equal("Close", name));
        Assert.Equal(0, await page.Locator("main .fl-alert__close svg:not([aria-hidden=true])").CountAsync());
        Assert.Equal(0, await page.Locator("main .fl-alert__close:not([type])").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task NoSubmitButtonOfThePageIsAKeyboardStopWithoutAFormToSubmit(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;

        // The states matrix draws real alerts, so its simulated buttons must not be dead controls.
        string[] orphans = await page.Locator("main").EvaluateAsync<string[]>("""
            main => [...main.querySelectorAll('button[type=submit]')]
              .filter(button => !button.form && !button.closest('[inert]') && !button.disabled && button.tabIndex >= 0)
              .map(button => button.outerHTML.slice(0, 100))
            """);
        Assert.Empty(orphans);
        // The one form of the page keeps its real working button.
        Assert.Equal(1, await page.Locator("#alert-form #alert-plan button[type=submit]").CountAsync());
        Assert.Equal(8, await page.Locator("#alert-states [inert] .fl-alert__close").CountAsync());
    }
}
