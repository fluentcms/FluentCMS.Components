using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// The single-choice and row activation recipes of #154: a radio in a templated cell, a title link and a separate
// row action, with no table API for either.
public sealed class TableChoiceTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task KeyboardChoosesExactlyOneRowAndTheChoiceSurvivesASort(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-choose-reviews");
        ILocator rows = table.Locator("tbody tr[data-fl-table-row]");
        ILocator chosen = table.Locator("input[type=radio]:checked");
        KeyboardDriver keys = page.Keys();

        await Expect(table.Locator("input[type=checkbox]")).ToHaveCountAsync(0);
        await Expect(table.GetByRole(AriaRole.Radio)).ToHaveCountAsync(3);
        await Expect(table.Locator("input[type=radio][name=chosen]")).ToHaveCountAsync(3);
        await Expect(chosen).ToHaveCountAsync(0);
        Assert.Equal(["rv-42", "rv-17", "rv-63"], await RowIdsAsync(rows));

        ILocator stop = table.Locator("tr[data-fl-table-row][tabindex='0']");
        await Expect(stop).ToHaveCountAsync(1);
        await table.Locator("thead a").Last.FocusAsync();
        await keys.TabAsync();
        await Expect(stop).ToBeFocusedAsync();
        await keys.TabAsync();
        ILocator harbor = table.GetByRole(AriaRole.Radio, new() { Name = "Choose Harbor access review", Exact = true });
        await Expect(harbor).ToBeFocusedAsync();
        await keys.PressAsync("Space");
        await Expect(harbor).ToBeCheckedAsync();

        await keys.PressAsync("ArrowDown");
        ILocator archive = table.GetByRole(AriaRole.Radio, new() { Name = "Choose Archive retention review", Exact = true });
        await Expect(archive).ToBeFocusedAsync();
        await Expect(archive).ToBeCheckedAsync();
        await Expect(chosen).ToHaveCountAsync(1);
        Assert.True(await table.EvaluateAsync<bool>("""
            table => {
              const look = id => getComputedStyle(table.querySelector(`[data-fl-table-row="${id}"]`)).getPropertyValue('--fl-table-row-bg');
              return look('rv-17') !== look('rv-42') && look('rv-42') === look('rv-63');
            }
            """));
        if (mode != RenderMode.Static)
        {
            await Expect(page.Locator("#table-chosen")).ToHaveTextAsync("rv-17");
        }

        await keys.TabAsync();
        await Expect(table.Locator("[data-fl-table-row='rv-17']").GetByRole(AriaRole.Link)).ToBeFocusedAsync();

        ILocator confirm = page.GetByRole(AriaRole.Button, new() { Name = "Use the chosen review" });
        await confirm.FocusAsync();
        if (mode == RenderMode.Static)
        {
            IResponse posted = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"),
                response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
            Assert.True(posted.Ok);
            Assert.Contains("chosen=rv-17", posted.Request.PostData, StringComparison.Ordinal);
            Assert.DoesNotContain("chosen=rv-42", posted.Request.PostData, StringComparison.Ordinal);
            await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        }
        else
        {
            await keys.PressAsync("Enter");
        }
        await Expect(page.Locator("#table-confirmed")).ToHaveTextAsync("rv-17");
        await Expect(page.Locator("#table-chosen")).ToHaveTextAsync("rv-17");
        await Expect(archive).ToBeCheckedAsync();

        ILocator titleSort = table.Locator("thead").GetByRole(AriaRole.Link, new() { Name = "Title" });
        await titleSort.FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(table.Locator("thead th[aria-sort]")).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(rows.First).ToHaveAttributeAsync("data-fl-table-row", "rv-17");
        Assert.Equal(["rv-17", "rv-63", "rv-42"], await RowIdsAsync(rows));
        await Expect(archive).ToBeCheckedAsync();
        await Expect(chosen).ToHaveCountAsync(1);
        await Expect(page.Locator("#table-chosen")).ToHaveTextAsync("rv-17");
        if (mode == RenderMode.Static)
        {
            Assert.Contains("pick=rv-17", page.Url, StringComparison.Ordinal);
        }
        else
        {
            await Expect(titleSort).ToBeFocusedAsync();
        }

        // The choice changes from its new place, and the arrows follow the new order.
        await archive.FocusAsync();
        await keys.PressAsync("ArrowDown");
        ILocator audit = table.GetByRole(AriaRole.Radio, new() { Name = "Choose Field audit", Exact = true });
        await Expect(audit).ToBeCheckedAsync();
        await Expect(chosen).ToHaveCountAsync(1);
        if (mode != RenderMode.Static)
        {
            await Expect(page.Locator("#table-chosen")).ToHaveTextAsync("rv-63");
        }
    }

    [Theory]
    [ModeData]
    public async Task TitleLinkAndRowActionActAloneAndEnterOnTheRowDoesNothing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-choose-reviews");
        KeyboardDriver keys = page.Keys();
        string address = page.Url;

        ILocator audit = table.Locator("[data-fl-table-row='rv-63']");
        await audit.FocusAsync();
        await keys.PressAsync("Enter");
        await keys.PressAsync("Space");
        await Expect(audit).ToBeFocusedAsync();
        await Expect(table.Locator("input[type=radio]:checked")).ToHaveCountAsync(0);

        // Space on the radio chooses and opens nothing. While no radio of the group is chosen, Firefox lets Tab reach only
        // the first of them, so there the radio of this row gets focus directly.
        if (RunSettings.Browser == "firefox")
        {
            await audit.GetByRole(AriaRole.Radio).FocusAsync();
        }
        else
        {
            await keys.TabAsync();
        }
        await keys.PressAsync("Space");
        await Expect(audit.GetByRole(AriaRole.Radio)).ToBeCheckedAsync();
        await keys.TabAsync();
        ILocator link = audit.GetByRole(AriaRole.Link, new() { Name = "Field audit" });
        await Expect(link).ToBeFocusedAsync();
        await keys.TabAsync();
        ILocator preview = audit.GetByRole(AriaRole.Button, new() { Name = "Preview Field audit" });
        await Expect(preview).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await keys.PressAsync("Space");
        await Expect(preview).ToBeFocusedAsync();
        if (mode != RenderMode.Static)
        {
            await Expect(page.Locator("#table-previewed")).ToHaveTextAsync("rv-63");
        }
        await Expect(page.Locator("#table-opened")).ToHaveTextAsync("none");
        Assert.Equal(address, page.Url);

        await keys.ShiftTabAsync();
        await Expect(link).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#table-opened")).ToHaveTextAsync("rv-63");
        Assert.Contains("open=rv-63", page.Url, StringComparison.Ordinal);
        // Without a post, a static page has not heard the choice, so only an interactive one carries it on.
        if (mode != RenderMode.Static)
        {
            await Expect(table.Locator("[data-fl-table-row='rv-63']").GetByRole(AriaRole.Radio)).ToBeCheckedAsync();
            Assert.Contains("pick=rv-63", page.Url, StringComparison.Ordinal);
            await Expect(page.Locator("#table-previewed")).ToHaveTextAsync("rv-63");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScriptlessRadioPostsTheChosenIdAndItsLinksCarryIt(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/table?theme=dark&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator table = page.Locator("#table-choose-reviews");
        await Expect(table.Locator("thead input")).ToHaveCountAsync(0);

        await table.GetByRole(AriaRole.Radio, new() { Name = "Choose Harbor access review" }).CheckAsync();
        await table.GetByRole(AriaRole.Radio, new() { Name = "Choose Field audit" }).CheckAsync();
        IResponse posted = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Use the chosen review" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
        Assert.True(posted.Ok);
        Assert.Contains("chosen=rv-63", posted.Request.PostData, StringComparison.Ordinal);
        Assert.DoesNotContain("rv-42", posted.Request.PostData, StringComparison.Ordinal);
        await Expect(page.Locator("#table-confirmed")).ToHaveTextAsync("rv-63");
        await Expect(table.Locator("input[type=radio]:checked")).ToHaveAttributeAsync("value", "rv-63");

        IResponse sorted = await page.RunAndWaitForResponseAsync(() => table.Locator("thead").GetByRole(AriaRole.Link, new() { Name = "Score" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(sorted.Ok);
        Assert.Contains("choose-sort=score", sorted.Url, StringComparison.Ordinal);
        Assert.Contains("pick=rv-63", sorted.Url, StringComparison.Ordinal);
        Assert.Contains("theme=dark", sorted.Url, StringComparison.Ordinal);
        Assert.Equal(["rv-17", "rv-63", "rv-42"], await RowIdsAsync(table.Locator("tbody tr[data-fl-table-row]")));
        await Expect(table.Locator("input[type=radio]:checked")).ToHaveAttributeAsync("value", "rv-63");

        IResponse opened = await page.RunAndWaitForResponseAsync(() => table.GetByRole(AriaRole.Link, new() { Name = "Harbor access review" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(opened.Ok);
        Assert.Contains("open=rv-42", opened.Url, StringComparison.Ordinal);
        Assert.Contains("pick=rv-63", opened.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#table-opened")).ToHaveTextAsync("rv-42");
        await Expect(table.Locator("input[type=radio]:checked")).ToHaveAttributeAsync("value", "rv-63");
    }

    // A column marked Choice is as narrow as its radio, with its title hidden but still the name of the column.
    [Theory]
    [ModeData]
    public async Task AChoiceColumnIsAsNarrowAsItsRadioAndKeepsAHiddenTitle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        ILocator table = sample.Page.Locator("#table-choose-reviews");

        await Expect(table.GetByRole(AriaRole.Columnheader, new() { Name = "Chosen", Exact = true })).ToHaveClassAsync("fl-table__select");
        string[] faults = await table.EvaluateAsync<string[]>("""
            table => {
              const cells = [...table.querySelectorAll(':scope > :is(thead, tbody) > tr > :first-child')];
              const radio = Math.max(...cells.map(cell => cell.querySelector('.fl-radio')?.getBoundingClientRect().width ?? 0));
              return cells.flatMap(cell => {
                const style = getComputedStyle(cell);
                const room = cell.getBoundingClientRect().width - parseFloat(style.paddingInlineStart) - parseFloat(style.paddingInlineEnd);
                return room > radio + 1 ? [`${cell.localName} is ${room}px wide inside for a radio of ${radio}px`] : [];
              });
            }
            """);
        Assert.True(faults.Length == 0, string.Join("; ", faults));
    }

    // A picker's selection has no checkbox for the page: its header holds a hidden title, and each checkbox is named
    // by the host. A host that refuses a third choice gets its checkbox back unchecked, by the script where code runs.
    [Theory]
    [ModeData]
    public async Task ASelectionWithATitleHasNoPageCheckboxAndTheHostNamesAndRefusesRows(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-several-reviews");
        ILocator linked = page.Locator("#table-linked");
        ILocator Choose(string title) => table.GetByRole(AriaRole.Checkbox, new() { Name = $"Choose {title}", Exact = true });

        await Expect(table.Locator("thead input")).ToHaveCountAsync(0);
        await Expect(table.GetByRole(AriaRole.Columnheader, new() { Name = "Chosen", Exact = true })).ToHaveClassAsync("fl-table__select");
        await Expect(table.GetByRole(AriaRole.Checkbox)).ToHaveCountAsync(3);
        await Expect(Choose("Archive retention review")).ToBeCheckedAsync();
        await Expect(linked).ToHaveTextAsync("rv-17");

        await Choose("Field audit").CheckAsync();
        Assert.True(await table.EvaluateAsync<bool>("""
            table => {
              const look = id => getComputedStyle(table.querySelector(`[data-fl-table-row="${id}"]`)).getPropertyValue('--fl-table-row-bg');
              return look('rv-63') === look('rv-17') && look('rv-63') !== look('rv-42');
            }
            """));
        if (mode.IsInteractive())
        {
            await Expect(linked).ToHaveTextAsync("rv-17, rv-63");
            await Choose("Harbor access review").ClickAsync();
            await Expect(Choose("Harbor access review")).Not.ToBeCheckedAsync();
            await Expect(linked).ToHaveTextAsync("rv-17, rv-63");
            return;
        }

        IResponse posted = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Link the chosen reviews" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
        Assert.True(posted.Ok);
        Assert.Contains("linked=rv-17", posted.Request.PostData, StringComparison.Ordinal);
        Assert.Contains("linked=rv-63", posted.Request.PostData, StringComparison.Ordinal);
        await Expect(linked).ToHaveTextAsync("rv-17, rv-63");
        await Expect(Choose("Field audit")).ToBeCheckedAsync();
    }

    private static Task<string[]> RowIdsAsync(ILocator rows) => rows.EvaluateAllAsync<string[]>("els => els.map(el => el.dataset.flTableRow)");
}
