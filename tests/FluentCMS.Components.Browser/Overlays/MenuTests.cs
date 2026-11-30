using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The menu on the Menu page: the keys that the script adds, what the browser does alone, and who owns checked state.
public sealed class MenuTests(GalleryFixture gallery)
{
    private const string Actions = "#menu-actions";
    private const string ActionsButton = "#menu-actions-open";
    private const string More = "#menu-more";
    private const string MoreButton = "#menu-more-open";
    private const string View = "#menu-view";
    private const string ViewButton = "#menu-view-open";
    private const string Result = "#menu-result";
    private const string Model = "#menu-view-model";

    // The script gives a menu button its aria-expanded after it has added its listeners.
    private static async Task<IPage> OpenAsync(GalleryPage sample)
    {
        // FocusOnNavigate puts focus on the heading after the first interactive render. A menu opened before that
        // loses focus to the heading, so wait for it first.
        if (sample.Mode is { } mode && mode.IsInteractive())
        {
            await Expect(sample.Page.Locator("main h1")).ToBeFocusedAsync();
        }
        await Expect(sample.Page.Locator(ActionsButton)).ToHaveAttributeAsync("aria-expanded", "false");
        return sample.Page;
    }

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    // Focus moves into the menu when the browser reports that it has opened; a key sent before that is still the button's.
    private static async Task OpenMenuAsync(IPage page, string button, string firstItem)
    {
        await PressOnAsync(page, button);
        await page.Keys().AssertFocusAsync(firstItem);
    }

