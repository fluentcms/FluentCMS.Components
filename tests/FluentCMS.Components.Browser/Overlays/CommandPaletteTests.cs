using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// FlCommandPalette on its gallery page. What it shares with the other overlays is proved in OverlayTests; these are
// its own: the shortcut, the keys of the search box, the results of a search, and the search form of static rendering.
public sealed class CommandPaletteTests(GalleryFixture gallery)
{
    private const string Palette = "#palette";
    private const string Opener = "#palette-open";
    private const string Input = "#palette-input";
    private const string Find = "#palette-find";
    private const string FindOpener = "#palette-find-open";

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample.Page;
    }

    // The browser reports a toggle a task later. A person is slower than a task, so a test waits until .NET has heard
    // the opening before it goes on.
    private static Task HeardAsync(ILocator dialog, int toggle) => Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", $"1:{toggle}");

    private static ILocator Options(ILocator dialog) => dialog.Locator("[role=option]");

    private static async Task AssertActiveAsync(ILocator dialog, string label)
    {
        ILocator active = dialog.Locator("[role=option][aria-selected=true]");
        await Expect(active).ToHaveCountAsync(1);
        await Expect(active.Locator(".fl-command-palette__text")).ToContainTextAsync(label);
        string id = await active.GetAttributeAsync("id") ?? "";
        await Expect(dialog.Locator("input")).ToHaveAttributeAsync("aria-activedescendant", id);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheShortcutOpensANamedModalAndTheKeyboardAloneSearchesChoosesAndGetsFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        await page.Locator(Opener).FocusAsync();
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(dialog).ToHaveRoleAsync(AriaRole.Dialog);
        await Expect(dialog).ToHaveAccessibleNameAsync("Command palette");
        await keys.AssertFocusAsync(Input);
        await Expect(page.Locator(Input)).ToHaveRoleAsync(AriaRole.Combobox);
        await Expect(page.Locator(Input)).ToHaveAccessibleNameAsync("Search or run a command");
        Assert.True(await Overlay.IsInertAsync(page.Locator(Opener)), "The page behind the palette takes focus.");
        // It opens with the first result active, in three groups with their names.
        await AssertActiveAsync(dialog, "Button");
        await Expect(dialog.GetByRole(AriaRole.Group)).ToHaveCountAsync(3);
        await Expect(dialog.GetByRole(AriaRole.Group, new() { Name = "Commands" }).GetByRole(AriaRole.Option)).ToHaveCountAsync(3);
        await HeardAsync(dialog, 1);

        // The arrows go around the ends and pass over the result that cannot run. Focus never leaves the box.
        await keys.PressAsync("ArrowUp");
        await Expect(Options(dialog).Last).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator(Input)).ToHaveAttributeAsync("aria-activedescendant", await Options(dialog).Last.GetAttributeAsync("id") ?? "");
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(dialog, "Button");
        foreach (string expected in new[] { "Dialog", "Articles", "Site settings", "Add a note", "Clear the notes" })
        {
            await keys.PressAsync("ArrowDown");
            await AssertActiveAsync(dialog, expected);
        }
        await keys.PressAsync("ArrowDown");
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(dialog.Locator("[role=option][aria-selected=true]").Locator("xpath=..")).ToHaveAccessibleNameAsync("Recent");
        await keys.AssertFocusAsync(Input);
        await Overlay.AssertTabStaysInsideAsync(page, Palette);
        await page.Locator(Input).FocusAsync();

        // Typing filters in .NET, and the first result of the new list is the active one.
        await keys.TypeAsync("note");
        await Expect(Options(dialog).Filter(new() { HasText = "Add a note" })).ToHaveCountAsync(1);
        await Expect(Options(dialog).Filter(new() { HasText = "Button" })).ToHaveCountAsync(0);
        await AssertActiveAsync(dialog, "Add a note");
        await Expect(page.Locator(Input)).ToHaveAttributeAsync("aria-expanded", "true");

        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#palette-ran")).ToHaveTextAsync("Add a note");
        await Expect(page.Locator("#palette-runs")).ToHaveTextAsync("1");
        await Expect(page.Locator("#palette-notes")).ToHaveTextAsync("1");
        await keys.AssertFocusAsync(Opener);
        Assert.False(await Overlay.IsInertAsync(page.Locator(Opener)), "The page stayed inert after the palette closed.");

        // It opens again empty, on its items. The shortcut closes it too, and so does Escape, and neither runs anything.
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator(Input)).ToHaveValueAsync("");
        await AssertActiveAsync(dialog, "Button");
        await HeardAsync(dialog, 2);
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Opener);
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(dialog, 4);
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Opener);
        await Expect(page.Locator("#palette-runs")).ToHaveTextAsync("1");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AResultWithAnAddressIsALinkThatTheKeyboardFollows(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { Theme = "dark" });
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        await keys.PressAsync("Control+k");
        await HeardAsync(dialog, 1);
        await keys.TypeAsync("dial");
        await AssertActiveAsync(dialog, "Dialog");
        ILocator option = dialog.Locator("[role=option][aria-selected=true]");
        Assert.Equal("A", await option.EvaluateAsync<string>("el => el.tagName"));
        // A link of the list is not a stop for Tab.
        await Expect(option).ToHaveAttributeAsync("tabindex", "-1");
        await keys.PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/dialog\\?theme=dark$"));
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Dialog");
        // The page it went to has no palette, and the shortcut finds none there.
        await Expect(page.Locator("dialog.fl-command-palette")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APointerRunsAResultFocusStaysInTheBoxAndAResultThatCannotRunDoesNothing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        await page.Locator(Opener).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(dialog, 1);
        await keys.AssertFocusAsync(Input);

        // A press on a part of the palette that is no result leaves focus where the keys need it.
        await dialog.Locator(".fl-command-palette__footer").ClickAsync();
        await dialog.Locator(".fl-command-palette__label").First.ClickAsync();
        await keys.AssertFocusAsync(Input);

        ILocator export = Options(dialog).Filter(new() { HasText = "Export the members" });
        await Expect(export).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(export).ToHaveAccessibleNameAsync("Export the members Needs the owner role");
        await export.ClickAsync(new() { Force = true });
        await keys.TypeAsync("export");
        await Expect(Options(dialog)).ToHaveCountAsync(1);
        // The one result cannot run, so none is active and Enter runs nothing.
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).ToHaveCountAsync(0);
        await Expect(page.Locator(Input)).Not.ToHaveAttributeAsync("aria-activedescendant", new Regex(".+"));
        await keys.PressAsync("Enter");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#palette-runs")).ToHaveTextAsync("0");

        await page.Locator(Input).FillAsync("");
        await Options(dialog).Filter(new() { HasText = "Add a note" }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#palette-notes")).ToHaveTextAsync("1");
        await Expect(page.Locator("#palette-runs")).ToHaveTextAsync("1");
        await keys.AssertFocusAsync(Opener);

        // A press on the backdrop closes it.
        await page.Locator(Opener).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await page.Mouse.ClickAsync(4, 4);
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Opener);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATextThatMatchesNothingIsSaidBackAndClearingItBringsTheItemsBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);
        ILocator status = dialog.GetByRole(AriaRole.Status);

        await keys.PressAsync("Control+k");
        await HeardAsync(dialog, 1);
        await Expect(status).ToBeHiddenAsync();
        await keys.TypeAsync("zzzz");
        await Expect(status).ToBeVisibleAsync();
        await Expect(status).ToContainTextAsync("Nothing matches “zzzz”");
        await Expect(status).ToContainTextAsync("Try the name of a page, an article or a command.");
        await Expect(dialog.GetByRole(AriaRole.Listbox, new() { IncludeHidden = true })).ToBeHiddenAsync();
        await Expect(page.Locator(Input)).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();

        for (int i = 0; i < 4; i++)
        {
            await keys.PressAsync("Backspace");
        }
        await Expect(status).ToBeHiddenAsync();
        await AssertActiveAsync(dialog, "Button");
        await Expect(page.Locator(Input)).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnAnswerToAnOlderTextNeverReplacesTheResultsOfTheLatestOne(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Find);
        ILocator list = dialog.GetByRole(AriaRole.Listbox, new() { IncludeHidden = true });
        ILocator log = page.Locator("#palette-find-log");

        await page.Locator(FindOpener).FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveAccessibleNameAsync("Search the articles");
        await HeardAsync(dialog, 1);
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("yes");
        await Expect(Options(dialog)).ToHaveCountAsync(4);

        // The searching state lasts half a second here, which a loaded machine can miss: CommandPaletteAccessibilityTests
        // holds it for a second and a half and looks at it there.
        await keys.TypeAsync("pr");
        await Expect(list).ToHaveAttributeAsync("data-fl-query", "pr");
        string[] latest = [.. await Options(dialog).Locator(".fl-command-palette__text").AllInnerTextsAsync()];
        Assert.NotEmpty(latest);
        Assert.All(latest, title => Assert.Contains("pr", title, StringComparison.OrdinalIgnoreCase));
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).ToHaveCountAsync(1);
        string active = await dialog.Locator("[role=option][aria-selected=true]").GetAttributeAsync("id") ?? "";

        // The slow answer to "p" arrives after the answer to "pr", and the list keeps the latter.
        await Expect(log).ToHaveTextAsync("pr, p", new() { Timeout = 10000 });
        Assert.Equal(latest, await Options(dialog).Locator(".fl-command-palette__text").AllInnerTextsAsync());
        await Expect(list).ToHaveAttributeAsync("data-fl-query", "pr");
        await Expect(page.Locator("#palette-find-input")).ToHaveValueAsync("pr");
        await Expect(page.Locator("#palette-find-input")).ToHaveAttributeAsync("aria-activedescendant", active);

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("no");
        await keys.AssertFocusAsync(FindOpener);
        // This palette has no shortcut, and the one that has is the only one that opens.
        await keys.PressAsync("Control+k");
        await Expect(page.Locator(Palette)).ToBeVisibleAsync();
        await Expect(dialog).ToBeHiddenAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AKeyOrAPressBeforeTheListAnswersTheTextRunsNoResultOfTheOlderText(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Find);
        ILocator list = dialog.GetByRole(AriaRole.Listbox, new() { IncludeHidden = true });
        ILocator log = page.Locator("#palette-find-log");
        ILocator ran = page.Locator("#palette-find-ran");
        string address = page.Url;

        await page.Locator(FindOpener).FocusAsync();
        await keys.PressAsync("Enter");
        await HeardAsync(dialog, 1);
        await Expect(Options(dialog)).ToHaveCountAsync(4);
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).ToHaveCountAsync(1);

        // Arrow Up and Enter on the suggestions would follow the last of them.
        await keys.TypeBeforeTheAnswerAsync("pr", ["ArrowUp", "Enter"]);
        await Expect(log).ToHaveTextAsync("pr");
        await Expect(list).ToHaveAttributeAsync("data-fl-query", "pr");
        await Expect(ran).ToHaveTextAsync("(none)");
        await Expect(page).ToHaveURLAsync(address);
        await Expect(dialog).ToBeVisibleAsync();
        // The arrow key moves once the list answers: up from no result is the last one.
        Assert.True(await Options(dialog).CountAsync() > 1);
        ILocator last = Options(dialog).Last;
        await Expect(last).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator("#palette-find-input")).ToHaveAttributeAsync("aria-activedescendant", (await last.GetAttributeAsync("id"))!);

        string stale = (await Options(dialog).First.GetAttributeAsync("id"))!;
        await keys.TypeBeforeTheAnswerAsync("web", [], stale);
        await Expect(log).ToHaveTextAsync("pr, web");
        await Expect(list).ToHaveAttributeAsync("data-fl-query", "web");
        await Expect(ran).ToHaveTextAsync("(none)");
        await Expect(page).ToHaveURLAsync(address);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("yes");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheModelOpensThePaletteAndFocusGoesBackToTheControlThatHadIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Find);

        await page.Locator("#palette-find-model").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync("#palette-find-input");
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("yes");
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).ToHaveCountAsync(1);

        // No invoker opened it, so the opener is the control that had focus.
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("no");
        await keys.AssertFocusAsync("#palette-find-model");

        // The model opens it again, and a result that is chosen closes it through the model before it goes to its page.
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#palette-find-state")).ToHaveTextAsync("yes");
        await Expect(dialog.Locator("[role=option][aria-selected=true]")).ToHaveCountAsync(1);
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex("/content-list[?]q="));
    }

    // One listener on the document serves every page. A second one would open the palette and close it at once.
    [Theory]
    [ModeData]
    public async Task TheShortcutIsHeardOnceAfterNavigatingAwayAndBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator nav = page.Locator("nav.gallery-nav");
        // A mark on the document: it is gone if a navigation loads a new one, and the listeners with it.
        await page.EvaluateAsync("() => { window.sameDocument = true; }");

        for (int round = 0; round < 2; round++)
        {
            await nav.GetByRole(AriaRole.Link, new() { Name = "Dialog", Exact = true }).ClickAsync();
            await Expect(page.Locator("main h1")).ToHaveTextAsync("Dialog");
            // No palette here: the key is the browser's.
            await keys.PressAsync("Control+k");
            await Expect(page.Locator("dialog[open]")).ToHaveCountAsync(0);
            await nav.GetByRole(AriaRole.Link, new() { Name = "Command palette", Exact = true }).ClickAsync();
            await Expect(page.Locator("main h1")).ToHaveTextAsync("Command palette");
        }
        // The document was never replaced, so the listeners of the first page are still there.
        Assert.True(await page.EvaluateAsync<bool>("() => window.sameDocument === true"), "A navigation loaded a new document.");
        await FormsPage.FocusSettledAsync(page, mode);

        ILocator dialog = page.Locator(Palette);
        await dialog.EvaluateAsync("el => { window.paletteToggles = []; el.addEventListener('toggle', event => window.paletteToggles.push(event.newState)); }");
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.Equal(["open"], await page.EvaluateAsync<string[]>("() => window.paletteToggles"));
        await keys.AssertFocusAsync(Input);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutAnInteractiveModeThePaletteIsASearchFormThatReachesThePageOfResults(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { Theme = "dark", Direction = "rtl" });
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        await page.Locator(Opener).FocusAsync();
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(dialog).ToHaveAccessibleNameAsync("Command palette");
        await keys.AssertFocusAsync(Input);
        await Expect(dialog.GetByRole(AriaRole.Search)).ToHaveCountAsync(1);
        await Expect(dialog.Locator("[role=listbox], [role=option]")).ToHaveCountAsync(0);
        await Expect(dialog.Locator(".fl-command-palette__footer")).ToContainTextAsync("to search");

        // Escape and the shortcut close it, and focus goes back, as in any mode.
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Opener);
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();

        await keys.TypeAsync("webhooks");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex("/static/search\\?"));
        Assert.Contains("q=webhooks", page.Url, StringComparison.Ordinal);
        Assert.Contains("theme=dark", page.Url, StringComparison.Ordinal);
        Assert.Contains("dir=rtl", page.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#search-summary")).ToHaveTextAsync(new Regex("^\\d+ results for “webhooks”$"));
        ILocator results = page.Locator("#search-articles .gallery-results a");
        Assert.True(await results.CountAsync() > 0);
        Assert.All(await results.AllInnerTextsAsync(), title => Assert.Contains("webhooks", title, StringComparison.OrdinalIgnoreCase));
        await Expect(page.Locator("#search-input")).ToHaveValueAsync("webhooks");

        // Each result is a link to a real page: an article opens in the entry editor.
        string title = await results.First.InnerTextAsync();
        await results.First.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/static/content-list/entry[?]"));
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync(title);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAtAllTheButtonOpensTheFormAndTheSearchOfAHeaderReachesTheSameResults(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/command-palette?density=compact");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);

        // The invoker and the form are the browser's.
        await page.Locator(Opener).ClickAsync();
        ILocator dialog = page.Locator(Palette);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator(Input)).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("settings");
        IResponse found = await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Enter"),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(found.Ok);
        Assert.Contains("/static/search?", found.Url, StringComparison.Ordinal);
        Assert.Contains("q=settings", found.Url, StringComparison.Ordinal);
        Assert.Contains("density=compact", found.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#search-places").GetByRole(AriaRole.Link, new() { Name = "Site settings" })).ToBeVisibleAsync();

        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await page.Locator("#palette-header-input").FillAsync("zzzz");
        IResponse none = await page.RunAndWaitForResponseAsync(() => page.Locator("#palette-header-submit").ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(none.Ok);
        Assert.Contains("q=zzzz", none.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#search-empty")).ToContainTextAsync("Nothing matches “zzzz”");
        await Expect(page.Locator("#search-count")).ToHaveTextAsync("0 results");

        // The page of results searches again by itself, and asks for a text when it has none.
        await page.Locator("#search-input").FillAsync("");
        await page.Locator("#search-submit").ClickAsync();
        await Expect(page.Locator("#search-prompt")).ToBeVisibleAsync();
    }
}
