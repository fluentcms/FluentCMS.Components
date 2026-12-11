using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TableTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task RowsMoveAndSelectByStableIdentityWithoutSelectingAnotherPage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator first = page.Locator("#table-reviews [data-fl-table-row='rv-42']");
        ILocator second = page.Locator("#table-reviews [data-fl-table-row='rv-17']");
        await first.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(second).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(second.GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-17, rv-42, rv-off-page");
        ILocator header = page.Locator("#table-reviews thead input[type=checkbox]");
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        await header.CheckAsync();
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-17, rv-42, rv-63, rv-off-page");
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", false);
        await Expect(header).ToBeCheckedAsync();
        await header.UncheckAsync();
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-off-page");
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", false);
        await Expect(header).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("3");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScriptlessSortNavigatesAndSelectedIdReachesTheFormReceiver(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/table?theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator table = page.Locator("#table-reviews");
        await Expect(table.Locator("thead input[type=checkbox]")).ToBeHiddenAsync();
        await Expect(table.Locator("[data-fl-table-row][tabindex]")).ToHaveCountAsync(0);
        await Expect(table.Locator("tbody tr").First).ToHaveAttributeAsync("data-fl-table-row", "rv-42");
        IResponse sorted = await page.RunAndWaitForResponseAsync(() => table.GetByRole(AriaRole.Link, new() { Name = "Title" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(sorted.Ok);
        Assert.Contains("sort=title", sorted.Url, StringComparison.Ordinal);
        await Expect(table.Locator("tbody tr").First).ToHaveAttributeAsync("data-fl-table-row", "rv-17");
        await AssertSettingsAsync(page, sorted.Url);
        await table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Harbor access review" }).UncheckAsync();
        await table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Archive retention review" }).CheckAsync();
        await table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Field audit" }).CheckAsync();
        IResponse posted = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Send selected IDs" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
        Assert.True(posted.Ok);
        Assert.Contains("sort=title", posted.Url, StringComparison.Ordinal);
        Assert.Contains("selected=rv-17", posted.Request.PostData, StringComparison.Ordinal);
        Assert.Contains("selected=rv-63", posted.Request.PostData, StringComparison.Ordinal);
        Assert.DoesNotContain("selected=rv-42", posted.Request.PostData, StringComparison.Ordinal);
        Assert.DoesNotContain("rv-off-page", posted.Request.PostData, StringComparison.Ordinal);
        await Expect(page.Locator("#table-submitted")).ToHaveTextAsync("rv-17, rv-63");
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-17, rv-63, rv-off-page");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EnhancedDensityMergeKeepsMixedHeaderAndRovingRowsOnTheRetainedTable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-reviews");
        ILocator header = table.Locator("thead input[type=checkbox]");
        await Expect(header).ToBeVisibleAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        await table.EvaluateAsync("""
            table => {
              window.retainedTable = table;
              Blazor.addEventListener('enhancedload', () => { window.tableEnhanced = true; });
            }
            """);

        await page.GetByRole(AriaRole.Group, new() { Name = "Density" }).GetByRole(AriaRole.Link, new() { Name = "Compact" }).ClickAsync();
        await page.WaitForFunctionAsync("() => window.tableEnhanced === true", null, new() { Timeout = 10_000 });
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
        Assert.True(await table.EvaluateAsync<bool>("table => table === window.retainedTable"));
        await Expect(header).ToBeVisibleAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        ILocator stop = table.Locator("tr[data-fl-table-row][tabindex='0']");
        await Expect(stop).ToHaveCountAsync(1);
        await stop.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(table.Locator("[data-fl-table-row='rv-17']")).ToBeFocusedAsync();
        await Expect(stop).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task OnlyUncancelledNativeResetRestoresMixedHeaderWithoutChangeEvents(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-reviews");
        ILocator header = table.Locator("thead input[type=checkbox]");
        ILocator rows = table.Locator("input[data-fl-table-check]:checked");
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        await header.CheckAsync();
        await Expect(rows).ToHaveCountAsync(3);
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", false);

        ILocator form = page.Locator("#reviews form");
        await form.EvaluateAsync("""
            form => {
              window.tableResetChanges = 0;
              form.addEventListener('change', () => window.tableResetChanges++);
              form.addEventListener('reset', event => event.preventDefault(), { once: true });
              form.reset();
            }
            """);
        await Expect(rows).ToHaveCountAsync(3);
        await Expect(header).ToBeCheckedAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", false);

        await form.EvaluateAsync("form => form.reset()");
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToHaveAttributeAsync("value", "rv-42");
        await Expect(header).Not.ToBeCheckedAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        Assert.Equal(0, await page.EvaluateAsync<int>("window.tableResetChanges"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NativeResetOfABoundTableKeepsTheSelectionTheHostHolds(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-reviews");
        ILocator header = table.Locator("thead input[type=checkbox]");
        await table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Archive retention review" }).CheckAsync();
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-17, rv-42, rv-off-page");

        ILocator form = page.Locator("#reviews form");
        foreach (bool cancel in new[] { true, false })
        {
            await form.EvaluateAsync("""
                async (form, cancel) => {
                  if (cancel) form.addEventListener('reset', event => event.preventDefault(), { once: true });
                  form.reset();
                  await new Promise(resolve => setTimeout(resolve, 0));
                }
                """, cancel);
            await Expect(table.Locator("input[data-fl-table-check]:checked")).ToHaveCountAsync(2);
            Assert.Equal("rv-42,rv-17|rv-42,rv-17", await form.EvaluateAsync<string>("""
                form => [...form.querySelectorAll('[data-fl-table-checked="true"]')].map(box => box.value) + '|'
                  + new FormData(form).getAll('selected')
                """));
            await Expect(header).Not.ToBeCheckedAsync();
            await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
            await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-17, rv-42, rv-off-page");
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task HostAppliesOrderedSortAndCanRejectBothSortAndSelection(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-reviews");
        ILocator primary = table.Locator("thead a").Nth(1);
        ILocator score = table.Locator("thead th.fl-table__num a");
        ILocator status = page.Locator("#table-sort");
        ILocator rows = table.Locator("tbody tr[data-fl-table-row]");
        string address = page.Url;

        await primary.PressAsync("Enter");
        await Expect(status).ToHaveTextAsync("status:asc");
        await Expect(table.Locator("tbody tr").First).ToHaveAttributeAsync("data-fl-table-row", "rv-17");
        await Expect(primary).ToBeFocusedAsync();
        Assert.Equal(address, page.Url);

        await score.ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(status).ToHaveTextAsync("status:asc,score:asc");
        Assert.Equal(["rv-17", "rv-63", "rv-42"], await RowIdsAsync(rows));
        await score.ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(status).ToHaveTextAsync("status:asc,score:desc");
        Assert.Equal(["rv-17", "rv-42", "rv-63"], await RowIdsAsync(rows));
        await Expect(table.Locator("[aria-sort]")).ToHaveCountAsync(1);
        await Expect(table.Locator("[aria-sort]")).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(score).ToHaveAccessibleNameAsync(new System.Text.RegularExpressions.Regex("Sort key 2, descending"));

        await page.Locator("#table-reject").ClickAsync();
        await primary.PressAsync("Enter");
        await Expect(page.Locator("#table-sort-requests")).ToHaveTextAsync("4");
        await Expect(status).ToHaveTextAsync("status:asc,score:desc");
        Assert.Equal(["rv-17", "rv-42", "rv-63"], await RowIdsAsync(rows));

        ILocator header = table.Locator("thead input[type=checkbox]");
        ILocator archive = table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Archive retention review" });
        await archive.ClickAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("1");
        await Expect(archive).Not.ToBeCheckedAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);

        await header.ClickAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("2");
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-42, rv-off-page");
        await Expect(archive).Not.ToBeCheckedAsync();
        await Expect(table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Harbor access review" })).ToBeCheckedAsync();
        await Expect(header).ToHaveJSPropertyAsync("indeterminate", true);
        await Expect(header).Not.ToBeCheckedAsync();

        await page.Locator("#table-host-select").ClickAsync();
        await Expect(page.Locator("#table-selection")).ToHaveTextAsync("rv-63, rv-off-page");
        await Expect(table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Field audit" })).ToBeCheckedAsync();
        await Expect(table.GetByRole(AriaRole.Checkbox, new() { Name = "Select Harbor access review" })).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("2");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task KeyedRowFocusSurvivesReorderAndNestedControlsKeepTheirKeys(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-reviews");
        ILocator archive = table.Locator("[data-fl-table-row='rv-17']");
        KeyboardDriver keys = page.Keys();
        ILocator rowStop = table.Locator("tr[data-fl-table-row][tabindex='0']");
        await Expect(rowStop).ToHaveCountAsync(1);
        await table.Locator("thead a").Last.FocusAsync();
        await keys.TabAsync();
        await Expect(rowStop).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(archive).ToBeFocusedAsync();

        ILocator link = archive.GetByRole(AriaRole.Link);
        await link.FocusAsync();
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("Space");
        await Expect(link).ToBeFocusedAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("0");

        ILocator action = archive.GetByRole(AriaRole.Button, new() { Name = "Inspect Archive retention review" });
        await action.PressAsync("Space");
        await Expect(page.Locator("#table-actions")).ToHaveTextAsync("1");
        await Expect(action).ToBeFocusedAsync();
        await Expect(page.Locator("#table-requests")).ToHaveTextAsync("0");

        ILocator harbor = table.Locator("[data-fl-table-row='rv-42']");
        ILocator rows = table.Locator("tbody tr[data-fl-table-row]");
        await Expect(rows.First).ToHaveAttributeAsync("data-fl-table-row", "rv-42");
        await harbor.FocusAsync();
        await harbor.EvaluateAsync("el => { window.retainedTableRow = el; }");
        // A host-triggered update should not steal focus by clicking its trigger in this check.
        await page.Locator("#table-reverse").DispatchEventAsync("click");
        await Expect(rows.Last).ToHaveAttributeAsync("data-fl-table-row", "rv-42");
        await Expect(harbor).ToBeFocusedAsync();
        Assert.True(await rows.Last.EvaluateAsync<bool>("el => el === window.retainedTableRow"));

        await keys.PressAsync("ArrowUp");
        await Expect(archive).ToBeFocusedAsync();
        await page.Locator("#table-remove").DispatchEventAsync("click");
        await Expect(archive).ToHaveCountAsync(0);
        await Expect(table.Locator("[data-fl-table-row='rv-42']")).ToBeFocusedAsync();
        await Expect(table.Locator("[data-fl-table-row][tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task LeavingFocusOnTheBackgroundIsNotUndoneByALaterHostUpdate(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator rows = page.Locator("#table-reviews tbody tr[data-fl-table-row]");
        await rows.First.FocusAsync();
        await Expect(rows.First).ToBeFocusedAsync();
        await page.GetByText("The checkboxes select the visible page only.", new() { Exact = false }).ClickAsync();
        await Expect(page.Locator("body")).ToBeFocusedAsync();

        await page.Locator("#table-reverse").DispatchEventAsync("click");
        await Expect(rows.Last).ToHaveAttributeAsync("data-fl-table-row", "rv-42");
        await Expect(page.Locator("body")).ToBeFocusedAsync();
    }

    // #206: a failed read has no table API. The host passes no rows and puts an alert with Try again in Empty.
    [Theory]
    [ModeData]
    public async Task FailedReadKeepsTheHeaderAndTryAgainBringsTheRowsWithFocusOnTheHeading(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.GetByRole(AriaRole.Table, new() { Name = "Archived reviews", Exact = true });
        ILocator alert = table.GetByRole(AriaRole.Alert);
        ILocator heading = page.Locator("#table-failed-title");
        ILocator rows = table.Locator("tbody tr[data-fl-table-row]");
        await Expect(alert).ToContainTextAsync("The archived reviews could not be loaded");
        await Expect(page.GetByRole(AriaRole.Region, new() { Name = "Archived reviews", Exact = true })).ToBeVisibleAsync();
        await Expect(table.Locator("thead th[scope=col]")).ToHaveCountAsync(5);
        await Expect(table.Locator("thead a")).ToHaveCountAsync(3);
        await Expect(table.Locator("thead input[type=checkbox]")).ToBeDisabledAsync();
        await Expect(rows).ToHaveCountAsync(0);

        await alert.GetByRole(AriaRole.Button, new() { Name = "Try again" }).FocusAsync();
        if (mode == RenderMode.Static)
        {
            IResponse read = await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Enter"),
                response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
            Assert.True(read.Ok);
            Assert.Contains("failed-read=2", read.Url, StringComparison.Ordinal);
        }
        else
        {
            await table.EvaluateAsync("""
                table => {
                  window.failedReadBusy = false;
                  window.failedReadAlertWhileBusy = null;
                  new MutationObserver(() => {
                    if (table.getAttribute('aria-busy') !== 'true') return;
                    window.failedReadBusy = true;
                    window.failedReadAlertWhileBusy ??= table.querySelector('[role=alert]') !== null;
                  }).observe(table, { attributes: true, attributeFilter: ['aria-busy'] });
                }
                """);
            await page.Keyboard.PressAsync("Enter");
            await Expect(heading).ToBeFocusedAsync();
        }

        await Expect(rows).ToHaveCountAsync(3);
        await Expect(table.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(page.Locator("#table-failed-result")).ToHaveAttributeAsync("role", "status");
        await Expect(page.Locator("#table-failed-result")).ToHaveTextAsync("3 archived reviews loaded.");
        await Expect(heading).ToBeFocusedAsync();
        if (mode != RenderMode.Static)
        {
            Assert.True(await page.EvaluateAsync<bool>("() => window.failedReadBusy"));
            Assert.False(await page.EvaluateAsync<bool>("() => window.failedReadAlertWhileBusy"), "The alert stayed while the next read ran.");
            await Expect(table.Locator("thead input[type=checkbox]")).ToBeEnabledAsync();
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SortWhileTheReadHasFailedIsANewRead(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-failed-reviews");
        ILocator title = table.Locator("thead").GetByRole(AriaRole.Link, new() { Name = "Title" });
        string address = page.Url;
        await Expect(table.GetByRole(AriaRole.Alert)).ToHaveCountAsync(1);
        await title.PressAsync("Enter");
        await Expect(table.Locator("tbody tr").First).ToHaveAttributeAsync("data-fl-table-row", "rv-17");
        await Expect(table.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(table.Locator("th[aria-sort]")).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(title).ToBeFocusedAsync();
        Assert.Equal(address, page.Url);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScriptlessTryAgainAndSortLoadTheNextReadAndKeepTheSettings(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/table?theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator table = page.Locator("#table-failed-reviews");
        await Expect(table.GetByRole(AriaRole.Alert)).ToContainTextAsync("The archived reviews could not be loaded");

        IResponse read = await page.RunAndWaitForResponseAsync(() => table.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(read.Ok);
        Assert.Contains("failed-read=2", read.Url, StringComparison.Ordinal);
        await Expect(table.Locator("tbody tr[data-fl-table-row]")).ToHaveCountAsync(3);
        await Expect(page.Locator("#table-failed-title")).ToBeFocusedAsync();
        await AssertSettingsAsync(page, read.Url);

        IResponse sorted = await page.RunAndWaitForResponseAsync(() => table.Locator("thead").GetByRole(AriaRole.Link, new() { Name = "Title" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(sorted.Ok);
        Assert.Contains("failed-sort=title", sorted.Url, StringComparison.Ordinal);
        await Expect(table.Locator("tbody tr").First).ToHaveAttributeAsync("data-fl-table-row", "rv-17");
        await AssertSettingsAsync(page, sorted.Url);
    }

    // The settings of the gallery that a page loaded without script keeps from the address it came from.
    private static async Task AssertSettingsAsync(IPage page, string url)
    {
        foreach (string setting in new[] { "theme=dark", "density=compact", "dir=rtl" })
        {
            Assert.Contains(setting, url, StringComparison.Ordinal);
        }
        ILocator root = page.Locator("html");
        await Expect(root).ToHaveAttributeAsync("data-fl-theme", "dark");
        await Expect(root).ToHaveAttributeAsync("data-fl-density", "compact");
        await Expect(root).ToHaveAttributeAsync("dir", "rtl");
    }

    private static Task<string[]> RowIdsAsync(ILocator rows) => rows.EvaluateAllAsync<string[]>("els => els.map(el => el.dataset.flTableRow)");
}
