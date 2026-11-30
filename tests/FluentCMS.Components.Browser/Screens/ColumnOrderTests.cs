using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// The order of the columns of the content list, which is another question than which columns show. The order is read
// from the header of the table that was rendered and from the address, not from the list in the dialog alone.
public sealed class ColumnOrderTests(GalleryFixture gallery)
{
    private const string Dialog = "#list-order";
    private const string List = "#list-order-list";

    private static ILocator Headers(IPage page) => page.Locator("#list-table > thead th:not(.fl-table__select)");

    private static ILocator Move(IPage page, string column, string direction) =>
        page.Locator(List).GetByRole(AriaRole.Button, new() { Name = $"Move {column} {direction}", Exact = true });

    private static async Task ReadyAsync(IPage page, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(page);
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true");
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeyboardPutsTheColumnsInAnotherOrderAndTheTableAndTheAddressKeepIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list", new() { Theme = "dark" });
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Status"), new Regex("^Author"), new Regex("^Category"), new Regex("^Updated"), new Regex("^Actions")]);

        // The last item of the Columns menu opens the order, in a dialog.
        await page.OpenWithKeyAsync("#list-columns");
        ILocator menu = page.GetByRole(AriaRole.Menu, new() { Name = "Columns" });
        await Expect(menu.GetByRole(AriaRole.Menuitemcheckbox).First).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Order of the columns…" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveAccessibleNameAsync("Order of the columns");
        await page.HeardOpenAsync(Dialog, mode);
        await Expect(page.Locator(List)).ToHaveAccessibleNameAsync("Columns, in their order");
        await Expect(page.Locator($"{List} > li .fl-sortable-list__content")).ToHaveTextAsync([new Regex("^Title\\s*Always shown$"), new Regex("^Status$"), new Regex("^Author$"), new Regex("^Category$"), new Regex("^Updated$")]);

        // A button moves a column by one place; the table behind the dialog follows, and focus stays on the button.
        await Move(page, "Author", "up").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex("[?]theme=dark&cols=title%2Cauthor%2Cstatus%2Ccategory%2Cupdated$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author"), new Regex("^Status"), new Regex("^Category"), new Regex("^Updated"), new Regex("^Actions")]);
        await keys.AssertFocusNameAsync("Move Author up");
        await Expect(dialog).ToBeVisibleAsync();

        // The handle lifts a column for the arrow keys. Two places are one move, and the address changes once, at the drop.
        ILocator handle = page.Locator(List).GetByRole(AriaRole.Button, new() { Name = "Reorder Updated", Exact = true });
        await handle.FocusAsync();
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("ArrowUp");
        await Expect(page.Locator("#list-order-list-status")).ToHaveTextAsync("Updated, place 3 of 5");
        await Expect(page).ToHaveURLAsync(new Regex("cols=title%2Cauthor%2Cstatus%2Ccategory%2Cupdated$"));
        await keys.PressAsync("Space");
        await Expect(page).ToHaveURLAsync(new Regex("cols=title%2Cauthor%2Cupdated%2Cstatus%2Ccategory$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Status"), new Regex("^Category"), new Regex("^Actions")]);
        // The cells follow their header: the first row is the newest article, with its author before its date.
        await Expect(page.Rows().First.Locator("th, td:not(.fl-table__select)")).ToHaveTextAsync(
            [new Regex("What's new in the spring release"), new Regex("Jonas Weber"), new Regex("12 min ago"), new Regex("EN"), new Regex("News"), new Regex(".*")]);
        await keys.AssertFocusNameAsync("Reorder Updated");

        // Done closes the dialog. The item that opened it is in a closed menu by then, so focus goes to the button of the menu.
        await page.Locator("#list-order-close").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#list-columns");

        // Which columns show is another choice: hiding one leaves the others in their order, and the address holds both.
        await page.Locator("#list-columns").ClickAsync();
        await Expect(menu.GetByRole(AriaRole.Menuitemcheckbox)).ToHaveTextAsync(["Title", "Author", "Updated", "Status", "Category"]);
        await menu.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Status" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("cols=title%2Cauthor%2Cupdated%2Cstatus%2Ccategory&hide=status$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Category"), new Regex("^Actions")]);
        await keys.PressAsync("Escape");

        // The order was not only drawn: a new document has it, with the column that is hidden marked in the dialog.
        await page.ReloadAsync();
        await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Category"), new Regex("^Actions")]);
        await FormsPage.ScriptReadyAsync(page);
        await page.Locator("#list-columns").ClickAsync();
        await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Order of the columns…" }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator($"{List} > li .fl-sortable-list__content")).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author$"), new Regex("^Updated$"), new Regex("^Status\\s*Hidden$"), new Regex("^Category$")]);

        // The order of the sample again, which the address does not name.
        await page.Locator("#list-order-reset").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("[?]theme=dark&hide=status$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Author"), new Regex("^Category"), new Regex("^Updated"), new Regex("^Actions")]);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAMoveIsPostedAndThePageAnswersWithTheTableInTheNewOrder(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 1360, Height = 900 } });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/content-list?hide=category&page=2").AbsoluteUri))?.Ok);
        ILocator dialog = page.Locator(Dialog);

        // The button of the menu, the item that opens the dialog and the buttons of the list are the browser's.
        await page.Locator("#list-columns").ClickAsync();
        await page.Locator("#list-order-item").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator($"{List} .fl-sortable-list__handle")).ToHaveCountAsync(0);
        await Expect(Move(page, "Title", "up")).ToBeDisabledAsync();
        ILocator up = Move(page, "Updated", "up");
        await Expect(up).ToHaveAttributeAsync("type", "submit");
        await Expect(up).ToHaveAttributeAsync("value", "4:3:updated");

        IRequest posted = await page.RunAndWaitForRequestAsync(() => up.ClickAsync(), request => request.IsNavigationRequest && request.Method == "POST");
        Assert.Contains("move=4%3A3%3Aupdated", posted.PostData, StringComparison.Ordinal);
        Assert.Contains("_handler=column-order", posted.PostData, StringComparison.Ordinal);
        // The answer is the address of the order. It keeps the hidden column and the page of the list.
        await Expect(page).ToHaveURLAsync(new Regex("/static/content-list[?]hide=category&page=2&cols=title%2Cstatus%2Cauthor%2Cupdated%2Ccategory$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Status"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Actions")]);
        await Expect(page.Range()).ToContainTextAsync("11 to 20");

        await page.Locator("#list-columns").ClickAsync();
        await page.Locator("#list-order-item").ClickAsync();
        await Move(page, "Title", "down").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("cols=status%2Ctitle%2Cauthor%2Cupdated%2Ccategory$"));
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Status"), new Regex("^Title"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Actions")]);
        // The title stays the header of its row, wherever its column is.
        await Expect(page.Rows().First.Locator("th[scope=row]")).ToHaveCountAsync(1);

        await page.ReloadAsync();
        await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Status"), new Regex("^Title"), new Regex("^Author"), new Regex("^Updated"), new Regex("^Actions")]);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task APostedMoveThatDoesNotFitTheOrderInTheAddressChangesNothing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list");
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        foreach (string posted in new[] { "1:0:author", "2:9:author", "author", "" })
        {
            await page.Locator("#list-columns").ClickAsync();
            await page.Locator("#list-order-item").ClickAsync();
            ILocator up = Move(page, "Author", "up");
            await Expect(up).ToHaveAttributeAsync("value", "2:1:author");
            // As a page would send it that was drawn before another move: Author is no longer where the value says.
            await up.EvaluateAsync("(button, value) => { button.value = value; }", posted);
            IResponse answer = await page.RunAndWaitForResponseAsync(() => up.ClickAsync(), response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
            Assert.True(answer.Ok, $"The post of '{posted}' was answered with {answer.Status}.");
            await Expect(page).Not.ToHaveURLAsync(new Regex("cols="));
            await Expect(Headers(page)).ToHaveTextAsync([new Regex("^Title"), new Regex("^Status"), new Regex("^Author"), new Regex("^Category"), new Regex("^Updated"), new Regex("^Actions")]);
            await FormsPage.ScriptReadyAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task TheOpenDialogOfTheOrderPassesAxeAndFitsAt320(RenderMode mode)
    {
        foreach (GalleryOptions options in new[] { new GalleryOptions { ReducedMotion = true }, new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl", Width = 320, Height = 640 } })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list", options);
            IPage page = sample.Page;
            await ReadyAsync(page, mode);
            await page.Locator("#list-columns").ClickAsync();
            await page.Locator("#list-order-item").ClickAsync();
            ILocator dialog = page.Locator(Dialog);
            await Expect(dialog).ToBeVisibleAsync();
            await Expect(dialog).ToHaveCSSAsync("opacity", "1");
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            var box = await dialog.BoundingBoxAsync() ?? throw new InvalidOperationException("The dialog has no box.");
            foreach (ILocator control in await page.Locator($"{List} button").AllAsync())
            {
                var button = await control.BoundingBoxAsync() ?? throw new InvalidOperationException("A control has no box.");
                Assert.True(button.Width >= 24 && button.Height >= 24, $"A control of the order is {button.Width} by {button.Height} pixels.");
                Assert.True(button.X >= box.X && button.X + button.Width <= box.X + box.Width + 0.5, "A control reaches past the dialog.");
            }
        }
    }
}
