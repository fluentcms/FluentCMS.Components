using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// FlSortableList on its gallery page: the two buttons, the handle under the keyboard, a pointer that drags, and the
// form of static rendering. The order that the page shows beside each list is the one .NET holds, so a test reads the
// result there and not from the order of the elements alone.
public sealed class SortableListTests(GalleryFixture gallery)
{
    private const string Columns = "#sortable-columns";

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample.Page;
    }

    private static ILocator Handle(IPage page, string list, string item) => page.Locator(list).GetByRole(AriaRole.Button, new() { Name = $"Reorder {item}", Exact = true });

    private static ILocator Move(IPage page, string list, string item, string direction) =>
        page.Locator(list).GetByRole(AriaRole.Button, new() { Name = $"Move {item} {direction}", Exact = true });

    private static async Task WaitForOrderAsync(IPage page, string list, string ids) =>
        await page.WaitForFunctionAsync("([list, ids]) => [...document.querySelectorAll(list + ' > li.fl-sortable-list__item')].map(item => item.getAttribute('data-fl-sortable-item')).join() === ids",
            new object[] { list, ids });

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheButtonsMoveAnItemByOnePlaceKeepFocusAndStopAtTheEnds(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator order = page.Locator("#sortable-columns-order");
        ILocator status = page.Locator("#sortable-columns-status");

        await Expect(page.Locator(Columns)).ToHaveRoleAsync(AriaRole.List);
        await Expect(page.Locator(Columns)).ToHaveAccessibleNameAsync("Order of the columns");
        await Expect(Move(page, Columns, "Project", "up")).ToBeDisabledAsync();
        await Expect(Move(page, Columns, "Updated", "down")).ToBeDisabledAsync();
        await Expect(status).ToHaveRoleAsync(AriaRole.Status);

        await Move(page, Columns, "Status", "down").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(order).ToHaveTextAsync("Project, Owner, Status, Budget, Updated");
        await WaitForOrderAsync(page, Columns, "project,owner,status,budget,updated");
        await Expect(status).ToHaveTextAsync("Status, place 3 of 5");
        await Expect(page.Locator("#sortable-columns-move")).ToHaveTextAsync("status from 1 to 2");
        // The item moved, and the button that moved it still has focus.
        await keys.AssertFocusNameAsync("Move Status down");

        await keys.PressAsync("Space");
        await Expect(order).ToHaveTextAsync("Project, Owner, Budget, Status, Updated");
        await keys.AssertFocusNameAsync("Move Status down");
        await keys.PressAsync("Enter");
        await Expect(order).ToHaveTextAsync("Project, Owner, Budget, Updated, Status");
        await Expect(status).ToHaveTextAsync("Status, place 5 of 5");
        // At the end the button is off, and focus is on the other one.
        await Expect(Move(page, Columns, "Status", "down")).ToBeDisabledAsync();
        await keys.AssertFocusNameAsync("Move Status up");
        await Expect(Move(page, Columns, "Updated", "down")).ToBeEnabledAsync();
        await Expect(page.Locator("#sortable-columns-count")).ToHaveTextAsync("3");

        // And the same at the start.
        await Move(page, Columns, "Owner", "up").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(order).ToHaveTextAsync("Owner, Project, Budget, Updated, Status");
        await Expect(Move(page, Columns, "Owner", "up")).ToBeDisabledAsync();
        await keys.AssertFocusNameAsync("Move Owner down");
        await Expect(Move(page, Columns, "Project", "up")).ToBeEnabledAsync();
        await Expect(page.Locator("#sortable-columns-move")).ToHaveTextAsync("owner from 1 to 0");
        await Expect(page.Locator("#sortable-columns-count")).ToHaveTextAsync("4");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeyboardLiftsMovesAndDropsAnItemAndEscapePutsItBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator order = page.Locator("#sortable-columns-order");
        ILocator status = page.Locator("#sortable-columns-status");
        ILocator count = page.Locator("#sortable-columns-count");
        ILocator handle = Handle(page, Columns, "Owner");

        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(handle).ToHaveAccessibleDescriptionAsync("Press Space to lift, the arrow keys to move, Space to drop, Escape to put it back.");
        await handle.FocusAsync();
        // The arrows follow the lift at once, before .NET has answered it: none is lost.
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("ArrowUp");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await WaitForOrderAsync(page, Columns, "owner,project,status,budget,updated");
        await Expect(status).ToHaveTextAsync("Owner, place 1 of 5");
        await keys.AssertFocusNameAsync("Reorder Owner");
        // At the start of the list the item stays.
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("ArrowDown");
        await WaitForOrderAsync(page, Columns, "project,owner,status,budget,updated");
        await Expect(status).ToHaveTextAsync("Owner, place 2 of 5");
        // The lift is provisional: the host has heard nothing.
        await Expect(order).ToHaveTextAsync("Project, Status, Owner, Budget, Updated");
        await Expect(count).ToHaveTextAsync("0");

        await keys.PressAsync("Escape");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await WaitForOrderAsync(page, Columns, "project,status,owner,budget,updated");
        await Expect(status).ToHaveTextAsync("Owner put back, place 3 of 5");
        await keys.AssertFocusNameAsync("Reorder Owner");
        await Expect(count).ToHaveTextAsync("0");
        // Not lifted, the arrow keys are the page's again and move nothing.
        await keys.PressAsync("ArrowDown");
        await Overlay.SettledAsync(page);
        await WaitForOrderAsync(page, Columns, "project,status,owner,budget,updated");

        // Enter lifts as Space does. Two places down and a drop are one move, from the place it had to the one it has.
        await keys.PressAsync("Enter");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(status).ToHaveTextAsync("Owner lifted, place 3 of 5");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await Expect(status).ToHaveTextAsync("Owner, place 5 of 5");
        await keys.PressAsync("Space");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(status).ToHaveTextAsync("Owner dropped, place 5 of 5");
        await Expect(order).ToHaveTextAsync("Project, Status, Budget, Updated, Owner");
        await Expect(page.Locator("#sortable-columns-move")).ToHaveTextAsync("owner from 2 to 4");
        await Expect(count).ToHaveTextAsync("1");
        await keys.AssertFocusNameAsync("Reorder Owner");

        // A lift that is dropped where it was tells the host nothing.
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("Space");
        await Expect(status).ToHaveTextAsync("Owner dropped, place 5 of 5");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(count).ToHaveTextAsync("1");

        // Tab drops the item where it is and moves on.
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("Tab");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(order).ToHaveTextAsync("Project, Status, Budget, Owner, Updated");
        await Expect(count).ToHaveTextAsync("2");
        await keys.AssertFocusNameAsync("Move Owner up");

        // So does focus that goes anywhere else, as when a dialog opens over the list: the item is not left lifted.
        await handle.FocusAsync();
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        await Expect(status).ToHaveTextAsync("Owner, place 3 of 5");
        await page.Locator("#sortable-fields-reset").FocusAsync();
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(order).ToHaveTextAsync("Project, Status, Owner, Budget, Updated");
        await Expect(count).ToHaveTextAsync("3");
        await keys.AssertFocusAsync("#sortable-fields-reset");
    }

    // The render of a move can come while Space is still down, as it does when the keys are faster than the circuit.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SpaceDropsAnItemThatMovesWhileTheKeyIsDown(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        ILocator handle = Handle(page, Columns, "Owner");
        ILocator status = page.Locator("#sortable-columns-status");

        await handle.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(status).ToHaveTextAsync("Owner lifted, place 3 of 5");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.DownAsync(" ");
        await Expect(status).ToHaveTextAsync(new Regex("^Owner(, | dropped, )place 4 of 5$"));
        await page.Keyboard.UpAsync(" ");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(status).ToHaveTextAsync("Owner dropped, place 4 of 5");
        await Expect(page.Locator("#sortable-columns-order")).ToHaveTextAsync("Project, Status, Budget, Owner, Updated");
    }

    // The listeners are the document's, so a list on a page that a navigation brought needs nothing new.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeysAndTheButtonsWorkOnAPageReachedByNavigation(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        await page.EvaluateAsync("() => { window.sameDocument = true; }");
        await page.Locator("nav.gallery-nav").GetByRole(AriaRole.Link, new() { Name = "Sortable list", Exact = true }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Sortable list");
        Assert.True(await page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The navigation loaded a new document.");
        await FormsPage.FocusSettledAsync(page, mode);

        ILocator handle = Handle(page, Columns, "Status");
        await handle.FocusAsync();
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowDown");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await WaitForOrderAsync(page, Columns, "project,owner,status,budget,updated");
        await keys.AssertFocusNameAsync("Reorder Status");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#sortable-columns-move")).ToHaveTextAsync("status from 1 to 2");

        await Move(page, Columns, "Status", "up").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#sortable-columns-order")).ToHaveTextAsync("Project, Status, Owner, Budget, Updated");
        await keys.AssertFocusNameAsync("Move Status up");
        await Expect(page.Locator("#sortable-columns-count")).ToHaveTextAsync("2");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APointerDragsAnItemToItsPlaceAndTheHostHearsOfOneMove(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { ReducedMotion = true, CapturesPointer = true });
        IPage page = await ReadyAsync(sample, mode);
        ILocator order = page.Locator("#sortable-columns-order");
        ILocator count = page.Locator("#sortable-columns-count");
        ILocator handle = Handle(page, Columns, "Status");
        ILocator item = page.Locator($"{Columns} > li[data-fl-sortable-item=status]");
        ILocator place = page.Locator($"{Columns} > li.fl-sortable-list__place");
        await Scrolling.IntoViewAsync(page.Locator(Columns), "center");
        // The pointer of the mouse has a number of each engine's choosing: Firefox's is 0, Chromium's and WebKit's 1.
        await page.EvaluateAsync("() => document.addEventListener('pointerdown', event => window.testPointer = event.pointerId, true)");

        var grip = await BoxAsync(handle);
        var updated = await BoxAsync(page.Locator($"{Columns} > li[data-fl-sortable-item=updated]"));
        double x = grip.X + grip.Width / 2;
        double y = grip.Y + grip.Height / 2;
        // Where in the item the pointer holds it.
        double held = y - (await BoxAsync(item)).Y;
        await page.Mouse.MoveAsync((float)x, (float)y);
        await page.Mouse.DownAsync();
        // The item keeps its room in the list while it is dragged, and the place takes a row too. So two places down,
        // past the middle of Budget where it then lies, is the lower part of the row that Updated had.
        float target = (float)(updated.Y + updated.Height * 0.75);
        Scrolling.AssertInWindow(page, target, "The place the item is dragged to");
        await page.Mouse.MoveAsync((float)x, target, new() { Steps = 12 });

        // The item stays where it was in the list and follows the pointer; an empty place shows where it would drop.
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(place).ToHaveCountAsync(1);
        await Expect(place).ToHaveAttributeAsync("aria-hidden", "true");
        await page.WaitForFunctionAsync("list => [...document.querySelectorAll(list + ' > li')].map(item => item.getAttribute('data-fl-sortable-item') ?? 'place').join() === 'project,status,owner,budget,place,updated'", Columns);
        var dragged = await BoxAsync(item);
        Assert.Equal(target - held, dragged.Y, 3.0);
        await Expect(page.Locator("#sortable-columns-status")).ToHaveTextAsync("Status, place 4 of 5");
        await Expect(order).ToHaveTextAsync("Project, Status, Owner, Budget, Updated");
        await Expect(count).ToHaveTextAsync("0");

        await page.Mouse.UpAsync();
        await Expect(order).ToHaveTextAsync("Project, Owner, Budget, Status, Updated");
        await Expect(page.Locator("#sortable-columns-move")).ToHaveTextAsync("status from 1 to 3");
        await Expect(count).ToHaveTextAsync("1");
        await WaitForOrderAsync(page, Columns, "project,owner,budget,status,updated");
        await Expect(place).ToHaveCountAsync(0);
        // The release is the end of the drag, not a press of the handle.
        await Overlay.SettledAsync(page);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        Assert.Equal("", await item.EvaluateAsync<string>("el => el.style.translate"));
        await page.Keys().AssertFocusNameAsync("Reorder Status");

        // Escape during a drag puts the item back, and the release that follows changes nothing.
        grip = await BoxAsync(handle);
        var first = await BoxAsync(page.Locator($"{Columns} > li[data-fl-sortable-item=project]"));
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(grip.Y + grip.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(first.Y + 2), new() { Steps = 12 });
        await Expect(place).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(place).ToHaveCountAsync(0);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await page.Mouse.UpAsync();
        await Overlay.SettledAsync(page);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(order).ToHaveTextAsync("Project, Owner, Budget, Status, Updated");
        await Expect(count).ToHaveTextAsync("1");

        // A drag that the browser takes away, as a touch that turns into a scroll, puts the item back too.
        grip = await BoxAsync(handle);
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(grip.Y + grip.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(first.Y + 2), new() { Steps = 12 });
        await Expect(place).ToHaveCountAsync(1);
        await handle.EvaluateAsync("el => el.dispatchEvent(new PointerEvent('pointercancel', { pointerId: window.testPointer, bubbles: true }))");
        await Expect(place).ToHaveCountAsync(0);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        // After a real cancel the browser sends nothing more for that pointer, but the mouse of the test still has to be
        // released. WebKit sends the click of that release to the handle, which no real cancel does, and .NET would lift
        // the item for it. So in WebKit the click is stopped before it reaches .NET: the script's own listener, which
        // comes first on the window, still hears it, and the next press of the test clears what it noted.
        bool keep = RunSettings.Browser == "webkit";
        if (keep)
        {
            await page.EvaluateAsync("() => { window.testKeep = event => event.stopPropagation(); window.addEventListener('click', window.testKeep, true); }");
        }
        await page.Mouse.UpAsync();
        if (keep)
        {
            await page.EvaluateAsync("() => window.removeEventListener('click', window.testKeep, true)");
        }
        await Overlay.SettledAsync(page);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(order).ToHaveTextAsync("Project, Owner, Budget, Status, Updated");
        await Expect(count).ToHaveTextAsync("1");

        // A press and release with no movement is a press of the handle: it lifts, and a press elsewhere drops.
        await handle.ClickAsync();
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await page.Locator("#sortable-columns-order").ClickAsync();
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(count).ToHaveTextAsync("1");
    }

    // An item whose content is a disclosure keeps its handle and its buttons on the row of the summary, open or closed,
    // and a closed one is as high as an item of text alone. The page holds the Gallery block open and the others closed.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AnItemThatOpensKeepsItsHandleAndButtonsOnTheRowOfItsSummary(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Density = density });
            IPage page = await ReadyAsync(sample, mode);
            await Expect(page.Locator("#sortable-block-gallery")).ToHaveJSPropertyAsync("open", true);
            await Expect(page.Locator("#sortable-block-hero")).ToHaveJSPropertyAsync("open", false);

            double plain = (await page.Locator("#sortable-plain > li").First.BoundingBoxAsync())!.Height;
            double closed = 0;
            foreach (string block in new[] { "hero", "gallery" })
            {
                double[] rows = await page.Locator($"#sortable-blocks > li[data-fl-sortable-item={block}]").EvaluateAsync<double[]>("""
                    item => {
                      const middle = el => { const box = el.getBoundingClientRect(); return box.top + box.height / 2; };
                      const controls = [item.querySelector(':scope > .fl-sortable-list__handle'), ...item.querySelectorAll(':scope > .fl-sortable-list__actions > button')];
                      return [item.getBoundingClientRect().height, middle(item.querySelector('summary')), ...controls.map(middle)];
                    }
                    """);
                Assert.Equal(5, rows.Length);
                Assert.All(rows[2..], centre => Assert.True(Math.Abs(centre - rows[1]) <= 1, $"A control of {block} is off the row of its summary in {density}."));
                if (block == "hero")
                {
                    closed = rows[0];
                    Assert.True(Math.Abs(closed - plain) <= 0.5, $"A closed block is {closed}px high and an item of text {plain}px in {density}.");
                }
                else
                {
                    Assert.True(rows[0] > closed + 20, "The open block shows no body.");
                }
            }
        }
    }

    // At 320 pixels the buttons of a block are on a line under it, and still the next stops for Tab after its content.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OnANarrowRowTheButtonsUnderTheContentAreReachedAndPressedWithTheKeys(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Width = 320, Height = 640 });
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        const string blocks = "#sortable-blocks";
        ILocator down = Move(page, blocks, "Hero", "down");
        var summary = await page.Locator("#sortable-block-hero summary").BoundingBoxAsync();
        Assert.True((await down.BoundingBoxAsync())!.Y >= summary!.Y + summary.Height - 1, "The buttons of a narrow block are on the row of its summary.");

        await Handle(page, blocks, "Hero").FocusAsync();
        await keys.PressAsync("Tab");
        await keys.AssertFocusNameAsync("Hero");
        // Move Hero up is disabled at the start of the list, so Tab passes it.
        await keys.PressAsync("Tab");
        await keys.AssertFocusNameAsync("Move Hero down");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#sortable-blocks-order")).ToHaveTextAsync("Quote, Hero, Gallery");
        await WaitForOrderAsync(page, blocks, "quote,hero,gallery");
        await keys.AssertFocusNameAsync("Move Hero down");
        await keys.PressAsync("Shift+Tab");
        await keys.AssertFocusNameAsync("Move Hero up");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#sortable-blocks-order")).ToHaveTextAsync("Hero, Quote, Gallery");
        await Expect(page.Locator("#sortable-blocks-status")).ToHaveTextAsync("Hero, place 1 of 3");
        await keys.AssertFocusNameAsync("Move Hero down");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnItemKeepsItsContentWhenItMovesAndTheKeysOfItsContentAreNotTheHandles(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        const string blocks = "#sortable-blocks";
        ILocator hero = page.Locator("#sortable-block-hero");

        // Space on the summary opens the block; it does not lift the item.
        await hero.Locator("summary").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(hero).ToHaveJSPropertyAsync("open", true);
        await Expect(Handle(page, blocks, "Hero")).ToHaveAttributeAsync("aria-pressed", "false");
        await keys.PressAsync("ArrowDown");

        await Move(page, blocks, "Hero", "down").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#sortable-blocks-order")).ToHaveTextAsync("Quote, Hero, Gallery");
        await WaitForOrderAsync(page, blocks, "quote,hero,gallery");
        await Expect(hero).ToHaveJSPropertyAsync("open", true);
        await Expect(hero).ToContainTextAsync("A wide image with the title of the entry over it.");

        // Buttons alone: no handle, and the buttons still move. A list that is off moves nothing.
        await Expect(page.Locator("#sortable-plain .fl-sortable-list__handle")).ToHaveCountAsync(0);
        await Move(page, "#sortable-plain", "Summary", "down").ClickAsync();
        await Expect(page.Locator("#sortable-plain-order")).ToHaveTextAsync("Details, Summary, History");
        await Expect(page.Locator("#sortable-off button:not([disabled])")).ToHaveCountAsync(0);
        Assert.Equal(9, await page.Locator("#sortable-off button").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task TheOrderThatWasMadeIsTheOrderOfTheTableAndSurvivesAReload(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Theme = "dark" });
        IPage page = await ReadyAsync(sample, mode);
        const string fields = "#sortable-fields";
        ILocator headers = page.Locator("#sortable-fields-table thead th");
        ILocator firstRow = page.Locator("#sortable-fields-table tbody tr").First.Locator("th, td");

        await Expect(headers).ToHaveTextAsync(["Title", "Status", "Author", "Updated"]);
        await Move(page, fields, "Author", "up").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("order=title%2Cauthor%2Cstatus%2Cupdated"));
        Assert.Contains("theme=dark", page.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#sortable-fields-order")).ToHaveTextAsync("Title, Author, Status, Updated");
        await Expect(headers).ToHaveTextAsync(["Title", "Author", "Status", "Updated"]);
        await Expect(firstRow).ToHaveTextAsync(["Notes on content modeling", "Ada Lindqvist", "Published", "12 min ago"]);

        await Move(page, fields, "Title", "down").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("order=author%2Ctitle%2Cstatus%2Cupdated"));
        await Expect(headers).ToHaveTextAsync(["Author", "Title", "Status", "Updated"]);
        // The first column is the header of its row, whichever it is.
        await Expect(page.Locator("#sortable-fields-table tbody tr").First.Locator("th")).ToHaveTextAsync("Ada Lindqvist");

        await page.ReloadAsync();
        await Expect(page.Locator("#sortable-fields-order")).ToHaveTextAsync("Author, Title, Status, Updated");
        await Expect(headers).ToHaveTextAsync(["Author", "Title", "Status", "Updated"]);
        // The page is used again once it has taken over, as OpenAsync waits for it on the first load.
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", mode.IsInteractive() ? "true" : "false", new() { Timeout = 30000 });
        await Expect(Move(page, fields, "Author", "up")).ToBeDisabledAsync();

        await page.Locator("#sortable-fields-reset").ClickAsync();
        await Expect(headers).ToHaveTextAsync(["Title", "Status", "Author", "Updated"]);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAMoveIsANamedSubmitButtonThatTheServerAnswersWithTheNewOrder(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/sortable-list?dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        const string fields = "#sortable-fields";

        // No handle anywhere: nothing could answer one. A list with no form has no buttons either.
        await Expect(page.Locator(".fl-sortable-list__handle")).ToHaveCountAsync(0);
        await Expect(page.Locator($"{Columns} button")).ToHaveCountAsync(0);
        await Expect(page.Locator($"{fields} button")).ToHaveCountAsync(8);
        await Expect(Move(page, fields, "Title", "up")).ToBeDisabledAsync();
        await Expect(Move(page, fields, "Updated", "down")).ToBeDisabledAsync();
        ILocator down = Move(page, fields, "Status", "down");
        await Expect(down).ToHaveAttributeAsync("type", "submit");
        await Expect(down).ToHaveAttributeAsync("name", "move");
        await Expect(down).ToHaveAttributeAsync("value", "1:2:status");

        // The keyboard sends the form as a pointer does.
        await down.FocusAsync();
        IRequest posted = await page.RunAndWaitForRequestAsync(() => page.Keyboard.PressAsync("Enter"),
            request => request.IsNavigationRequest && request.Method == "POST");
        Assert.Contains("move=1%3A2%3Astatus", posted.PostData, StringComparison.Ordinal);
        await Expect(page).ToHaveURLAsync(new Regex("order=title%2Cauthor%2Cstatus%2Cupdated"));
        Assert.Contains("dir=rtl", page.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#sortable-fields-order")).ToHaveTextAsync("Title, Author, Status, Updated");
        await Expect(page.Locator("#sortable-fields-table thead th")).ToHaveTextAsync(["Title", "Author", "Status", "Updated"]);
        await Expect(page.Locator($"{fields} > li .fl-sortable-list__content")).ToHaveTextAsync(["Title", "Author", "Status", "Updated"]);

        await Move(page, fields, "Updated", "up").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("order=title%2Cauthor%2Cupdated%2Cstatus"));
        await Expect(page.Locator("#sortable-fields-table thead th")).ToHaveTextAsync(["Title", "Author", "Updated", "Status"]);
        await Expect(Move(page, fields, "Status", "down")).ToBeDisabledAsync();

        // The order is in the address, so it is there again after a reload with no script.
        await page.ReloadAsync();
        await Expect(page.Locator("#sortable-fields-order")).ToHaveTextAsync("Title, Author, Updated, Status");
    }

    // The host's Remove follows the two move buttons of an item. Where code runs .NET hears it, and focus goes to the same
    // button of the item now in its place, or of the last item when the one removed was last; a press of the pointer,
    // which gives a button no focus in WebKit, ends the same way. Where none runs it is a submit button of the host's
    // form, and the address keeps what was removed.
    [Theory]
    [ModeData]
    public async Task ARemoveOfTheHostFollowsTheMoveButtonsAndFocusGoesToTheItemInItsPlace(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        const string tags = "#sortable-tags";
        ILocator order = page.Locator("#sortable-tags-order");
        ILocator Remove(string tag) => page.Locator(tags).GetByRole(AriaRole.Button, new() { Name = $"Remove {tag}", Exact = true });

        string[] group = await page.Locator($"{tags} > li:nth-child(2) > .fl-sortable-list__actions > button").EvaluateAllAsync<string[]>("els => els.map(el => el.getAttribute('aria-label'))");
        Assert.Equal(mode.IsInteractive() ? ["Move Product up", "Move Product down", "Remove Product"] : ["Remove Product"], group);

        if (mode.IsInteractive())
        {
            KeyboardDriver keys = page.Keys();
            await Move(page, tags, "Product", "down").FocusAsync();
            await keys.TabAsync();
            await keys.AssertFocusNameAsync("Remove Product");
            await keys.PressAsync("Enter");
            await Expect(order).ToHaveTextAsync("Releases, Editor, Guides");
            await WaitForOrderAsync(page, tags, "Releases,Editor,Guides");
            await keys.AssertFocusNameAsync("Remove Editor");

            await Remove("Guides").FocusAsync();
            await keys.PressAsync("Space");
            await Expect(order).ToHaveTextAsync("Releases, Editor");
            await keys.AssertFocusNameAsync("Remove Editor");

            await Remove("Releases").ClickAsync();
            await Expect(order).ToHaveTextAsync("Editor");
            await keys.AssertFocusNameAsync("Remove Editor");
            await Expect(Move(page, tags, "Editor", "up")).ToBeDisabledAsync();
            return;
        }

        await Expect(page.Locator($"{tags} .fl-sortable-list__handle")).ToHaveCountAsync(0);
        await Expect(Remove("Product")).ToHaveAttributeAsync("type", "submit");
        IResponse removed = await page.RunAndWaitForResponseAsync(() => Remove("Product").ClickAsync(),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(removed.Ok);
        await Expect(order).ToHaveTextAsync("Releases, Editor, Guides");
        await Expect(page.Locator($"{tags} > li .fl-sortable-list__content")).ToHaveTextAsync(["Releases", "Editor", "Guides"]);
        removed = await page.RunAndWaitForResponseAsync(() => Remove("Guides").ClickAsync(),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(removed.Ok);
        await Expect(order).ToHaveTextAsync("Releases, Editor");
        Assert.Contains("tag-removed=Product", page.Url, StringComparison.Ordinal);
        Assert.Contains("tag-removed=Guides", page.Url, StringComparison.Ordinal);
    }

    // A read-only list shows its items as a list that moves does, with nothing that moves them, in every mode.
    [Theory]
    [ModeData]
    public async Task AReadOnlyListIsDrawnTheSameWayWithNothingThatMovesIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list");
        IPage page = await ReadyAsync(sample, mode);
        ILocator list = page.GetByRole(AriaRole.List, new() { Name = "Tags of the published entry", Exact = true });

        await Expect(list.Locator("> li")).ToHaveTextAsync(["Releases", "Product", "Editor", "Guides"]);
        await Expect(list.Locator("button")).ToHaveCountAsync(0);
        string[] looks = await page.EvaluateAsync<string[]>("""
            () => ["ol[aria-label='Tags of the published entry'] > li", '#sortable-tags > li'].map(selector => {
              const style = getComputedStyle(document.querySelector(selector));
              return [style.display, style.borderTopWidth, style.borderTopColor, style.borderRadius, style.backgroundColor, style.paddingInlineEnd, style.minHeight].join(' ');
            })
            """);
        Assert.Equal(looks[1], looks[0]);
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
