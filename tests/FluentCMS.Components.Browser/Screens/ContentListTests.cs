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
        await Expect(page.Row(ContentModel).Locator(".gallery-screen-badge-missing")).ToHaveTextAsync("DE No translation");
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
    public async Task FiltersNarrowTheListAndAnEmptyResultOffersTheReset(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = "compact" });
        IPage page = sample.Page;

        await page.GetByRole(AriaRole.Combobox, new() { Name = "Status", Exact = true }).SelectOptionAsync("draft");
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Author", Exact = true }).SelectOptionAsync("elena");
        await page.Locator("#list-apply").ClickAsync();
        await Expect(page.Range()).ToHaveTextAsync($"1 to {ScreenChecks.Drafts} of {ScreenChecks.Drafts}");
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Drafts);
        await Expect(page.Rows().Locator("td:nth-child(4)")).ToContainTextAsync(Enumerable.Repeat("Elena Marsh", ScreenChecks.Drafts));
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal(("draft", "elena", "compact"), (query["status"], query["author"], query["density"]));
        await Expect(page.Locator("#list-status")).ToHaveValueAsync("draft");

        // A saved view is a page of its own: it starts without the filters.
        await page.Locator("#list-views").GetByRole(AriaRole.Link, new() { Name = "Scheduled" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?density=compact&view=scheduled"));
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);
        await Expect(page.Locator("#list-views [aria-current=page]")).ToContainTextAsync("Scheduled");
        await Expect(page.Locator("#list-status")).ToHaveValueAsync("");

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

        KeyboardDriver keys = page.Keys();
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

            // What the form shows and has not applied does not count as a filter.
            await page.GetByRole(AriaRole.Combobox, new() { Name = "Status", Exact = true }).SelectOptionAsync("draft");
            await Expect(page.Locator("#list-status")).ToHaveValueAsync("draft");
            await Expect(page.Locator("#list-reset")).ToHaveCountAsync(0);
            await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);
        }
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
    }

    [Theory]
    [ModeData]
    public async Task CheckedArticlesTakeTheSampleActions(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator bar = page.GetByRole(AriaRole.Group, new() { Name = "Selection" });
        ILocator result = page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" });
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
        await Expect(page.Locator("#list-result-alert")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Select What's new in the spring release" })).ToBeCheckedAsync();
        await page.Locator("#list-publish").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(result).ToContainTextAsync("Published 2 articles");
        await Expect(result).ToContainTextAsync("What's new in the spring release, Release notes 1.0");
        await Expect(page.Row(Spring).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        await Expect(page.Row(ReleaseNotes).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        await Expect(page.Row(ContentModel).Locator("[data-locale=en]")).ToHaveTextAsync("ENPublished");
        if (mode.IsInteractive())
        {
            await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Select Release notes 1.0" })).ToBeCheckedAsync();
            await Expect(page.Locator("#list-selected")).ToHaveTextAsync("2 selected");
        }

        // The action of one row.
        await page.GetByRole(AriaRole.Button, new() { Name = "Unpublish Designing a content model that lasts" }).ClickAsync();
        await Expect(result).ToContainTextAsync("Unpublished 1 article");
        await Expect(result).ToContainTextAsync("Designing a content model that lasts");
        await Expect(page.Row(ContentModel).Locator("[data-locale=en]")).ToHaveTextAsync("ENUnpublished");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Publish Designing a content model that lasts" })).ToBeVisibleAsync();

        // Deletion asks first, in a native disclosure.
        foreach (string name in new[] { "Typed content, no magic", "A field guide to structured rich text" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).CheckAsync();
        }
        foreach (string name in new[] { "What's new in the spring release", "Release notes 1.0" })
        {
            await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {name}" }).UncheckAsync();
        }
        await Expect(page.Locator("#list-delete-confirm")).ToBeHiddenAsync();
        await page.Locator("#list-delete-trigger").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(page.Locator("#list-delete-confirm")).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex("cannot be undone"));
        await Accessibility.AssertNoViolationsAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
        await page.Locator("#list-delete-confirm").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(result).ToContainTextAsync("Deleted 2 articles");
        await Expect(result).ToContainTextAsync("Typed content, no magic, A field guide to structured rich text");
        await Expect(page.Row("typed-content-no-magic")).ToHaveCountAsync(0);
        await Expect(page.Row("field-guide-rich-text")).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("126 articles");
        await Expect(page.Range()).ToHaveTextAsync("1 to 10 of 126");
        await Expect(page.Rows()).ToHaveCountAsync(10);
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

        await page.Locator("#list-search").FillAsync("guide");
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Category", Exact = true }).SelectOptionAsync("guide");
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

        await box.CheckAsync();
        await page.Locator("#list-delete-trigger").ClickAsync();
        posted = await PostAsync(page, "#list-delete-confirm");
        Assert.Equal("delete", posted["action"]);
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Result of the action" })).ToContainTextAsync("Deleted 1 article");
        await Expect(page.Row("field-guide-rich-text")).ToHaveCountAsync(0);
        await Expect(page.Locator("#list-count")).ToHaveTextAsync("127 articles");

        // The action of one row posts its id and no bulk action.
        string row = await page.Rows().First.GetAttributeAsync("data-fl-table-row") ?? "";
        posted = await PostAsync(page, $"#list-table button[name=row][value='{row}']");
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

    private string Address(RenderMode mode, string rest) => new Uri(gallery.BaseAddress, $"{mode.Segment()}/{rest}").AbsoluteUri;

    private static async Task NavigateAsync(IPage page, Func<Task> act)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(act, r => r.Request.IsNavigationRequest && r.Request.Method == "GET");
        Assert.True(response.Ok, $"Expected a new document, got HTTP {response.Status}.");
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
