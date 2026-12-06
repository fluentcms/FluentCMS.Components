using System.Collections.Specialized;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

public sealed class ContentListTests(GalleryFixture gallery)
{
    private const string Path = "content-list";
    private const string Spring = "whats-new-spring-release";
    private const string ReleaseNotes = "release-notes-1-0";
    private const string ContentModel = "designing-a-content-model";
    private const string FirstByTitle = "A field guide to structured rich text";
    private const string LastByTitle = "What's new in the spring release";

    [Theory]
    [ModeData]
    public async Task ListShowsTheSampleAndPagesThroughIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await ScreenChecks.AssertFrameAsync(page, mode, "Articles", "Articles");
        await Expect(page.Locator("#list-count")).ToHaveTextAsync($"{ScreenChecks.Articles} articles");
        await Expect(page.Locator("#list-views .fl-tabs__tab")).ToContainTextAsync(["All", "My drafts", "Scheduled", "Needs translation"]);
        await Expect(page.Locator("#list-views .fl-tabs__count")).ToHaveTextAsync(
            [$"{ScreenChecks.Articles}", $"{ScreenChecks.Drafts}", $"{ScreenChecks.Scheduled}", $"{ScreenChecks.Untranslated}"]);
        await Expect(page.Locator("#list-views [aria-current=page]")).ToContainTextAsync("All");

        await Expect(page.Rows()).ToHaveCountAsync(10);
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync("What's new in the spring release");
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync(Spring);
        await Expect(page.Row(Spring).Locator("[data-locale=en]")).ToHaveTextAsync("ENModified");
        await Expect(page.Row(ReleaseNotes)).ToContainTextAsync("Publishes 1 Dec, 09:00");
        await Expect(page.Row(ContentModel).Locator("td:nth-child(3) .fl-badge--info")).ToHaveTextAsync("DE No translation");
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 128");
        await Expect(page.Locator("#list-table th[aria-sort]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Updated"));
        await Expect(page.Locator("#list-table th[aria-sort]")).ToHaveAttributeAsync("aria-sort", "descending");

