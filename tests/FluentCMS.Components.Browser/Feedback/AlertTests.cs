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
        // The only live regions of the library are the alerts and empty states themselves, and none sits inside another.
        Assert.Empty(await page.Locator("main").EvaluateAsync<string[]>("""
            main => [...main.querySelectorAll('[role=status], [role=alert], [aria-live]')]
              .filter(el => !el.classList.contains('fl-alert') && !el.classList.contains('fl-empty-state'))
              .map(el => el.outerHTML.slice(0, 80))
            """));
        Assert.Equal(0, await page.Locator(".fl-alert .fl-alert, .fl-alert [role=status], .fl-alert [role=alert], .fl-alert [aria-live]").CountAsync());
        Assert.Equal(0, await page.Locator(".fl-alert > svg:not([aria-hidden=true])").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task AnAlertAddedToAnOpenPageIsAnnouncedWhereTheModeIsInteractive(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        await Expect(page.Locator("#alert-dynamic > *")).ToHaveCountAsync(0);

        if (!mode.IsInteractive())
        {
            await Expect(page.Locator("#alert-add-urgent")).ToBeDisabledAsync();
            await Expect(page.Locator("#alert-add-routine")).ToBeDisabledAsync();
            return;
        }

        await page.Locator("#alert-add-routine").ClickAsync();
        await page.Locator("#alert-add-urgent").ClickAsync();
        // Added after the page was open: the assistive tree gains a status and an alert, each a live region on its own.
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Saved", Exact = true })).ToHaveCountAsync(2);
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The changes were not saved", Exact = true })).ToHaveCountAsync(2);
        string snapshot = await page.Locator("#alert-dynamic").AriaSnapshotAsync();
        Assert.Contains("status", snapshot);
        Assert.Contains("alert", snapshot);
        Assert.Equal(0, await page.Locator("#alert-dynamic [aria-live], #alert-dynamic .fl-alert .fl-alert").CountAsync());
        Assert.Equal(["status", "alert"], await page.Locator("#alert-dynamic > .fl-alert").EvaluateAllAsync<string[]>("els => els.map(el => el.getAttribute('role'))"));
    }

    [Theory]
    [ModeData]
    public async Task ACallbackCloseButtonIsDrawnOnlyWhereTheCallbackCanRun(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "alert");
        IPage page = sample.Page;
        ILocator alert = page.Locator("#alert-callback");
        ILocator close = alert.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true });

        if (!mode.IsInteractive())
        {
            await Expect(alert).ToBeVisibleAsync();
            await Expect(close).ToHaveCountAsync(0);
            Assert.Equal(0, await alert.Locator("button").CountAsync());
            return;
        }

        await Expect(close).ToHaveCountAsync(1);
        KeyboardDriver keys = page.Keys();
        await close.FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#alert-callback")).ToHaveCountAsync(0);
        await Expect(page.Locator("#alert-callback-result")).ToContainTextAsync("Closed by the host");
        await page.Locator("#alert-callback-restore").ClickAsync();
        await Expect(page.Locator("#alert-callback button.fl-alert__close")).ToHaveCountAsync(1);
        await page.Locator("#alert-callback button.fl-alert__close").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(page.Locator("#alert-callback")).ToHaveCountAsync(0);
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
}
