using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TreeTests(GalleryFixture gallery)
{
    private static ILocator Item(IPage page, string tree, string id) => page.Locator($"#{tree} [data-fl-tree-item='{id}']");

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task KeysMoveFocusOpenCloseAndSelectAndTheTreeIsOneTabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator stops = page.Locator("#tree-files [tabindex='0']");
        ILocator selected = page.Locator("#tree-selected");
        ILocator requests = page.Locator("#tree-requests");

        // Tab enters on the selected item, the one stop of the tree.
        await Expect(stops).ToHaveCountAsync(1);
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await Expect(Item(page, "tree-files", "brief")).ToBeFocusedAsync();
        await keys.AssertFocusNameAsync("Brief.pdf");

        // Right opens a branch, then goes into it; Left goes to the parent, then closes it.
        await keys.PressAsync("ArrowDown");
        ILocator wireframes = Item(page, "tree-files", "wireframes");
        await Expect(wireframes).ToBeFocusedAsync();
        await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.PressAsync("ArrowRight");
        await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(wireframes).ToBeFocusedAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-files", "home")).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(Item(page, "tree-files", "checkout")).ToBeFocusedAsync();
        await keys.PressAsync("ArrowLeft");
        await Expect(wireframes).ToBeFocusedAsync();
        await keys.PressAsync("ArrowLeft");
        await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(wireframes).ToBeFocusedAsync();
        await Expect(Item(page, "tree-files", "home")).ToHaveCountAsync(0);
        await keys.PressAsync("ArrowLeft");
        await Expect(Item(page, "tree-files", "website")).ToBeFocusedAsync();
        await Expect(page.Locator("#tree-expanded")).ToHaveTextAsync("projects, website");
        await Expect(requests).ToHaveTextAsync("2");

        // Home and End go to the ends of what is in view. A disabled item takes focus and is not selected.
        await keys.PressAsync("Home");
        await Expect(Item(page, "tree-files", "projects")).ToBeFocusedAsync();
        await keys.PressAsync("End");
        ILocator restricted = Item(page, "tree-files", "restricted");
        await Expect(restricted).ToBeFocusedAsync();
        await Expect(restricted).ToHaveAttributeAsync("aria-disabled", "true");
        await keys.PressAsync("Enter");
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowUp");
        ILocator members = Item(page, "tree-files", "members");
        await Expect(members).ToBeFocusedAsync();
        await Expect(selected).ToHaveTextAsync("brief");
        await Expect(requests).ToHaveTextAsync("2");

        // Space and Enter select the item in focus, once.
        await keys.PressAsync("Space");
        await Expect(selected).ToHaveTextAsync("members");
        await Expect(members).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator("#tree-files [aria-selected='true']")).ToHaveCountAsync(1);
        await keys.PressAsync("Enter");
        await Expect(members).ToBeFocusedAsync();
        await Expect(requests).ToHaveTextAsync("3");

        // A letter goes to the next item in view that starts with it, and round again.
        await keys.PressAsync("p");
        await Expect(Item(page, "tree-files", "projects")).ToBeFocusedAsync();
        await keys.PressAsync("b");
        await Expect(Item(page, "tree-files", "brief")).ToBeFocusedAsync();
        await keys.PressAsync("Shift+B");
        await Expect(Item(page, "tree-files", "budget")).ToBeFocusedAsync();
        await keys.PressAsync("b");
        ILocator billing = Item(page, "tree-files", "billing");
        await Expect(billing).ToBeFocusedAsync();
        await keys.PressAsync("b");
        await Expect(Item(page, "tree-files", "brief")).ToBeFocusedAsync();

        // The star opens the closed branches of the level, the one that loads included.
        await keys.PressAsync("ArrowUp");
        await keys.PressAsync("*");
        await Expect(page.Locator("#tree-expanded")).ToHaveTextAsync("projects, website, billing, archive");
        await Expect(Item(page, "tree-files", "old-brief")).ToBeVisibleAsync();
        await Expect(page.Locator("#tree-archive-loads")).ToHaveTextAsync("1");
        await Expect(Item(page, "tree-files", "website")).ToBeFocusedAsync();

        // Tab leaves the tree in one press, and comes back to the item that had focus.
        await Expect(stops).ToHaveCountAsync(1);
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tree-refuse");
        await keys.ShiftTabAsync();
        await Expect(Item(page, "tree-files", "website")).ToBeFocusedAsync();
    }

    // The page is reached from another one, with no new document: the script meets the tree as added markup.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATreeReachedByNavigationIsOneTabStopAndAnswersTheKeys(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table");
        IPage page = sample.Page;
        await page.EvaluateAsync("() => { window.sameDocument = true; }");
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Tree", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tree", Level = 1 })).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.sameDocument === true"));
        await FormsPage.FocusSettledAsync(page, mode);

        KeyboardDriver keys = page.Keys();
        await Expect(page.Locator("#tree-files [tabindex='0']")).ToHaveAttributeAsync("data-fl-tree-item", "brief");
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await Expect(Item(page, "tree-files", "brief")).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-files", "wireframes")).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-files", "home")).ToBeFocusedAsync();
        await keys.PressAsync("Space");
        await Expect(page.Locator("#tree-selected")).ToHaveTextAsync("home");
        await Expect(page.Locator("#tree-files [tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ArrowKeysFollowTheReadingDirection(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree", new GalleryOptions { Direction = "rtl" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator wireframes = Item(page, "tree-files", "wireframes");
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(wireframes).ToBeFocusedAsync();

        // Left is forward in right to left: it opens, then goes in. Right goes back out, then closes.
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-files", "website")).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await Expect(wireframes).ToBeFocusedAsync();
        await keys.PressAsync("ArrowLeft");
        await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("ArrowLeft");
        await Expect(Item(page, "tree-files", "home")).ToBeFocusedAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(wireframes).ToBeFocusedAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(wireframes).ToBeFocusedAsync();
        // The chevron points along the reading direction.
        Assert.Equal("matrix(-1, 0, 0, 1, 0, 0)", await wireframes.Locator(".fl-tree__toggle > svg").EvaluateAsync<string>("el => getComputedStyle(el).transform"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APressOnTheToggleOpensAPressOnTheRowSelectsAndNoRowIsATabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        ILocator billing = Item(page, "tree-files", "billing");
        ILocator selected = page.Locator("#tree-selected");

        await billing.Locator("> .fl-tree__row > .fl-tree__toggle").ClickAsync();
        await Expect(billing).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(billing).ToBeFocusedAsync();
        await Expect(selected).ToHaveTextAsync("brief");

        ILocator plan = Item(page, "tree-files", "plan");
        await plan.Locator("> .fl-tree__row > .fl-tree__label").ClickAsync();
        await Expect(selected).ToHaveTextAsync("plan");
        await Expect(plan).ToBeFocusedAsync();
        await Expect(plan).ToHaveAttributeAsync("aria-selected", "true");

        // A press on the row of a branch selects it and leaves it as it is.
        await billing.Locator("> .fl-tree__row > .fl-tree__label").ClickAsync();
        await Expect(selected).ToHaveTextAsync("billing");
        await Expect(billing).ToHaveAttributeAsync("aria-expanded", "true");
        await billing.Locator("> .fl-tree__row > .fl-tree__toggle").ClickAsync();
        await Expect(billing).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(billing).ToBeFocusedAsync();

        ILocator restricted = Item(page, "tree-files", "restricted");
        await restricted.Locator("> .fl-tree__row").ClickAsync();
        await Expect(restricted).ToBeFocusedAsync();
        await Expect(selected).ToHaveTextAsync("billing");

        // The rows and toggles answer the pointer and are not in the tab order: one item is.
        await Expect(page.Locator("#tree-files [tabindex='0']")).ToHaveCountAsync(1);
        await Expect(page.Locator("#tree-files :is(.fl-tree__row, .fl-tree__toggle)[tabindex]")).ToHaveCountAsync(0);
        await page.Keys().TabAsync();
        await page.Keys().AssertFocusAsync("#tree-refuse");

        // A host that keeps its values is not overruled by a press.
        await page.Locator("#tree-refuse").ClickAsync();
        await billing.Locator("> .fl-tree__row > .fl-tree__toggle").ClickAsync();
        await Item(page, "tree-files", "members").Locator("> .fl-tree__row").ClickAsync();
        await Expect(page.Locator("#tree-requests")).ToHaveTextAsync("6");
        await Expect(billing).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(selected).ToHaveTextAsync("billing");
        await Expect(Item(page, "tree-files", "members")).ToHaveAttributeAsync("aria-selected", "false");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FocusGoesToTheNearestItemLeftWhenARenderTakesItsItemAway(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator brief = Item(page, "tree-files", "brief");
        ILocator website = Item(page, "tree-files", "website");
        ILocator stops = page.Locator("#tree-files [tabindex='0']");
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await Expect(brief).ToBeFocusedAsync();

        // The host closes the branch around the item in focus: focus goes to that branch. The trigger is not pressed, so it does not take focus itself.
        await page.Locator("#tree-close").DispatchEventAsync("click");
        await Expect(brief).ToHaveCountAsync(0);
        await Expect(website).ToBeFocusedAsync();
        await Expect(stops).ToHaveCountAsync(1);
        await Expect(website).ToHaveAttributeAsync("tabindex", "0");

        // A refresh that makes the same items again leaves focus where it is.
        await keys.PressAsync("ArrowRight");
        await Expect(website).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("ArrowRight");
        await Expect(brief).ToBeFocusedAsync();
        await page.Locator("#tree-refresh").DispatchEventAsync("click");
        await Expect(page.Locator("#tree-refreshes")).ToHaveTextAsync("1");
        await Expect(brief).ToBeFocusedAsync();

        // A refresh that puts the item in another branch makes another node for it: focus follows the item, there and back.
        ILocator billing = Item(page, "tree-files", "billing");
        await billing.FocusAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(billing).ToHaveAttributeAsync("aria-expanded", "true");
        await brief.FocusAsync();
        await brief.EvaluateAsync("el => { window.briefBefore = el; }");
        await page.Locator("#tree-move").DispatchEventAsync("click");
        await Expect(billing.Locator("[data-fl-tree-item='brief']")).ToBeFocusedAsync();
        await Expect(website.Locator("[data-fl-tree-item='brief']")).ToHaveCountAsync(0);
        Assert.False(await brief.EvaluateAsync<bool>("el => el === window.briefBefore"));
        await Expect(stops).ToHaveCountAsync(1);
        await Expect(brief).ToHaveAttributeAsync("tabindex", "0");
        await page.Locator("#tree-move").DispatchEventAsync("click");
        await Expect(website.Locator("[data-fl-tree-item='brief']")).ToBeFocusedAsync();

        // A refresh without the branch: focus goes to the nearest item above that is left.
        await page.Locator("#tree-remove").DispatchEventAsync("click");
        await Expect(website).ToHaveCountAsync(0);
        await Expect(Item(page, "tree-files", "projects")).ToBeFocusedAsync();
        await Expect(stops).ToHaveCountAsync(1);
        await keys.PressAsync("ArrowDown");
        await Expect(Item(page, "tree-files", "billing")).ToBeFocusedAsync();

        // Focus that the user put on the page is not taken back by a later render.
        await page.GetByText("Selected in .NET:", new() { Exact = false }).ClickAsync();
        await Expect(page.Locator("body")).ToBeFocusedAsync();
        await page.Locator("#tree-remove").DispatchEventAsync("click");
        await Expect(website).ToBeVisibleAsync();
        await Expect(page.Locator("body")).ToBeFocusedAsync();
        await Expect(stops).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ABranchLoadsOnceDropsALateAnswerAndComesBackFromAFailure(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator started = page.Locator("#tree-loads-started");
        ILocator held = page.Locator("#tree-loads-held");
        ILocator status = page.Locator("#tree-shares + [role='status']");
        ILocator archive = Item(page, "tree-shares", "archive");

        // The branch that is open from the start loaded once.
        await Expect(Item(page, "tree-shares", "reports-answer")).ToHaveTextAsync("Answer 1.txt");
        await Expect(started).ToHaveTextAsync("1");
        await Expect(status).ToBeEmptyAsync();

        // Asked for three times before the answer, it loads once.
        await page.Locator("#tree-hold").ClickAsync();
        await archive.FocusAsync();
        await keys.PressAsync("ArrowRight");
        await keys.PressAsync("ArrowRight");
        await keys.PressAsync("ArrowRight");
        await Expect(archive).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(archive).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(archive.Locator(".fl-tree__toggle > .fl-icon--spin")).ToBeVisibleAsync();
        await Expect(status).ToHaveTextAsync("Loading");
        await Expect(held).ToHaveTextAsync("1");
        await Expect(started).ToHaveTextAsync("2");
        await Expect(archive).ToBeFocusedAsync();

        // Closed, it gives the load up; opened again, it asks again. The answer to the first is late and is dropped.
        await keys.PressAsync("ArrowLeft");
        await Expect(archive).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(archive).Not.ToHaveAttributeAsync("aria-busy", "true");
        await keys.PressAsync("ArrowRight");
        await Expect(held).ToHaveTextAsync("2");
        await Expect(started).ToHaveTextAsync("3");
        ILocator answered = page.Locator("#tree-loads-answered");
        await page.Locator("#tree-release").DispatchEventAsync("click");
        await Expect(answered).ToHaveTextAsync("2");
        await Expect(held).ToHaveTextAsync("1");
        await Expect(archive).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(archive.Locator("[role='treeitem']")).ToHaveCountAsync(0);
        await page.Locator("#tree-release").DispatchEventAsync("click");
        await Expect(answered).ToHaveTextAsync("3");
        await Expect(Item(page, "tree-shares", "archive-answer")).ToHaveTextAsync("Answer 3.txt");
        await Expect(page.Locator("#tree-shares").GetByText("Answer 2.txt")).ToHaveCountAsync(0);
        await Expect(archive).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(status).ToBeEmptyAsync();
        await Expect(archive).ToBeFocusedAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-shares", "archive-summary")).ToBeFocusedAsync();
        await Expect(Item(page, "tree-shares", "archive-summary")).ToHaveAttributeAsync("aria-level", "2");

        // A load that fails says so and leaves a row that tries again.
        await page.Locator("#tree-hold").DispatchEventAsync("click");
        await page.Locator("#tree-fail").DispatchEventAsync("click");
        ILocator drafts = Item(page, "tree-shares", "drafts");
        await drafts.FocusAsync();
        await keys.PressAsync("ArrowRight");
        ILocator retry = page.Locator("#tree-shares [data-fl-tree-retry='drafts']");
        await Expect(retry).ToHaveAccessibleNameAsync("Could not load. Try again");
        await Expect(retry).ToHaveRoleAsync(AriaRole.Treeitem);
        await Expect(status).ToHaveTextAsync("Drafts could not be loaded");
        await Expect(drafts).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(drafts).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(started).ToHaveTextAsync("4");
        await keys.PressAsync("ArrowRight");
        await Expect(retry).ToBeFocusedAsync();

        // Trying again takes the row away: focus goes to its branch, which loads. This one holds nothing.
        await page.Locator("#tree-fail").DispatchEventAsync("click");
        await Expect(page.Locator("#tree-fail")).ToHaveAttributeAsync("aria-pressed", "false");
        await keys.PressAsync("Enter");
        await Expect(drafts).ToBeFocusedAsync();
        await Expect(started).ToHaveTextAsync("5");
        ILocator empty = drafts.Locator("[role='treeitem']");
        await Expect(empty).ToHaveTextAsync("No items");
        await Expect(empty).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(retry).ToHaveCountAsync(0);
        await Expect(status).ToBeEmptyAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(empty).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(started).ToHaveTextAsync("5");
        await Expect(page.Locator("#tree-shares [tabindex='0']")).ToHaveCountAsync(1);
    }

    // On a server circuit an exception that escapes a component ends the circuit, and the row that tries again with it.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ChildrenTheTreeCannotHoldFailTheBranchWhichTriesAgainOnTheSameCircuit(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        var errors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                errors.Add(message.Text);
            }
        };
        KeyboardDriver keys = page.Keys();
        ILocator status = page.Locator("#tree-shares + [role='status']");
        ILocator archive = Item(page, "tree-shares", "archive");
        await Expect(Item(page, "tree-shares", "reports-answer")).ToHaveTextAsync("Answer 1.txt");

        // The answer holds an id that the tree already has.
        await page.Locator("#tree-duplicate").ClickAsync();
        await Expect(page.Locator("#tree-duplicate")).ToHaveAttributeAsync("aria-pressed", "true");
        await archive.FocusAsync();
        await keys.PressAsync("ArrowRight");
        ILocator retry = page.Locator("#tree-shares [data-fl-tree-retry='archive']");
        await Expect(retry).ToHaveAccessibleNameAsync("Could not load. Try again");
        await Expect(status).ToHaveTextAsync("Archive could not be loaded");
        await Expect(page.Locator("#tree-load-error")).ToHaveTextAsync("Archive, InvalidOperationException");
        await Expect(page.Locator("#tree-shares [data-fl-tree-item='notes']")).ToHaveCountAsync(1);

        // The same circuit answers the row that tries again, and the branch loads.
        await page.Locator("#tree-duplicate").ClickAsync();
        await Expect(page.Locator("#tree-duplicate")).ToHaveAttributeAsync("aria-pressed", "false");
        await archive.FocusAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(retry).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(Item(page, "tree-shares", "archive-summary")).ToHaveTextAsync("Summary.pdf");
        await Expect(retry).ToHaveCountAsync(0);
        await Expect(status).ToBeEmptyAsync();
        Assert.Empty(errors);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATreeOfLinksFollowsEnterAndAPressAndOpensItsBranchInPlace(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree", new GalleryOptions { Theme = "dark" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator links = page.Locator("#tree-pages a.fl-tree__row");
        string address = page.Url;

        // The items are the stops; the links inside them are followed through them. With no selection, Tab enters on the current page.
        await Expect(links).ToHaveCountAsync(5);
        await Expect(page.Locator("#tree-pages a.fl-tree__row[tabindex='-1']")).ToHaveCountAsync(5);
        await Expect(page.Locator("#tree-pages [aria-selected]")).ToHaveCountAsync(0);
        await TabStart.BeforeAsync(page, "#tree-pages");
        await keys.TabAsync();
        ILocator current = Item(page, "tree-pages", "tree");
        await Expect(current).ToBeFocusedAsync();
        await Expect(current).ToHaveAttributeAsync("aria-current", "page");
        await keys.TabAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement.closest('#tree-pages')"));
        await keys.ShiftTabAsync();
        await Expect(current).ToBeFocusedAsync();

        // A branch that is a link opens in place, from the keys and from its toggle; neither follows the link.
        await keys.PressAsync("ArrowDown");
        ILocator layout = Item(page, "tree-pages", "layout");
        await Expect(layout).ToBeFocusedAsync();
        await keys.PressAsync("ArrowRight");
        await Expect(Item(page, "tree-pages", "card")).ToBeVisibleAsync();
        await Expect(links).ToHaveCountAsync(7);
        await Expect(page.Locator("#tree-pages a.fl-tree__row[tabindex='-1']")).ToHaveCountAsync(7);
        await layout.Locator("> .fl-tree__row > .fl-tree__toggle").ClickAsync();
        await Expect(layout).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(layout).ToBeFocusedAsync();
        Assert.Equal(address, page.Url);

        // A disabled link is read and not followed.
        await keys.PressAsync("ArrowDown");
        ILocator forms = Item(page, "tree-pages", "forms");
        await Expect(forms).ToBeFocusedAsync();
        await Expect(forms.Locator("a")).ToHaveCountAsync(0);
        await keys.PressAsync("Enter");
        await forms.Locator("> .fl-tree__row").ClickAsync();
        Assert.Equal(address, page.Url);

        // Enter follows the link of the item in focus, and the address keeps the look of the gallery.
        await keys.PressAsync("Home");
        await keys.PressAsync("ArrowDown");
        await Expect(Item(page, "tree-pages", "table")).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/table\\?theme=dark$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Table", Level = 1 })).ToBeVisibleAsync();

        // So does a press on the row, on a page of its own: how a browser comes back to a page is not what is tested.
        await using GalleryPage again = await gallery.OpenAsync(mode, "tree", new GalleryOptions { Theme = "dark" });
        // Reports, open from the start in the section above, gets its two rows 300 ms after the page is interactive. WebKit hit-tests a press
        // sent right after them before it moves the scroll that keeps this tree in place, so the press lands two rows higher (#228).
        await Expect(Item(again.Page, "tree-shares", "reports-answer")).ToBeVisibleAsync();
        await Item(again.Page, "tree-pages", "pagination").Locator("> a.fl-tree__row").ClickAsync();
        await Expect(again.Page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/pagination\\?theme=dark$"));
        await Expect(again.Page.GetByRole(AriaRole.Heading, new() { Name = "Pagination", Level = 1 })).ToBeVisibleAsync();
    }
}