        // Pagination is a navigation of real links, used here with the keyboard alone.
        ILocator pages = page.GetByRole(AriaRole.Navigation, new() { Name = "Pages of articles" });
        await pages.GetByRole(AriaRole.Link, new() { Name = "Page 2", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?page=2"));
        await Expect(page.Range()).ToHaveTextAsync("11 to 20 of 128");
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync("Notes on content modeling");
        await Expect(pages.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 2");
        await pages.GetByRole(AriaRole.Link, new() { Name = "Next page" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?page=3"));
        await Expect(page.Range()).ToHaveTextAsync("21 to 30 of 128");

        // The size of a page: a native select of the filter form, or a request in place where the page is interactive.
        await pages.GetByRole(AriaRole.Combobox, new() { Name = "Rows per page" }).SelectOptionAsync("25");
        if (!mode.IsInteractive())
        {
            await page.Locator("#list-apply").ClickAsync();
        }
        await Expect(page.Rows()).ToHaveCountAsync(25);
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("25", null), (query["size"], query["page"]));
        await Expect(page.Range()).ToHaveTextAsync("1 to 25 of 128");
        await pages.GetByRole(AriaRole.Link, new() { Name = "Page 6", Exact = true }).ClickAsync();
        await Expect(page.Rows()).ToHaveCountAsync(3);
        await Expect(page.Range()).ToHaveTextAsync("126 to 128 of 128");
        await Expect(pages.GetByRole(AriaRole.Link, new() { Name = "Next page" })).ToBeDisabledAsync();
    }

    [Theory]
    [ModeData]
    public async Task SortHeadersOrderTheWholeResultThroughTheAddress(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Theme = "dark" });
        IPage page = sample.Page;
        ILocator title = page.Locator("#list-table > thead a.fl-table__sort", new() { HasText = "Title" });

        await title.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort=title%3Aasc"));
        await Expect(page.Locator("#list-table th[aria-sort=ascending]")).ToContainTextAsync("Title");
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync(FirstByTitle);
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 128");

        // The order holds on the next page of the same result.
        await page.GetByRole(AriaRole.Link, new() { Name = "Page 13", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort=title%3Aasc&page=13"));
        await Expect(page.Rows().Last.Locator("th")).ToContainTextAsync(LastByTitle);

        // A new order starts at the first page.
        await title.ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort=title%3Adesc"));
        await Expect(page.Locator("#list-table th[aria-sort=descending]")).ToContainTextAsync("Title");
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync(LastByTitle);

        await title.ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort="));
        await Expect(page.Locator("#list-table th[aria-sort]")).ToHaveCountAsync(0);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");

        if (mode.IsInteractive())
        {
            // Shift adds a key after the first one; only the first carries aria-sort.
            await page.Locator("#list-table > thead a.fl-table__sort", new() { HasText = "Category" }).ClickAsync();
            await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort=category%3Aasc"));
            await title.ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
            await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&sort=category%3Aasc%2Ctitle%3Aasc"));
            await Expect(page.Locator("#list-table th[aria-sort]")).ToContainTextAsync("Category");
            await Expect(page.Rows().First.Locator("td").Nth(3)).ToHaveTextAsync("Engineering");
            await Expect(page.Rows().First.Locator("th")).ToContainTextAsync("A guide to");
        }
    }

    [Theory]
    [ModeData]
    public async Task FilterMenusNarrowTheListWithTheKeyboardAndAnEmptyResultOffersTheReset(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = "compact" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        // One choice of several: a menu of radio items that are links. Enter opens it and the arrow keys move in it.
        ILocator status = page.GetByRole(AriaRole.Menu, new() { Name = "Status" });
        await page.OpenWithKeyAsync("#list-status");
        await Expect(status.GetByRole(AriaRole.Menuitemradio, new() { Name = "Any" })).ToBeFocusedAsync();
        await Expect(status.GetByRole(AriaRole.Menuitemradio, new() { Name = "Any" })).ToHaveAttributeAsync("aria-checked", "true");
        for (int press = 0; press < 3; press++)
        {
            await keys.PressAsync("ArrowDown");
        }
        await Expect(status.GetByRole(AriaRole.Menuitemradio, new() { Name = "Draft" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#list-status .fl-toolbar__value")).ToHaveTextAsync("Draft");
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 11");
        await Expect(status).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#list-status");

        // A filter of the Add filter menu joins the others, and leaves again.
        ILocator scheduled = page.GetByRole(AriaRole.Menu, new() { Name = "Add filter" }).GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Scheduled" });
        await page.Locator("#list-add").ClickAsync();
        await scheduled.ClickAsync();
        await Expect(page.Range()).ToHaveTextAsync("1 to 2 of 2");
        await Expect(page.Rows()).ToContainTextAsync(["Publishes 1 Dec, 09:00", "Publishes 3 Dec, 08:00"]);
        await Expect(page.Locator("#list-add")).ToContainTextAsync("Add filter (1)");
        if (!mode.IsInteractive())
        {
            await page.Locator("#list-add").ClickAsync();
        }
        await Expect(scheduled).ToHaveAttributeAsync("aria-checked", "true");
        await scheduled.ClickAsync();
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 11");
        if (mode.IsInteractive())
        {
            await keys.PressAsync("Escape");
        }

        // Several choices: a menu of checkbox items. Arrow down on its button opens it.
        ILocator author = page.GetByRole(AriaRole.Menu, new() { Name = "Author" });
        ILocator elena = author.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Elena Marsh" });
        await page.OpenWithKeyAsync("#list-author", "ArrowDown");
        await Expect(author.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Ada Lindqvist" })).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(elena).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Range()).ToHaveTextAsync($"1 to {ScreenChecks.Drafts} of {ScreenChecks.Drafts}");
        await Expect(page.Rows().Locator("td:nth-child(4)")).ToContainTextAsync(Enumerable.Repeat("Elena Marsh", ScreenChecks.Drafts));
        await Expect(page.Locator("#list-author .fl-toolbar__value")).ToHaveTextAsync("Elena Marsh");
        if (mode.IsInteractive())
        {
            // The menu stays open for the next choice, with focus on the item, and Escape gives focus back to its button.
            await Expect(elena).ToHaveAttributeAsync("aria-checked", "true");
            await Expect(elena).ToBeFocusedAsync();
            await keys.PressAsync("ArrowDown");
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#list-author .fl-toolbar__value")).ToHaveTextAsync("2");
            await Expect(page.Range()).ToHaveTextAsync("1 to 8 of 8");
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#list-author .fl-toolbar__value")).ToHaveTextAsync("Elena Marsh");
            await keys.PressAsync("Escape");
            await Expect(author).ToBeHiddenAsync();
            await keys.AssertFocusAsync("#list-author");
        }
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("draft", "elena", "compact"), (query["status"], query["author"], query["density"]));

        // A saved view is a page of its own: it starts without the filters.
        await page.Locator("#list-views").GetByRole(AriaRole.Link, new() { Name = "Scheduled" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?density=compact&view=scheduled"));
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);
        await Expect(page.Locator("#list-views [aria-current=page]")).ToContainTextAsync("Scheduled");
        await Expect(page.Locator("#list-status .fl-toolbar__value")).ToHaveTextAsync("Any");
        await Expect(page.Locator("#list-reset")).ToHaveCountAsync(0);

        // Enter in the field submits the native form.
        await page.Locator("#list-search").FocusAsync();
        await page.Keyboard.TypeAsync("no such article");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#list-empty")).ToContainTextAsync("No articles match");
        await Expect(page.Rows()).ToHaveCountAsync(0);
        await Expect(page.Range()).ToHaveTextAsync("No items");
        await Expect(page.Locator("#list-search")).ToHaveValueAsync("no such article");
        Assert.Equal("scheduled", HttpUtility.ParseQueryString(new Uri(page.Url).Query)["view"]);
        await Accessibility.AssertNoViolationsAsync(page);
        await Wcag.AssertTargetSizesAsync(page);

        await keys.TabToAsync("#list-empty-reset");
        await keys.AssertFocusNameAsync("Reset filters");
        await keys.PressAsync("Enter");
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);
        await Expect(page.Locator("#list-search")).ToHaveValueAsync("");
        await Expect(page.Locator("#list-reset")).ToHaveCountAsync(0);
        query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("scheduled", null, "compact"), (query["view"], query["q"], query["density"]));
        if (mode.IsInteractive())
        {
            // The link that had focus is gone with the filters; the heading of the page takes it.
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        }
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
    }

    [Theory]
    [ModeData]
    public async Task ColumnsAndLocalesMenusChangeHowTheListIsDrawnAndKeepItsPage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list?page=2");
        IPage page = sample.Page;
        ILocator columns = page.GetByRole(AriaRole.Menu, new() { Name = "Columns" });

        await page.Locator("#list-columns").ClickAsync();
        await Expect(columns.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Title" })).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(page.Locator("#list-table > thead th", new() { HasText = "Author" })).ToHaveCountAsync(1);
        await columns.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Author" }).ClickAsync();
        await Expect(page.Locator("#list-table > thead th", new() { HasText = "Author" })).ToHaveCountAsync(0);
        await Expect(page.Rows().First.Locator("td")).ToHaveCountAsync(5);
        if (mode.IsInteractive())
        {
            await Expect(columns.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Author" })).ToHaveAttributeAsync("aria-checked", "false");
            await page.Keyboard.PressAsync("Escape");
            await page.Keys().AssertFocusAsync("#list-columns");
        }

        await page.Locator("#list-locales").ClickAsync();
        await page.GetByRole(AriaRole.Menu, new() { Name = "Locales" }).GetByRole(AriaRole.Menuitemradio, new() { Name = "FR" }).ClickAsync();
        await Expect(page.Locator("#list-locales .fl-toolbar__value")).ToHaveTextAsync("FR");
        await Expect(page.Rows().Locator("[data-locale=fr]")).ToHaveCountAsync(10);
        await Expect(page.Rows().Locator("[data-locale=en]")).ToHaveCountAsync(0);
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("author", "fr", "2"), (query["hide"], query["locales"], query["page"]));
        await Expect(page.Range()).ToHaveTextAsync("11 to 20 of 128");
        await Expect(page.Locator("#list-reset")).ToHaveCountAsync(0);

        // The page menu: the export is a link the browser saves, and the schema opens in a dialog that gives focus back to the menu button.
        await page.Locator("#list-more").ClickAsync();
        ILocator export = page.Locator("#list-export");
        await Expect(export).ToHaveAttributeAsync("download", "articles.csv");
        string csv = Uri.UnescapeDataString((await export.GetAttributeAsync("href") ?? "").Split(',', 2)[1]);
        Assert.Equal(ScreenChecks.Articles + 1, csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.StartsWith("Title,Slug,EN,FR,DE,Author,Category,Updated", csv, StringComparison.Ordinal);
        await page.Locator("#list-schema-item").ClickAsync();
        ILocator schema = page.GetByRole(AriaRole.Dialog, new() { Name = "Schema of the Article type" });
        await Expect(schema).ToBeVisibleAsync();
        await Expect(schema.Locator("dt")).ToHaveCountAsync(9);
        await page.Keyboard.PressAsync("Escape");
        await Expect(schema).ToBeHiddenAsync();
        await page.Keys().AssertFocusAsync("#list-more");
    }

    [Theory]
    [ModeData]
    public async Task CheckedArticlesTakeTheSampleActionsAndADeletionAsksFirst(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator bar = page.GetByRole(AriaRole.Group, new() { Name = "Selection" });
        await Expect(bar).ToBeHiddenAsync();

        // Space on a focused checkbox of a row, then back to the bar that appeared.
        KeyboardDriver keys = page.Keys();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select What's new in the spring release" }).FocusAsync();
        await keys.PressAsync("Space");
        await Expect(bar).ToBeVisibleAsync();
        // Enter in a checkbox presses the first submit button of the form, which here submits nowhere.
        await keys.PressAsync("Enter");
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select Release notes 1.0" }).CheckAsync();
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");
        }
        await Expect(page.Locator("#list-result-alert, .fl-toast")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Select What's new in the spring release" })).ToBeCheckedAsync();
        await page.Locator("#list-publish").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Published 2 articles")).ToContainTextAsync("What's new in the spring release, Release notes 1.0");
        await Expect(page.Row(Spring).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        await Expect(page.Row(ReleaseNotes).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        if (mode.IsInteractive())
        {
            await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Select Release notes 1.0" })).ToBeCheckedAsync();
            await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");
            // The toast undoes what it reports, and leaves when its action is used.
            await Result(page, mode, "Published 2 articles").GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
            await Expect(page.Row(Spring).Locator("[data-locale=en]")).ToHaveTextAsync("ENModified");
            await Expect(page.Row(ReleaseNotes).Locator("[data-locale=en]")).ToHaveTextAsync("ENDraft");
            await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);
        }

        // The menu of one row, with the keyboard alone. Its action closes the menu and gives focus back to its button.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "More actions for Designing a content model that lasts" })).ToHaveAttributeAsync("id", $"list-row-{ContentModel}");
        await page.OpenWithKeyAsync($"#list-row-{ContentModel}");
        ILocator menu = page.GetByRole(AriaRole.Menu, new() { Name = "Designing a content model that lasts" });
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Edit" })).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Unpublish EN" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Unpublished 1 article")).ToContainTextAsync("Designing a content model that lasts");
        await Expect(page.Row(ContentModel).Locator("[data-locale=en]")).ToHaveTextAsync("ENUnpublished");
        if (mode.IsInteractive())
        {
            await keys.AssertFocusAsync($"#list-row-{ContentModel}");
        }

        // Deletion asks first, in an alert dialog whose first focus is the safe button.
        foreach (string name in new[] { "Typed content, no magic", "A field guide to structured rich text" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).CheckAsync();
        }
        foreach (string name in new[] { "What's new in the spring release", "Release notes 1.0" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).UncheckAsync();
        }
        ILocator dialog = page.GetByRole(AriaRole.Alertdialog);
        await page.Locator("#list-delete").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveAccessibleNameAsync(mode.IsInteractive() ? "Delete 2 articles?" : "Delete the checked articles?");
        await Expect(dialog).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex("cannot be undone"));
        await Expect(page.Locator("#list-delete-cancel")).ToBeFocusedAsync();
        Assert.True(await Overlay.IsModalAsync(page.Locator("#list-delete-dialog")));
        await Accessibility.AssertNoViolationsAsync(page);
        await Wcag.AssertTargetSizesAsync(page);

        // No way of closing the dialog deletes, and focus is back on the button that opened it.
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#list-delete");
        await Expect(page.Row("typed-content-no-magic")).ToHaveCountAsync(1);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("128 articles");

        await keys.PressAsync("Enter");
        await Expect(page.Locator("#list-delete-cancel")).ToBeFocusedAsync();
        await page.HeardOpenAsync("#list-delete-dialog", mode);
        await keys.TabAsync();
        await keys.AssertFocusAsync("#list-delete-confirm");
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Deleted 2 articles")).ToContainTextAsync("Typed content, no magic, A field guide to structured rich text");
        await Expect(page.Row("typed-content-no-magic")).ToHaveCountAsync(0);
        await Expect(page.Row("field-guide-rich-text")).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("126 articles");
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 126");
        await Expect(page.Rows()).ToHaveCountAsync(10);
        await Expect(dialog).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            // The button that opened the dialog left with the bar, so focus goes to the region around it: the main region of the shell.
            await keys.AssertFocusAsync("#screen-main");
            await Expect(Result(page, mode, "Deleted 2 articles").GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToHaveCountAsync(0);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DeleteInTheMenuOfARowDeletesThatRowAloneAndLeavesTheSelection(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.GetByRole(AriaRole.Menu, new() { Name = "Designing a content model that lasts" });
        ILocator dialog = page.GetByRole(AriaRole.Alertdialog);
        foreach (string name in new[] { "What's new in the spring release", "Release notes 1.0" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).CheckAsync();
        }
        await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");

        // The last item of the row's menu opens the same dialog for that row alone.
        await page.OpenWithKeyAsync($"#list-row-{ContentModel}");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Edit" })).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Delete…" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToHaveAccessibleNameAsync("Delete “Designing a content model that lasts”?");
        await Expect(page.Locator("#list-delete-cancel")).ToBeFocusedAsync();

        // Cancel deletes nothing. The item is hidden again with its menu, so focus is on the button of that menu.
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync($"#list-row-{ContentModel}");
        await Expect(page.Row(ContentModel)).ToHaveCountAsync(1);

        await keys.PressAsync("Enter");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Edit" })).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#list-delete-cancel")).ToBeFocusedAsync();
        await page.HeardOpenAsync("#list-delete-dialog", mode);
        await keys.TabAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast", new() { HasText = "Deleted 1 article" })).ToContainTextAsync("Designing a content model that lasts");
        await Expect(page.Row(ContentModel)).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("127 articles");
        // The checked rows are not what was deleted, and they stay checked.
        await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Select Release notes 1.0" })).ToBeCheckedAsync();
        // The button of the row went with it; focus is on a region around its place, not lost on the page.
        await Expect(page.Locator("body")).Not.ToBeFocusedAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.querySelector('#screen-main').contains(document.activeElement)"), "Focus left the main region.");
    }

    [Theory]
    [ModeData]
    public async Task OverlaysOfTheListOpenAndCloseWithoutMotionWhenMotionIsReduced(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select Release notes 1.0" }).CheckAsync();
        await Expect(page.Locator("#list-status")).ToHaveAttributeAsync("aria-expanded", "false");

        foreach ((string opener, string overlay) in new[]
        {
            ("#list-status", "#list-status-menu"), ("#list-schedule", "#list-schedule-dialog"), ("#list-delete", "#list-delete-dialog"),
            ($"#list-open-{ContentModel}", $"#list-panel-{ContentModel}"), ("#screen-user", "#screen-user-menu"), ("#screen-notifications", "#screen-notices"),
        })
        {
            await page.Locator(opener).FocusAsync();
            await Wcag.AssertNoMotionAsync(page, async () =>
            {
                await keys.PressAsync("Enter");
                await Expect(page.Locator(overlay)).ToBeVisibleAsync();
                await keys.PressAsync("Escape");
                await Expect(page.Locator(overlay)).ToBeHiddenAsync();
                await keys.AssertFocusAsync(opener);
            });
        }
    }

    [Theory]
    [ModeData]
    public async Task ScheduleDialogSavesOrCancelsAndGivesFocusBackToItsButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.GetByRole(AriaRole.Dialog, new() { Name = mode.IsInteractive() ? "Schedule 2 articles" : "Schedule the checked articles" });
        foreach (string name in new[] { "What's new in the spring release", "Designing a content model that lasts" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).CheckAsync();
        }

        // Cancel changes nothing, and focus is back on the button that opened the dialog.
        await page.Locator("#list-schedule").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#list-schedule-at")).ToBeFocusedAsync();
        await page.Locator("#list-schedule-at").FillAsync("2026-12-24T08:30");
        await page.Locator("#list-schedule-cancel").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#list-schedule");
        await Expect(page.Row(Spring)).Not.ToContainTextAsync("24 Dec");

        // Saving sets the schedule of the checked articles.
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await page.HeardOpenAsync("#list-schedule-dialog", mode);
        await page.Locator("#list-schedule-at").FillAsync("2026-12-24T08:30");
        await dialog.GetByRole(AriaRole.Radio, new() { Name = "Unpublish" }).CheckAsync();
        await page.Locator("#list-schedule-save").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Scheduled 2 articles")).ToContainTextAsync("Unpublishes 24 Dec, 08:30");
        await Expect(page.Row(Spring)).ToContainTextAsync("Unpublishes 24 Dec, 08:30");
        await Expect(page.Row(ContentModel)).ToContainTextAsync("Unpublishes 24 Dec, 08:30");
        await Expect(page.Row(ReleaseNotes)).ToContainTextAsync("Publishes 1 Dec, 09:00");
        await Expect(dialog).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            // The checked rows stay, and so does the button that opened the dialog: focus is back on it.
            await keys.AssertFocusAsync("#list-schedule");
            await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");
        }
    }

    [Theory]
    [ModeData]
    public async Task SidePanelOfARowActsOnItAndItsToastCanBeUsedWhileThePanelIsModal(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator panel = page.Locator($"#list-panel-{ContentModel}");

        await page.Locator($"#list-open-{ContentModel}").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(panel).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(panel));
        Assert.True(await Overlay.IsInertAsync(page.Locator("#list-search")));
        await Expect(panel).ToHaveAccessibleNameAsync("Designing a content model that lasts");
        await Expect(panel.Locator("dd")).ToContainTextAsync(["designing-a-content-model", "Ada Lindqvist", "Guide"]);
        await Accessibility.AssertNoViolationsAsync(page);
        await Wcag.AssertTargetSizesAsync(page);

        if (!mode.IsInteractive())
        {
            // The button of the panel posts its row, and the answer is a new document with an alert.
            await panel.GetByRole(AriaRole.Button, new() { Name = "Unpublish EN" }).ClickAsync();
            await Expect(Result(page, mode, "Unpublished 1 article")).ToContainTextAsync("Designing a content model that lasts");
            await Expect(page.Row(ContentModel).Locator("[data-locale=en]")).ToHaveTextAsync("ENUnpublished");
            return;
        }

        // The region of the toasts moves into the panel once the page has reported its opening.
        await Expect(panel).ToHaveAttributeAsync("data-fl-overlay-open", new System.Text.RegularExpressions.Regex("^1:[1-9]"));
        await panel.GetByRole(AriaRole.Button, new() { Name = "Unpublish EN" }).FocusAsync();
        await keys.PressAsync("Enter");
        ILocator toast = panel.Locator("> .fl-toast-region .fl-toast", new() { HasText = "Unpublished 1 article" });
        await Expect(toast).ToBeVisibleAsync();
        await Expect(panel.Locator("[data-panel-state=en]")).ToHaveTextAsync("ENUnpublished");
        await Expect(panel).ToBeVisibleAsync();

        // The action of the toast is reached with Tab from the panel and pressed while the page behind it is inert.
        await keys.TabToAsync($"#list-panel-{ContentModel} .fl-toast .fl-button", maxPresses: 8);
        await keys.PressAsync("Enter");
        await Expect(panel.Locator("[data-panel-state=en]")).ToHaveTextAsync("ENPublished");
        await Expect(page.Row(ContentModel).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        await Expect(toast).ToHaveCountAsync(0);
        await Expect(panel).ToBeVisibleAsync();
        Assert.True(await panel.EvaluateAsync<bool>("panel => panel.contains(document.activeElement)"), "Focus left the panel when the toast was used.");

        await keys.PressAsync("Escape");
        await Expect(panel).ToBeHiddenAsync();
        await keys.AssertFocusAsync($"#list-open-{ContentModel}");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SelectionIsTheCheckedRowsOfThePageAndFollowsThemThroughASort(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list?view=drafts");
        IPage page = sample.Page;
        ILocator all = page.GetByRole(AriaRole.Checkbox, new() { Name = "Select all rows on this page" });
        ILocator count = page.Locator("#list-selected");

        await all.CheckAsync();
        await Expect(count).ToHaveTextAsync($"{ScreenChecks.Drafts} selected");
        await Expect(page.Rows().GetByRole(AriaRole.Checkbox, new() { Checked = true })).ToHaveCountAsync(ScreenChecks.Drafts);
        await all.UncheckAsync();
        await Expect(page.Rows().GetByRole(AriaRole.Checkbox, new() { Checked = true })).ToHaveCountAsync(0);

        string[] ids = await page.Rows().EvaluateAllAsync<string[]>("rows => rows.map(row => row.dataset.flTableRow)");
        await page.Row(ids[0]).GetByRole(AriaRole.Checkbox).CheckAsync();
        await page.Row(ids[6]).GetByRole(AriaRole.Checkbox).CheckAsync();
        await Expect(count).ToHaveTextAsync("2 selected");
        await Expect(all).ToHaveJSPropertyAsync("indeterminate", true);

        await page.Locator("#list-table > thead a.fl-table__sort", new() { HasText = "Updated" }).ClickAsync();
        await Expect(page.Locator("#list-table th[aria-sort]")).ToHaveCountAsync(0);
        await page.Locator("#list-table > thead a.fl-table__sort", new() { HasText = "Updated" }).ClickAsync();
        await Expect(page.Locator("#list-table th[aria-sort=ascending]")).ToContainTextAsync("Updated");
        Assert.Equal(Enumerable.Reverse(ids), await page.Rows().EvaluateAllAsync<string[]>("rows => rows.map(row => row.dataset.flTableRow)"));
        await Expect(page.Row(ids[0]).GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();
        await Expect(page.Row(ids[6]).GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();
        await Expect(count).ToHaveTextAsync("2 selected");

        // Clearing keeps the bar while it holds focus, so the focused button is not taken away.
        await page.Locator("#list-clear").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(count).ToHaveTextAsync("0 selected");
        await Expect(page.Locator("#list-clear")).ToBeFocusedAsync();
        await page.Keys().TabToAsync("[role=region]", maxPresses: 3);
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Selection" })).ToBeHiddenAsync();

        // A row that leaves the page leaves the selection.
        await page.Row(ids[0]).GetByRole(AriaRole.Checkbox).CheckAsync();
        await page.Locator("#list-views").GetByRole(AriaRole.Link, new() { Name = "Scheduled" }).ClickAsync();
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);
        await Expect(count).ToHaveTextAsync("0 selected");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EveryMatchCanBeSelectedAndASlowActionShowsItsProgress(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list?status=modified&delay=2400");
        IPage page = sample.Page;
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 12");
        await Expect(page.Locator("#list-select-all")).ToHaveCountAsync(0);

        // Every row of the page is checked and more match: the bar offers them all.
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select all rows on this page" }).CheckAsync();
        await Expect(page.Locator("#list-selected")).ToHaveTextAsync("10 selected");
        await page.Locator("#list-select-all").FocusAsync();
        await Expect(page.Locator("#list-select-all")).ToHaveTextAsync("Select all 12 that match");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#list-selected")).ToHaveTextAsync("All 12 selected");
        await Expect(page.Locator("#list-select-all")).ToHaveCountAsync(0);
        // The button that was pressed is gone; the count that now says so has focus.
        await Expect(page.Locator("#list-selected")).ToBeFocusedAsync();

        // The sample store takes its time, so the bar shows how far the action is.
        await page.Locator("#list-publish").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        ILocator progress = page.GetByRole(AriaRole.Progressbar, new() { Name = "Publishing" });
        // The action takes about two seconds here, 200 ms for each article, so that the bar can be read while it runs.
        await Expect(progress).ToHaveAttributeAsync("max", "12");
        Assert.Equal(["true", "true"], await page.EvaluateAsync<string[]>(
            "() => [document.querySelector('#list-publish').getAttribute('aria-busy'), String(document.querySelector('#list-delete').disabled)]"));
        await Expect(page.Locator("#list-progress-text")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^Publishing ([1-9]|1[0-2]) of 12$"));
        await Expect(page.Locator(".fl-toast", new() { HasText = "Published 12 articles" })).ToBeVisibleAsync(new() { Timeout = 15000 });
        await Expect(progress).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-publish")).Not.ToHaveAttributeAsync("aria-busy", "true");
        // Nothing is modified any more, so the filter shows its empty state.
        await Expect(page.Locator("#list-empty")).ToContainTextAsync("No articles match");

        await page.Locator(".fl-toast", new() { HasText = "Published 12 articles" }).GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 12");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SlowStoreShowsTheLoadingStateBeforeItsRows(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        await page.AddInitScriptAsync("""
            window.listStates = [];
            new MutationObserver(() => {
              const table = document.querySelector('#list-table');
              if (!table) return;
              const state = table.getAttribute('aria-busy') === 'true'
                ? 'loading:' + (document.querySelector('#list-actions > [role=status]')?.textContent ?? '')
                : 'rows:' + table.querySelectorAll('tbody > tr[data-fl-table-row]').length;
              if (window.listStates.at(-1) !== state) window.listStates.push(state);
            }).observe(document, {subtree: true, childList: true, attributes: true});
            """);
        Assert.True((await page.GotoAsync(Address(mode, "content-list?delay=400")))?.Ok);
        await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        await Expect(page.Locator("#list-table")).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(page.Rows()).ToHaveCountAsync(10);
        // The server draws the rows; the interactive page then asks its store again and waits for it.
        Assert.Equal(["rows:10", "loading:Loading", "rows:10"], await StatesAsync(page));

        await page.GetByRole(AriaRole.Link, new() { Name = "Page 13", Exact = true }).ClickAsync();
        await Expect(page.Rows()).ToHaveCountAsync(8);
        Assert.Equal(["rows:10", "loading:Loading", "rows:10", "loading:Loading", "rows:8"], await StatesAsync(page));
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?delay=400&page=13"));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ListWorksWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(Address(mode, "content-list?theme=light")))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));

        // Each control is a link or a form, so each answer is a new document.
        await NavigateAsync(page, () => page.Locator("#list-table > thead a.fl-table__sort", new() { HasText = "Title" }).ClickAsync());
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=light&sort=title%3Aasc"));
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync(FirstByTitle);

        // A filter is a link in a popover that the browser opens from its button.
        await page.Locator("#list-category").ClickAsync();
        await NavigateAsync(page, () => page.Locator("#list-category-menu").GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "Guide" }).ClickAsync());
        await Expect(page.Locator("#list-category .fl-toolbar__value")).ToHaveTextAsync("Guide");
        await page.Locator("#list-search").FillAsync("guide");
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Rows per page" }).SelectOptionAsync("25");
        await NavigateAsync(page, () => page.Locator("#list-apply").ClickAsync());
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("light", "title:asc", "guide", "guide", "25"), (query["theme"], query["sort"], query["q"], query["category"], query["size"]));
        await Expect(page.Rows().First.Locator("th")).ToContainTextAsync(FirstByTitle);
        string total = (await page.Range().InnerTextAsync()).Split(" of ")[1];
        Assert.InRange(int.Parse(total, System.Globalization.CultureInfo.InvariantCulture), 2, 25);
        await Expect(page.Rows().Locator("td:nth-child(5)")).ToHaveTextAsync(Enumerable.Repeat("Guide", int.Parse(total, System.Globalization.CultureInfo.InvariantCulture)));

        // The checked rows and the pressed button are what the form posts.
        int posts = 0;
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                Interlocked.Increment(ref posts);
            }
        };
        await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {FirstByTitle}" }).CheckAsync();
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Selection" })).ToBeVisibleAsync();
        // Enter in a checkbox starts no action: the first submit button of the form submits nowhere.
        await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {FirstByTitle}" }).PressAsync("Enter");
        NameValueCollection posted = await PostAsync(page, "#list-publish");
        Assert.Equal(1, Volatile.Read(ref posts));
        Assert.Equal("field-guide-rich-text", Assert.Single(posted.GetValues("selected") ?? []));
        Assert.Equal("publish", posted["action"]);
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" })).ToContainTextAsync("Published 1 article");
        await Expect(page.Row("field-guide-rich-text").Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        Assert.Equal(query.ToString(), HttpUtility.ParseQueryString(new Uri(page.Url).Query).ToString());

        // The answer has nothing checked, so the native reset of the bar clears what is checked after it.
        ILocator box = page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {FirstByTitle}" });
        await Expect(box).Not.ToBeCheckedAsync();
        await box.CheckAsync();
        await page.Locator("#list-clear").ClickAsync();
        await Expect(box).Not.ToBeCheckedAsync();

        posted = await PostAsync(page, "#list-publish");
        Assert.Null(posted["selected"]);
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" })).ToContainTextAsync("Check at least one article first.");

        // The dialog opens through its invoker command, and only its own button posts the deletion.
        await box.CheckAsync();
        await page.Locator("#list-delete").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
        await page.Locator("#list-delete-cancel").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeHiddenAsync();
        Assert.Equal(2, Volatile.Read(ref posts));
        await page.Locator("#list-delete").ClickAsync();
        posted = await PostAsync(page, "#list-delete-confirm");
        Assert.Equal("delete", posted["action"]);
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" })).ToContainTextAsync("Deleted 1 article");
        await Expect(page.Row("field-guide-rich-text")).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("127 articles");

        // The action of one row posts its id and no bulk action.
        string row = await page.Rows().First.GetAttributeAsync("data-fl-table-row") ?? "";
        await page.Locator($"#list-row-{row}").ClickAsync();
        posted = await PostAsync(page, $"#list-row-menu-{row} button[name=row][value='{row}']");
        Assert.Equal((row, null), (posted["row"], posted["action"]));
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" })).ToContainTextAsync("1 article");

        // The reset takes the filters out and keeps the order and the size of a page.
        await NavigateAsync(page, () => page.Locator("#list-reset").ClickAsync());
        query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("light", "title:asc", null, null, "25"), (query["theme"], query["sort"], query["q"], query["category"], query["size"]));
        await Expect(page.Range()).ToHaveTextAsync("1 to 25 of 128");
    }

    [Theory]
    [ModeData]
    public Task ScreenPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task At320BothDensitiesKeepTheTargetsAndTheReflowWithTheSelectionBar(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new()
            {
                Width = 320, Height = 800, Theme = "dark", Direction = "rtl", Density = density,
            });
            IPage page = sample.Page;
            await page.Rows().First.GetByRole(AriaRole.Checkbox).CheckAsync();
            await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Selection" })).ToBeVisibleAsync();
            foreach (ForcedColors colors in new[] { ForcedColors.None, ForcedColors.Active })
            {
                await page.EmulateMediaAsync(new() { ForcedColors = colors });
                await Wcag.AssertTargetSizesAsync(page);
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await ScreenChecks.AssertMainDoesNotScrollSidewaysAsync(page);
            }
            if (density == "compact")
            {
                await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
                await Accessibility.AssertNoViolationsAsync(page);
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task ShortWindowNeverObscuresFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 1280, Height = 400, ReducedMotion = true });
        await ScreenChecks.AssertFocusIsNeverObscuredAsync(sample.Page);
    }

    // The states from the last one before the first loading: while the document arrives the table may be seen with some of its rows.
    private static async Task<string[]> StatesAsync(IPage page)
    {
        string[] states = await page.EvaluateAsync<string[]>("window.listStates");
        int loading = Array.IndexOf(states, "loading:Loading");
        Assert.True(loading > 0, $"Expected rows and then a loading state, got: {string.Join(", ", states)}");
        return states[(loading - 1)..];
    }

    // Where the page is interactive an action answers with a toast; where its form is posted, with the alert above the list.
    private static ILocator Result(IPage page, RenderMode mode, string title) => mode.IsInteractive()
        ? page.Locator(".fl-toast", new() { HasText = title })
        : page.Locator("#list-result-alert", new() { HasText = title });

    private string Address(RenderMode mode, string rest) => new Uri(gallery.BaseAddress, $"{mode.Segment()}/{rest}").AbsoluteUri;

    private static async Task NavigateAsync(IPage page, Func<Task> act)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(act, r => r.Request.IsNavigationRequest && r.Request.Method == "GET");
        Assert.True(response.Ok, $"Expected a new document, got HTTP {response.Status}.");
        // The response comes before the new document is committed, and WebKit can still report the old address then.
        await page.WaitForURLAsync(response.Url);
    }

    private static async Task<NameValueCollection> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/static/content-list", StringComparison.Ordinal));
        Assert.True(response.Ok && response.Request.IsNavigationRequest, $"Expected a successful POST document, got HTTP {response.Status}.");
        var values = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("article-actions", values["_handler"]);
        Assert.False(string.IsNullOrWhiteSpace(values["__RequestVerificationToken"]));
        return values;
    }
}
