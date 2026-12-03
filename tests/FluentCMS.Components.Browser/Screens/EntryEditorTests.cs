using System.Collections.Specialized;
using System.Text.RegularExpressions;
using System.Web;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

public sealed class EntryEditorTests(GalleryFixture gallery)
{
    private const string Path = "content-list/entry";
    private const string Title = "What's new in the spring release";

    [Theory]
    [ModeData]
    public async Task EditorShowsTheSampleEntryAndItsLocaleTabsArePages(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Theme = "dark" });
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        // The editor is below Articles, so that link of the navigation is the current one.
        await ScreenChecks.AssertFrameAsync(page, mode, Title, "Articles");
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb" }).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Home", "Articles"]);
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Modified");
        await Expect(page.Locator("#entry-saved")).ToHaveTextAsync("Saved 12 min ago by Jonas Weber");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 14");
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync(Title);
        await Expect(page.Locator("#entry-slug")).ToHaveValueAsync("whats-new-spring-release");
        await Expect(page.Locator("#entry-body")).ToHaveValueAsync(new Regex("^Spring is the season"));
        await Expect(page.Locator(".gallery-editor .fl-card__title")).ToHaveTextAsync(
            ["Sections", "SEO", "Status and schedule", "Details", "Hero image", "Version history", "Info"]);
        await Expect(page.Locator("#entry-versions .fl-timeline__item")).ToHaveCountAsync(4);
        await Expect(page.Locator("#entry-locale-states dd")).ToHaveTextAsync(["Modified", "Draft", "Published"]);
        await AssertTagsAsync(page, "releases", "product", "editor");
        await Expect(page.Locator("#entry-search-preview")).ToContainTextAsync("journal.northwind.example › articles › whats-new-spring-release");

        // The blocks are an ordered list of disclosures, in the order of the sample; the first is open.
        ILocator blocks = page.GetByRole(AriaRole.List, new() { Name = "Blocks, in their order" }).Locator("> li > .fl-sortable-list__content > details");
        await Expect(page.Locator("#entry-block-order")).ToHaveTextAsync("Hero, Quote, Gallery");
        await Expect(blocks).ToHaveCountAsync(3);
        await Expect(blocks.First).ToHaveAttributeAsync("open", "");
        await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Spring is here");
        await blocks.Nth(1).Locator("summary").ClickAsync();
        await Expect(page.Locator("#entry-quote-by")).ToHaveValueAsync("Ada Lindqvist");

        // A locale is a page: its tab is a link, and the address says which one is in view.
        ILocator tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Locale of this entry" });
        await Expect(tabs.GetByRole(AriaRole.Link)).ToHaveTextAsync([new Regex("^EN · English"), new Regex(@"^FR · French \(draft\)"), new Regex("^DE · German")]);
        await Expect(tabs.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("EN · English, Modified");
        await tabs.GetByRole(AriaRole.Link, new() { Name = "FR · French" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?theme=dark&locale=fr"));
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync("Les nouveautés de la version de printemps");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Draft");
        await Expect(page.Locator("#entry-body")).ToHaveAttributeAsync("lang", "fr");
        await Expect(tabs.Locator("[aria-current=page]")).ToContainTextAsync("FR · French");
        await Expect(page.Locator("#screen-locale")).ToHaveAccessibleNameAsync("Content locale: FR, French");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");

        // Any article of the sample opens by its identifier, and one that is not there says so.
        Assert.True((await page.GotoAsync(Address(mode, "content-list/entry?id=designing-a-content-model")))?.Ok);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Designing a content model that lasts");
        await Expect(page.Locator("#entry-locales").GetByRole(AriaRole.Link).Last).ToHaveTextAsync("DE · German (no translation)");
        Assert.True((await page.GotoAsync(Address(mode, "content-list/entry?id=no-such-entry")))?.Ok);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Entry not found");
        await Expect(page.Locator("#entry-missing")).ToContainTextAsync("No article has this address");
    }

    [Theory]
    [ModeData]
    public async Task SaveAndThePublishSplitButtonGiveTheSampleOutcomesWithTheKeyboard(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();

        await page.Locator("#entry-title").FillAsync("Spring release, edited");
        await page.Locator("#entry-title").PressAsync("Tab");
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#entry-unsaved")).ToHaveTextAsync("Unsaved changes");
        }
        await page.Locator("#entry-save").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Draft saved")).ToContainTextAsync("Version 15 of the English article.");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 15");
        await Expect(page.Locator("#entry-saved")).ToHaveTextAsync("Saved just now by Elena Marsh");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Spring release, edited");
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb" }).Locator("[aria-current=page]")).ToHaveTextAsync("Spring release, edited");
        await Expect(page.Locator("#entry-versions .fl-timeline__item").First).ToContainTextAsync("Elena Marsh saved v15");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Modified");

        // The menu of the split button, with the keyboard alone: Enter opens it, the arrows move in it.
        ILocator menu = page.GetByRole(AriaRole.Menu, new() { Name = "More publishing actions" });
        await page.OpenWithKeyAsync("#entry-publish__toggle");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Publish now" })).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Unpublish EN" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Unpublished EN")).ToContainTextAsync("is no longer live in English");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Unpublished");
        await Expect(page.Locator("#entry-locale-states [data-locale=en]")).ToHaveTextAsync("Unpublished");
        await Expect(menu).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            await keys.AssertFocusAsync("#entry-publish__toggle");
            // The toast takes the action back, and the entry is as it was.
            await Result(page, mode, "Unpublished EN").GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
            await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Modified");
        }

        // The action of the split button publishes what the form holds.
        string before = await page.Locator("#entry-version").InnerTextAsync();
        int version = int.Parse(before.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture) + 1;
        await page.Locator("#entry-publish__action").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Published EN")).ToContainTextAsync($"Version {version} of");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Published");
        await Expect(page.Locator("#entry-live-note")).ToHaveCountAsync(0);
        await Expect(page.Locator("#entry-versions .fl-timeline__item").First).ToContainTextAsync($"Elena Marsh published v{version}");
        await Expect(page.Locator("#entry-versions .fl-timeline__item").First).ToContainTextAsync("Live");

        // Enter in a field presses the first submit button of the form, which saves the draft.
        await page.Locator("#entry-hero-heading").FillAsync("Spring has come");
        await page.Locator("#entry-hero-heading").PressAsync("Enter");
        // A page that is not interactive answers each submission from the sample, so its version is always the one after 14.
        await Expect(Result(page, mode, "Draft saved")).ToContainTextAsync($"Version {(mode.IsInteractive() ? version + 1 : 15)} of the English article.");
        await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Spring has come");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Modified");
        // Only the last action can be taken back: the toast of the publication left when the draft was saved after it.
        await Expect(page.Locator(".fl-toast", new() { HasText = "Published EN" })).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData]
    public async Task SchedulePopoverSavesOrCancelsAndGivesFocusBackToItsButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator opener = page.Locator("#entry-schedule-open");
        ILocator popover = page.Locator("#entry-schedule");
        ILocator note = page.Locator("#entry-schedule-note");
        await Expect(note).ToContainTextAsync("No schedule for EN");
        await Expect(opener).ToHaveTextAsync("Schedule");

        // Cancel changes nothing, and focus is back on the button that opened the popover.
        await page.OpenWithKeyAsync("#entry-schedule-open");
        await Expect(popover).ToBeVisibleAsync();
        Assert.True(await Overlay.IsOpenAsync(popover));
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Schedule EN" })).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#entry-schedule-open");
        // The page beside a popover stays in use, and Tab goes into the panel next.
        await keys.TabAsync();
        Assert.True(await popover.EvaluateAsync<bool>("panel => panel.contains(document.activeElement)"), "Tab did not go from the button into the popover.");
        await page.Locator("#entry-schedule-at").FillAsync("2026-12-24T08:30");
        await page.Locator("#entry-schedule-cancel").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#entry-schedule-open");
        await Expect(note).ToContainTextAsync("No schedule for EN");

        // Saving sets the schedule of this locale.
        await keys.PressAsync("Enter");
        await Expect(popover).ToBeVisibleAsync();
        await page.HeardOpenAsync("#entry-schedule", mode);
        await popover.GetByRole(AriaRole.Radio, new() { Name = "Unpublish" }).CheckAsync();
        await page.Locator("#entry-schedule-at").FillAsync("2026-12-24T08:30");
        await page.Locator("#entry-schedule-save").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Scheduled EN")).ToContainTextAsync("Unpublishes 24 Dec, 08:30, Europe/Berlin.");
        await Expect(note).ToContainTextAsync("Unpublishes 24 Dec, 08:30 · EN");
        await Expect(opener).ToHaveTextAsync("Change the schedule");
        await Expect(popover).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            await keys.AssertFocusAsync("#entry-schedule-open");
        }

        // A time that has passed is refused: beside its field where the page is interactive, in the page that a native submission returns.
        await opener.ClickAsync();
        await page.Locator("#entry-schedule-at").FillAsync("2026-11-01T08:00");
        await page.Locator("#entry-schedule-save").ClickAsync();
        if (mode.IsInteractive())
        {
            await Expect(popover).ToBeVisibleAsync();
            await Expect(popover).ToContainTextAsync("Choose a time after 26 Nov 2026, 09:00.");
            await Expect(page.Locator("#entry-schedule-at")).ToHaveAttributeAsync("aria-invalid", "true");
            await page.Locator("#entry-schedule-cancel").ClickAsync();
        }
        else
        {
            await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "The schedule was not set" })).ToContainTextAsync("Choose a time after 26 Nov 2026, 09:00.");
        }

        // An article of the sample that has a schedule: removing it is an action of its own.
        Assert.True((await page.GotoAsync(Address(mode, "content-list/entry?id=release-notes-1-0")))?.Ok);
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        }
        await FormsPage.FocusSettledAsync(page, mode);
        await Expect(note).ToContainTextAsync("Publishes 1 Dec, 09:00 · EN");
        await page.Locator("#entry-unschedule").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Schedule removed for EN")).ToBeVisibleAsync();
        await Expect(note).ToContainTextAsync("No schedule for EN");
        await Expect(page.Locator("#entry-unschedule")).ToHaveCountAsync(0);
        if (mode.IsInteractive())
        {
            // The button that was pressed left with the schedule; the one that sets a schedule has focus.
            await keys.AssertFocusAsync("#entry-schedule-open");
        }
    }

    [Theory]
    [ModeData]
    public async Task MoveToTrashAsksFirstAndTheArticleComesBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Move this article to the trash?" });

        // The last item of the entry menu opens the dialog. Its first focus is the safe button.
        await page.OpenWithKeyAsync("#entry-more");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Entry actions" }).GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await Expect(page.Locator("#entry-trash-item")).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#entry-trash-cancel")).ToBeFocusedAsync();
        Assert.True(await Overlay.IsModalAsync(page.Locator("#entry-trash")));
        await Accessibility.AssertNoViolationsAsync(page);

        // Escape closes it and moves nothing. The item that opened it is hidden with its menu, so focus is on the button of that menu.
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#entry-more");
        await Expect(page.Locator("#entry-form")).ToBeVisibleAsync();

        // Focus reaches the first item a moment after the menu opens; a key sent before that is still the button's.
        await keys.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Entry actions" }).GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await Expect(page.Locator("#entry-trash-item")).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#entry-trash-cancel")).ToBeFocusedAsync();
        await page.HeardOpenAsync("#entry-trash", mode);
        await keys.TabAsync();
        await keys.AssertFocusAsync("#entry-trash-confirm");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#entry-trashed")).ToContainTextAsync("The article is in the trash");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("In the trash");
        await Expect(page.Locator("#entry-form")).ToHaveCountAsync(0);
        await Expect(dialog).ToHaveCountAsync(0);
        await ScreenChecks.AssertFrameAsync(page, mode, Title, "Articles");

        if (mode.IsInteractive())
        {
            // The dialog went with the form while it was open; the page is in use again, and focus is on the main region.
            Assert.False(await Overlay.IsInertAsync(page.Locator("#entry-restore")));
            await keys.AssertFocusAsync("#screen-main");
            await Result(page, mode, "Moved to the trash").GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
            await Expect(page.Locator("#entry-form")).ToBeVisibleAsync();
            await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Modified");

            // The button of the trash brings the article back too, and gives focus to its heading when it leaves.
            await page.Locator("#entry-more").ClickAsync();
            await page.Locator("#entry-trash-item").ClickAsync();
            await page.HeardOpenAsync("#entry-trash", mode);
            await page.Locator("#entry-trash-confirm").ClickAsync();
            await page.Locator("#entry-restore").FocusAsync();
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#entry-form")).ToBeVisibleAsync();
            await keys.AssertFocusAsync("#entry-heading");
        }
        else
        {
            await Expect(Result(page, mode, "Moved to the trash")).ToHaveCountAsync(0);
            await page.Locator("#entry-restore").ClickAsync();
            await Expect(page.Locator("#entry-form")).ToBeVisibleAsync();
            await Expect(page.Locator("#entry-title")).ToHaveValueAsync(Title);
        }
    }

    [Theory]
    [ModeData]
    public async Task InvalidDraftNamesItsFieldKeepsTheEditsAndANewEntryStartsAtVersionOne(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list/entry?new=page");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        await ScreenChecks.AssertFrameAsync(page, mode, "New page", "Articles");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Not saved yet");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 0");
        await Expect(page.Locator("#entry-more")).ToBeVisibleAsync();
        await Expect(page.Locator("#entry-trash-item")).ToHaveCountAsync(0);

        await page.Locator("#entry-body").FillAsync("Who we are.");
        await page.Locator("#entry-save").ClickAsync();
        ILocator alert = page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "The page was not saved" });
        await Expect(alert).ToContainTextAsync("Enter a title.");
        await Expect(page.Locator("#entry-title")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#entry-title")).ToHaveAccessibleDescriptionAsync(new Regex("Enter a title."));
        await Expect(page.Locator("#entry-body")).ToHaveValueAsync("Who we are.");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 0");
        await Expect(page.Locator("#entry-result-alert, .fl-toast")).ToHaveCountAsync(0);

        // The alert leads to the field with the keyboard.
        await page.Locator("#entry-go-to-error").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#entry-title")).ToBeFocusedAsync();
        if (RunSettings.Browser == "webkit" && mode == RenderMode.Static)
        {
            // The WebKit build focuses the field a link points to, but the keys typed next reach no field until focus leaves
            // it and comes back (an engine fault, kept on the list of #142). The interactive modes move focus with script.
            await page.Locator("#entry-title").EvaluateAsync("field => { field.blur(); field.focus(); }");
        }
        await keys.TypeAsync("About us");
        await keys.PressAsync("Enter");
        await Expect(Result(page, mode, "Draft saved")).ToContainTextAsync("Version 1 of the English page.");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 1");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Draft");
        await Expect(page.Locator("#entry-slug")).ToHaveValueAsync("about-us");
        await Expect(page.Locator("#entry-id")).ToHaveValueAsync("about-us");
        await Expect(page.Locator("#entry-body")).ToHaveValueAsync("Who we are.");
        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "was not saved" })).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("About us");
    }

    [Theory]
    [ModeData]
    public async Task LinksToTheGroupsOfFieldsMoveFocusToTheGroup(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 1280, Height = 500, ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator groups = page.GetByRole(AriaRole.Navigation, new() { Name = "Groups of fields" });
        await Expect(groups.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Content", "Sections, 3 blocks", "SEO"]);

        foreach ((string name, string card) in new[] { ("SEO", "#entry-seo"), ("Sections", "#entry-sections"), ("Content", "#entry-content") })
        {
            await groups.GetByRole(AriaRole.Link, new() { Name = name }).FocusAsync();
            await keys.PressAsync("Enter");
            await keys.AssertFocusAsync(card);
            // The band of the header stays in view, and the group it scrolled to starts under it.
            Assert.True(await page.EvaluateAsync<bool>("""
                () => document.activeElement.getBoundingClientRect().top >= document.querySelector('.fl-app-shell__band--sticky').getBoundingClientRect().bottom - 1
                """), $"{card} starts under the band of the page header.");
        }

        // The entry menu leads to the versions of the entry in the same way.
        await page.Locator("#entry-more").ClickAsync();
        await page.GetByRole(AriaRole.Menu, new() { Name = "Entry actions" }).GetByRole(AriaRole.Menuitem, new() { Name = "Version history" }).ClickAsync();
        await keys.AssertFocusAsync("#entry-versions");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveChoicesAndDiscardUseTheBoundModelAndEditsStayAcrossLocales(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();

        // One choice and several, searched with the keyboard.
        ILocator author = page.GetByRole(AriaRole.Combobox, new() { Name = "Author" });
        await Expect(author).ToHaveValueAsync("Jonas Weber");
        await author.FillAsync("mar");
        await Expect(page.Locator("#entry-author__list [role=option]")).ToHaveTextAsync([new Regex("^Elena Marsh"), new Regex("^Marta Okafor")]);
        await page.AssertActiveOptionAsync("#entry-author__list", "Elena Marsh");
        await keys.PressAsync("ArrowDown");
        await page.AssertActiveOptionAsync("#entry-author__list", "Marta Okafor");
        await keys.PressAsync("Enter");
        await Expect(author).ToHaveValueAsync("Marta Okafor");
        ILocator tags = page.GetByRole(AriaRole.Combobox, new() { Name = "Tags" });
        await tags.FocusAsync();
        await keys.TypeAsync("sched");
        await Expect(page.Locator("#entry-tags__list [role=option]")).ToHaveTextAsync(["Scheduling"]);
        await page.AssertActiveOptionAsync("#entry-tags__list", "Scheduling");
        await keys.PressAsync("Enter");
        await AssertTagsAsync(page, "releases", "product", "editor", "scheduling");
        await Expect(page.Locator("#entry-unsaved")).ToHaveTextAsync("Unsaved changes");

        // An edit stays with its locale while the tabs show another one.
        await page.Locator("#entry-locales").GetByRole(AriaRole.Link, new() { Name = "DE · German" }).ClickAsync();
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync("Was die Frühjahrsversion bringt");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await page.Locator("#entry-locales").GetByRole(AriaRole.Link, new() { Name = "EN · English" }).ClickAsync();
        await AssertTagsAsync(page, "releases", "product", "editor", "scheduling");
        await Expect(author).ToHaveValueAsync("Marta Okafor");

        // Discard puts the saved values back in the model, not only in the fields.
        await page.Locator("#entry-discard").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast", new() { HasText = "Changes discarded" })).ToBeVisibleAsync();
        // The form was drawn again around its saved values; the button that was pressed has focus again.
        await keys.AssertFocusAsync("#entry-discard");
        await Expect(author).ToHaveValueAsync("Jonas Weber");
        await AssertTagsAsync(page, "releases", "product", "editor");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await page.Locator("#entry-save").ClickAsync();
        await Expect(page.Locator(".fl-toast", new() { HasText = "Draft saved" })).ToBeVisibleAsync();
        await Expect(author).ToHaveValueAsync("Jonas Weber");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EditorWorksWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(Address(mode, "content-list/entry?theme=light")))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));

        // The choices are a select and checkboxes with the names and the values the combobox posts.
        await page.Locator("#entry-title").FillAsync("Posted title");
        await page.Locator("#entry-author").SelectOptionAsync("priya");
        await page.Locator("#entry-tags input[value=product]").UncheckAsync();
        await page.Locator("#entry-tags input[value=media]").CheckAsync();
        NameValueCollection posted = await PostAsync(page, "#entry-save");
        Assert.Equal(("save", "Posted title", "priya", "whats-new-spring-release"), (posted["do"], posted["Draft.Title"], posted["Draft.Author"], posted["Draft.Slug"]));
        Assert.Equal(["releases", "editor", "media"], posted.GetValues("Draft.Tags") ?? []);
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("Version 15 of the English article.");
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync("Posted title");
        await Expect(page.Locator("#entry-author")).ToHaveValueAsync("priya");
        await AssertTagsAsync(page, "releases", "editor", "media");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?theme=light"));

        // The reset of the browser puts back the values of the document in view.
        await page.Locator("#entry-title").FillAsync("Not kept");
        await page.Locator("#entry-discard").ClickAsync();
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync("Posted title");

        // The split button and its menu are submit buttons of the form; the menu opens as a native popover.
        posted = await PostAsync(page, "#entry-publish__action");
        Assert.Equal("publish", posted["do"]);
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Published");
        await page.Locator("#entry-publish__toggle").ClickAsync();
        posted = await PostAsync(page, "#entry-unpublish-item");
        Assert.Equal("unpublish", posted["do"]);
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("Unpublished EN");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Unpublished");

        // The popover of the schedule opens from its button, and its button posts the form with the two fields.
        await page.Locator("#entry-schedule-open").ClickAsync();
        await page.Locator("#entry-schedule-at").FillAsync("2026-12-24T08:30");
        posted = await PostAsync(page, "#entry-schedule-save");
        Assert.Equal(("schedule", "publish", "2026-12-24T08:30"), (posted["do"], posted["Draft.ScheduleAction"], posted["Draft.ScheduleAt"]?[..16]));
        await Expect(page.Locator("#entry-schedule-note")).ToContainTextAsync("Publishes 24 Dec, 08:30 · EN");

        // A locale and the way back are links.
        await page.Locator("#entry-locales").GetByRole(AriaRole.Link, new() { Name = "DE · German" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?theme=light&locale=de"));
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Published");

        // The dialog opens through its invoker command from the item of the menu, and only its own button posts.
        await page.Locator("#entry-more").ClickAsync();
        await page.Locator("#entry-trash-item").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
        await page.Locator("#entry-trash-cancel").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeHiddenAsync();
        await page.Locator("#entry-more").ClickAsync();
        await page.Locator("#entry-trash-item").ClickAsync();
        posted = await PostAsync(page, "#entry-trash-confirm");
        Assert.Equal("trash", posted["do"]);
        await Expect(page.Locator("#entry-trashed")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to Articles" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=light&locale=de"));
    }

    [Theory]
    [ModeData]
    public Task ScreenPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task At320TheSaveActionStaysInViewAndTheTargetsAndTheReflowHold(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new()
            {
                Width = 320, Height = 800, Theme = "dark", Direction = "rtl", Density = density,
            });
            IPage page = sample.Page;
            foreach (ForcedColors colors in new[] { ForcedColors.None, ForcedColors.Active })
            {
                await page.EmulateMediaAsync(new() { ForcedColors = colors });
                await Wcag.AssertTargetSizesAsync(page);
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await ScreenChecks.AssertMainDoesNotScrollSidewaysAsync(page);
            }
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });

            // The band of the header scrolls away at this width, so Save is in the bar at the foot of the window instead.
            await Expect(page.Locator("#entry-save")).ToBeHiddenAsync();
            foreach (string place in new[] { "#entry-title", "#entry-seo", "#entry-info" })
            {
                await page.Locator(place).ScrollIntoViewIfNeededAsync();
                await Expect(page.Locator("#entry-save-bar")).ToBeInViewportAsync(new() { Ratio = 1 });
            }
            await Expect(page.Locator("#entry-back")).Not.ToBeInViewportAsync();
            if (density == "compact")
            {
                await Accessibility.AssertNoViolationsAsync(page);
                // The note of the bar changes when the field is left, which is when the press on Save arrives: the bar keeps its height.
                double height = (await page.Locator(".fl-app-shell__bar").BoundingBoxAsync())!.Height;
                await page.Locator("#entry-hero-heading").FillAsync("Saved from the bar");
                await page.Locator("#entry-save-bar").ClickAsync();
                Assert.Equal(height, (await page.Locator(".fl-app-shell__bar").BoundingBoxAsync())!.Height);
                await Expect(Result(page, mode, "Draft saved")).ToContainTextAsync("Version 15 of the English article.");
                await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Saved from the bar");
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task WideWindowKeepsTheBandInViewAndNeitherWidthObscuresFocus(RenderMode mode)
    {
        await using (GalleryPage wide = await gallery.OpenAsync(mode, Path, new() { Width = 1280, Height = 400, ReducedMotion = true }))
        {
            IPage page = wide.Page;
            await FormsPage.FocusSettledAsync(page, mode);
            await Expect(page.Locator("#entry-save-bar")).ToBeHiddenAsync();
            await page.Locator("#entry-info").ScrollIntoViewIfNeededAsync();
            await Expect(page.Locator("#entry-save")).ToBeInViewportAsync();
            await Expect(page.Locator("#entry-publish__action")).ToBeInViewportAsync();
            await ScreenChecks.AssertFocusIsNeverObscuredAsync(page, maxStops: 220);
        }

        await using GalleryPage narrow = await gallery.OpenAsync(mode, Path, new() { Width = 320, Height = 500, ReducedMotion = true });
        await FormsPage.FocusSettledAsync(narrow.Page, mode);
        await ScreenChecks.AssertFocusIsNeverObscuredAsync(narrow.Page, maxStops: 220);
    }

    [Theory]
    [ModeData]
    public async Task OverlaysHaveTheirTransitionsAndNothingMovesWhenMotionIsReduced(RenderMode mode)
    {
        string[] overlays = ["#entry-publish__menu", "#entry-schedule", "#entry-trash"];

        // With motion allowed, each overlay opens and closes with the transition of its component.
        await using (GalleryPage moving = await gallery.OpenAsync(mode, Path))
        {
            await moving.Page.Locator("#entry-schedule-open").ClickAsync();
            await Expect(moving.Page.Locator("#entry-schedule")).ToBeVisibleAsync();
            foreach (string overlay in overlays)
            {
                Assert.True(await LongestTransitionAsync(moving.Page.Locator(overlay)) > 0, $"{overlay} has no transition.");
            }
        }

        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        foreach (string overlay in overlays)
        {
            Assert.Equal(0, await LongestTransitionAsync(page.Locator(overlay)));
        }

        await Expect(page.Locator("#entry-publish__toggle")).ToHaveAttributeAsync("aria-expanded", "false");
        // The router puts focus on the heading after the first interactive render; a key sent before that can lose its
        // focus to it, as in #182.
        await FormsPage.FocusSettledAsync(page, mode);
        await page.Locator("#entry-publish__toggle").FocusAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#entry-publish__menu")).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await Expect(page.Locator("#entry-publish__menu")).ToBeHiddenAsync();
        });
        await page.Locator("#entry-schedule-open").FocusAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#entry-schedule")).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await Expect(page.Locator("#entry-schedule")).ToBeHiddenAsync();
        });
        await page.Locator("#entry-more").ClickAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#entry-trash-item").ClickAsync();
            await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeHiddenAsync();
        });
    }

    // The longest transition of an element, in seconds. The duration tokens of the library are zero under reduced motion.
    private static Task<double> LongestTransitionAsync(ILocator overlay) => overlay.EvaluateAsync<double>(
        "el => Math.max(...getComputedStyle(el).transitionDuration.split(',').map(parseFloat))");

    // Where the page is interactive an action answers with a toast; where its form is posted, with the alert of the page.
    private static ILocator Result(IPage page, RenderMode mode, string title) => mode.IsInteractive()
        ? page.Locator(".fl-toast", new() { HasText = title }).Last
        : page.Locator("#entry-result-alert", new() { HasText = title });

    // The tags the form would send: the checked boxes of the static form, or the hidden fields of the combobox.
    private static async Task AssertTagsAsync(IPage page, params string[] expected)
    {
        ILocator fields = page.Locator("[name='Draft.Tags']:is([type=hidden], :checked)");
        await Expect(fields).ToHaveCountAsync(expected.Length);
        Assert.Equal(expected, await fields.EvaluateAllAsync<string[]>("fields => fields.map(field => field.value)"));
    }

    private string Address(RenderMode mode, string rest) => new Uri(gallery.BaseAddress, $"{mode.Segment()}/{rest}").AbsoluteUri;

    private static async Task<NameValueCollection> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/static/content-list/entry", StringComparison.Ordinal));
        Assert.True(response.Ok && response.Request.IsNavigationRequest, $"Expected a successful POST document, got HTTP {response.Status}.");
        var values = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("entry", values["_handler"]);
        Assert.False(string.IsNullOrWhiteSpace(values["__RequestVerificationToken"]));
        return values;
    }
}