    [Theory]
    [ModeData]
    public async Task TheKeyboardOpensTheMenuOnItsFirstItemAndTheKeysOfThePatternMoveFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Actions);
        ILocator button = page.Locator(ActionsButton);

        await PressOnAsync(page, ActionsButton);
        await Expect(menu).ToBeVisibleAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.AssertFocusAsync("#menu-rename");
        // No item is a tab stop while the menu is open: focus roves with the arrow keys.
        await Expect(menu.Locator(".fl-menu__item[tabindex='-1']")).ToHaveCountAsync(6);

        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-duplicate");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-move[aria-disabled='true']");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-history");
        await keys.PressAsync("End");
        await keys.AssertFocusAsync("#menu-delete");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-rename");
        await keys.PressAsync("ArrowUp");
        await keys.AssertFocusAsync("#menu-delete");
        await keys.PressAsync("Home");
        await keys.AssertFocusAsync("#menu-rename");

        // A letter goes to the next item that starts with it, around the end, and does not skip the disabled one.
        await keys.PressAsync("v");
        await keys.AssertFocusAsync("#menu-history");
        await keys.PressAsync("d");
        await keys.AssertFocusAsync("#menu-delete");
        await keys.PressAsync("D");
        await keys.AssertFocusAsync("#menu-duplicate");
        await keys.PressAsync("m");
        await keys.AssertFocusAsync("#menu-move");
        await keys.PressAsync("x");
        await keys.AssertFocusAsync("#menu-move");

        await keys.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync(ActionsButton);

        await keys.PressAsync("Space");
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-rename");
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync(ActionsButton);

        await keys.PressAsync("ArrowDown");
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-rename");
        await keys.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
    }

    [Theory]
    [ModeData]
    public async Task ADisabledItemIsFoundAndNothingActivatesItAndAnActionClosesTheMenu(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Actions);
        ILocator move = page.Locator("#menu-move");

        await OpenMenuAsync(page, ActionsButton, "#menu-rename");
        await keys.PressAsync("m");
        await keys.AssertFocusAsync("#menu-move");
        await Expect(move).ToHaveAccessibleNameAsync("Move to a folder");
        await Expect(move).ToHaveAttributeAsync("aria-disabled", "true");
        foreach (string key in new[] { "Enter", "Space" })
        {
            await keys.PressAsync(key);
            await Overlay.SettledAsync(page);
            await Expect(menu).ToBeVisibleAsync();
            await keys.AssertFocusAsync("#menu-move");
        }
        // Playwright does not press a control that says it is disabled, so the press is forced.
        await move.ClickAsync(new() { Force = true });
        await Overlay.SettledAsync(page);
        await Expect(menu).ToBeVisibleAsync();
        await Expect(page.Locator(Result)).ToHaveTextAsync("Last action: none · Actions run: 0");

        await keys.PressAsync("Home");
        await keys.PressAsync("Enter");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
        await Expect(page.Locator(Result)).ToHaveTextAsync(mode == RenderMode.Static ? "Last action: none · Actions run: 0" : "Last action: Rename · Actions run: 1");

        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#menu-rename");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("Space");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
        await Expect(page.Locator(Result)).ToHaveTextAsync(mode == RenderMode.Static ? "Last action: none · Actions run: 0" : "Last action: Duplicate · Actions run: 2");
    }

    // Issue 27: the first item of the Columns menu is checked and cannot be changed. It still takes focus first.
    [Theory]
    [ModeData]
    public async Task TheFirstItemTakesFocusAlsoWhenItIsDisabledAndCannotBeChanged(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(View);
        ILocator name = page.Locator("#menu-column-name");

        await PressOnAsync(page, ViewButton);
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-column-name");
        await Expect(name).ToHaveAttributeAsync("role", "menuitemcheckbox");
        await Expect(name).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(name).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Columns" }).GetByRole(AriaRole.Menuitemcheckbox)).ToHaveCountAsync(4);

        foreach (string key in new[] { "Enter", "Space" })
        {
            await keys.PressAsync(key);
            await Overlay.SettledAsync(page);
            await Expect(menu).ToBeVisibleAsync();
            await Expect(name).ToHaveAttributeAsync("aria-checked", "true");
            await keys.AssertFocusAsync("#menu-column-name");
        }
        await Expect(page.Locator(Model)).ToHaveTextAsync("Columns: Name, Owner, Status · Density: Comfortable · Changes heard: 0");

        await keys.PressAsync("ArrowUp");
        await keys.AssertFocusAsync("#menu-rows-compact");
        await keys.PressAsync("Home");
        await keys.AssertFocusAsync("#menu-column-name");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ACheckedItemAndAChoiceChangeThroughTheHostAndTheMenuStaysOpen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(View);
        ILocator owner = page.Locator("#menu-column-owner");
        ILocator model = page.Locator(Model);

        await OpenMenuAsync(page, ViewButton, "#menu-column-name");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-column-owner");
        await keys.PressAsync("Space");
        await Expect(owner).ToHaveAttributeAsync("aria-checked", "false");
        await Expect(model).ToHaveTextAsync("Columns: Name, Status · Density: Comfortable · Changes heard: 1");
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-column-owner");
        await keys.PressAsync("Enter");
        await Expect(owner).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status · Density: Comfortable · Changes heard: 2");
        await Expect(menu).ToBeVisibleAsync();

        await keys.PressAsync("End");
        await keys.AssertFocusAsync("#menu-rows-compact[role='menuitemradio'][aria-checked='false']");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#menu-rows-compact")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(page.Locator("#menu-rows-comfortable")).ToHaveAttributeAsync("aria-checked", "false");
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status · Density: Compact · Changes heard: 3");
        // The choice that is already made is no change.
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status · Density: Compact · Changes heard: 3");
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-rows-compact");

        // A pointer takes the same path, and the menu stays open for the next choice.
        await page.Locator("#menu-column-updated").ClickAsync();
        await Expect(page.Locator("#menu-column-updated")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(menu).ToBeVisibleAsync();
        // The pressed item has focus, also where a press gives a button none, and a press on a label leaves it there:
        // the keys go on from the item.
        await keys.AssertFocusAsync("#menu-column-updated");
        await menu.Locator(".fl-menu__label").First.ClickAsync();
        await Overlay.SettledAsync(page);
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-column-updated");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-rows-comfortable");
        await page.Locator("#menu-rows-comfortable").ClickAsync();
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status, Updated · Density: Comfortable · Changes heard: 5");
        await Expect(menu).ToBeVisibleAsync();

        // The host hears a choice and refuses it: the item keeps the state that the host rendered.
        await keys.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ViewButton);
        await page.Locator("#menu-refuse").CheckAsync();
        await page.Locator(ViewButton).ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await owner.ClickAsync();
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status, Updated · Density: Comfortable · Changes heard: 6");
        await Expect(owner).ToHaveAttributeAsync("aria-checked", "true");
        await page.Locator("#menu-rows-compact").ClickAsync();
        await Expect(model).ToHaveTextAsync("Columns: Name, Owner, Status, Updated · Density: Comfortable · Changes heard: 7");
        await Expect(page.Locator("#menu-rows-compact")).ToHaveAttributeAsync("aria-checked", "false");
        await Expect(menu).ToBeVisibleAsync();
    }

    // With no .NET in the page the server owns the state: a choice is a link, and the page that comes back shows it.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeAChoiceIsALinkAndTheServerRendersTheNewState(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { Theme = "dark" });
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator model = page.Locator(Model);

        await OpenMenuAsync(page, ViewButton, "#menu-column-name");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("a#menu-column-owner[role='menuitemcheckbox'][aria-checked='true']");
        await keys.PressAsync("Space");
        await Expect(model).ToHaveTextAsync("Columns: Name, Status · Density: Comfortable · Changes heard: 0");
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(@"theme=dark&columns=status&rows=comfortable#choices$"));
        await Expect(page.Locator(View)).ToBeHiddenAsync();
        await Expect(page.Locator("#menu-column-owner")).ToHaveAttributeAsync("aria-checked", "false");

        await Expect(page.Locator(ViewButton)).ToHaveAttributeAsync("aria-expanded", "false");
        await OpenMenuAsync(page, ViewButton, "#menu-column-name");
        await keys.PressAsync("End");
        await keys.AssertFocusAsync("a#menu-rows-compact[role='menuitemradio'][aria-checked='false']");
        await keys.PressAsync("Enter");
        await Expect(model).ToHaveTextAsync("Columns: Name, Status · Density: Compact · Changes heard: 0");
        await Expect(page.Locator(View)).ToBeHiddenAsync();
        await Expect(page.Locator("#menu-rows-compact")).ToHaveAttributeAsync("aria-checked", "true");
    }

    // A render may replace the item that has focus, and focus then falls to the page. The page is changed with script
    // here, which only static mode allows.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WhenTheItemInFocusIsReplacedTheNextKeyFindsTheMenuAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Actions);
        const string Replace = "item => item.replaceWith(item.cloneNode(true))";

        await OpenMenuAsync(page, ActionsButton, "#menu-rename");
        await page.Locator("#menu-rename").EvaluateAsync(Replace);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#menu-rename");
        await page.Locator("#menu-rename").EvaluateAsync(Replace);
        await keys.PressAsync("ArrowUp");
        await keys.AssertFocusAsync("#menu-delete");
        await page.Locator("#menu-delete").EvaluateAsync(Replace);
        await keys.PressAsync("v");
        await keys.AssertFocusAsync("#menu-history");

        await page.Locator("#menu-history").EvaluateAsync(Replace);
        await keys.TabAsync();
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(MoreButton);

        // With no menu open a key on the page is the key of the page.
        await page.EvaluateAsync("() => document.activeElement.blur()");
        await keys.PressAsync("ArrowDown");
        await Overlay.SettledAsync(page);
        await Expect(menu).ToBeHiddenAsync();
        await Expect(page.Locator(More)).ToBeHiddenAsync();
    }

    [Theory]
    [ModeData]
    public async Task TabClosesTheMenuAndMovesOnFromTheButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Actions);

        await PressOnAsync(page, ActionsButton);
        await keys.AssertFocusAsync("#menu-rename");
        await keys.PressAsync("ArrowDown");
        await keys.TabAsync();
        await Expect(menu).ToBeHiddenAsync();
        // The next stop after the button and its closed menu, not an item and not the button.
        await keys.AssertFocusAsync(MoreButton);
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync(MoreButton);
        await Expect(page.Locator(ActionsButton)).ToHaveAttributeAsync("aria-expanded", "false");

        await keys.PressAsync("Enter");
        await Expect(page.Locator(More)).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-more-import");
        await keys.ShiftTabAsync();
        await Expect(page.Locator(More)).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync(ActionsButton);
    }

    // A press gives a button no focus in WebKit, so there the script of the overlays finds the opener.
    [Theory]
    [ModeData]
    public async Task AfterAPointerOpeningEveryWayToCloseGivesFocusBackToTheButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Actions);
        ILocator button = page.Locator(ActionsButton);

        await button.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-rename");
        // A press outside, on no control: the browser dismisses the menu. The heading is above the button, where no menu lies.
        await page.Locator("#actions > h2").ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync(ActionsButton);

        await button.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await page.Locator("#menu-copy-link").ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
        if (mode != RenderMode.Static)
        {
            await Expect(page.Locator(Result)).ToHaveTextAsync("Last action: Copy link · Actions run: 1");
        }

        await button.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);

        // A second press on the button closes its own menu.
        await button.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await button.ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
    }

    [Theory]
    [ModeData]
    public async Task OneMenuIsOpenAtATimeAndEachButtonTellsItsOwnState(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();

        await page.Locator(ActionsButton).ClickAsync();
        await Expect(page.Locator(Actions)).ToBeVisibleAsync();
        await page.Locator(MoreButton).ClickAsync();
        await Expect(page.Locator(Actions)).ToBeHiddenAsync();
        await Expect(page.Locator(More)).ToBeVisibleAsync();
        await Expect(page.Locator(ActionsButton)).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.Locator(MoreButton)).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.AssertFocusAsync("#menu-more-import");
        await keys.PressAsync("Escape");
        await Expect(page.Locator(More)).ToBeHiddenAsync();
        await keys.AssertFocusAsync(MoreButton);

        // With the keyboard alone, from one menu to the next and back.
        await PressOnAsync(page, "#menu-export-open");
        await keys.AssertFocusAsync("#menu-export-csv");
        await keys.TabAsync();
        await Expect(page.Locator("#menu-export")).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#menu-account-open");
        await keys.PressAsync("ArrowDown");
        await Expect(page.Locator("#menu-account")).ToBeVisibleAsync();
        await Expect(page.Locator("#menu-account-open")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.Locator("#menu-export-open")).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync("#menu-account-profile");
        await keys.ShiftTabAsync();
        await Expect(page.Locator("#menu-account")).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#menu-export-open");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#menu-export")).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#menu-export-csv");
        await keys.PressAsync("End");
        await keys.AssertFocusAsync("#menu-export-report[aria-disabled='true']");
        await Expect(page.Locator("#menu-export-report")).ToHaveAccessibleNameAsync("Printable report Not available for more than 500 rows");
    }

    [Theory]
    [ModeData]
    public async Task AnItemThatOpensADialogGivesFocusToTheButtonOfTheMenuWhenTheDialogCloses(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#menu-delete-dialog");

        await OpenMenuAsync(page, ActionsButton, "#menu-rename");
        await keys.PressAsync("End");
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(page.Locator(Actions)).ToBeHiddenAsync();
        await Expect(page.Locator(ActionsButton)).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync("#menu-delete-cancel");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);

        await page.Locator(ActionsButton).ClickAsync();
        await Expect(page.Locator(Actions)).ToBeVisibleAsync();
        await page.Locator("#menu-delete").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await page.Locator("#menu-delete-cancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(ActionsButton);
    }

    [Theory]
    [ModeData]
    public async Task ABusyItemCannotBePressedAndSpaceFollowsALinkItem(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator("#menu-account");
        ILocator sync = page.Locator("#menu-account-sync");

        await OpenMenuAsync(page, "#menu-account-open", "#menu-account-profile");
        await keys.PressAsync("s");
        await keys.AssertFocusAsync("#menu-account-sync");
        await Expect(sync).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(sync).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(sync).ToHaveAccessibleDescriptionAsync("Loading");
        await Expect(sync.Locator("svg.fl-icon--spin")).ToHaveCountAsync(1);
        await keys.PressAsync("Enter");
        await sync.ClickAsync(new() { Force = true });
        await Overlay.SettledAsync(page);
        await Expect(menu).ToBeVisibleAsync();
        await Expect(page.Locator(Result)).ToHaveTextAsync("Last action: none · Actions run: 0");

        await keys.PressAsync("o");
        await keys.AssertFocusAsync("a#menu-account-docs[role='menuitem']");
        await keys.PressAsync("Space");
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/overlays$"));
        await Expect(page.Locator("h1")).ToHaveTextAsync("Overlays");
    }

    // With JavaScript off the browser still opens the menu from its button, and an item is a link or posts its form.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutJavaScriptTheMenuOpensAndItsLinksAndPostsWork(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/menu?dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator menu = page.Locator("#menu-post");
        ILocator button = page.Locator("#menu-post-open");
        ILocator posted = page.Locator("#menu-posted");

        await Expect(menu).ToBeHiddenAsync();
        Assert.Null(await button.GetAttributeAsync("aria-expanded"));
        await button.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(menu).ToBeVisibleAsync();
        // Every item is a tab stop, the disabled one too, and the items come right after the button. The link is the
        // first of them where the browser puts links in the tab order; the WebKit build for Windows does not.
        Assert.Equal(0, await menu.Locator("[tabindex]").CountAsync());
        await page.Keys().TabToAsync("#menu-post-publish", maxPresses: 2);
        foreach (string item in new[] { "#menu-post-discard", "#menu-post-archive" })
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(page.Locator(item)).ToBeFocusedAsync();
        }

        // The disabled item is a plain button: pressing it posts nothing.
        await page.Keyboard.PressAsync("Enter");
        await Expect(posted).ToHaveTextAsync("Nothing posted yet.");
        await Expect(menu).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();
        await Expect(button).ToBeFocusedAsync();

        await button.ClickAsync();
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#menu-post-publish").ClickAsync(),
            answer => answer.Request.IsNavigationRequest && answer.Request.Method == "POST");
        Assert.True(response.Ok);
        Assert.Contains("do=publish", response.Request.PostData ?? "", StringComparison.Ordinal);
        await Expect(posted).ToHaveTextAsync("Posted: publish");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");

        await button.ClickAsync();
        await page.Locator("#menu-post-discard").ClickAsync();
        await Expect(posted).ToHaveTextAsync("Posted: discard");

        await button.ClickAsync();
        await page.Locator("#menu-post-link").ClickAsync();
        await Expect(page.Locator("h1")).ToHaveTextAsync("Split button");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
    }

    // The same items with the script: the keys reach them, and the press still posts.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeTheKeysReachASubmitItemAndItPostsItsNameAndValue(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();

        await OpenMenuAsync(page, "#menu-post-open", "#menu-post-link");
        await keys.PressAsync("End");
        await keys.AssertFocusAsync("#menu-post-archive[aria-disabled='true'][type='button']");
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(page.Locator("#menu-posted")).ToHaveTextAsync("Nothing posted yet.");
        await keys.PressAsync("p");
        await keys.AssertFocusAsync("#menu-post-publish");
        IResponse response = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), answer => answer.Request.Method == "POST");
        Assert.True(response.Ok);
        Assert.Contains("do=publish", response.Request.PostData ?? "", StringComparison.Ordinal);
        await Expect(page.Locator("#menu-posted")).ToHaveTextAsync("Posted: publish");
        await Expect(page.Locator("#menu-post")).ToBeHiddenAsync();
    }
}
