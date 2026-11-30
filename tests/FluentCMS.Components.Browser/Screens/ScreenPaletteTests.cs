using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// The command palette and the search of the frame, on the four reference screens. The component itself is proved on
// its gallery page (Overlays/CommandPaletteTests); these are the screens: one shortcut everywhere, results that open
// the editor, a command of the frame and one of a screen, and the page of results where nothing runs in the browser.
public sealed class ScreenPaletteTests(GalleryFixture gallery)
{
    private const string Palette = "#screen-palette";
    private const string Input = "#screen-palette-input";

    private static readonly (string Path, string Heading)[] Screens =
    [
        ("dashboard", "Good morning, Elena"),
        ("content-list", "Articles"),
        ("settings", "Site settings"),
        ("content-list/entry?id=whats-new-spring-release", "What's new in the spring release"),
    ];

    private static async Task ReadyAsync(IPage page, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(page);
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true");
        }
    }

    private static async Task AssertActiveAsync(IPage page, string label)
    {
        ILocator active = page.Locator($"{Palette} [role=option][aria-selected=true]");
        await Expect(active).ToHaveCountAsync(1);
        await Expect(active.Locator(".fl-command-palette__text")).ToContainTextAsync(label);
    }

    [Theory]
    [ModeData]
    public async Task OneShortcutOpensTheNamedPaletteOnEachOfTheFourScreensAndEscapeGivesFocusBack(RenderMode mode)
    {
        foreach ((string path, string heading) in Screens)
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path);
            IPage page = sample.Page;
            await ReadyAsync(page, mode);
            KeyboardDriver keys = page.Keys();
            ILocator dialog = page.Locator(Palette);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading);
            // The search of the header names the shortcut, and is a form that goes to the page of results.
            await Expect(page.Locator("#screen-search-input")).ToHaveAttributeAsync("aria-keyshortcuts", "Control+K");
            await Expect(page.Locator("#screen-search")).ToHaveAttributeAsync("action", "search");

            await page.Locator("#screen-user").FocusAsync();
            await keys.PressAsync("Control+k");
            await Expect(dialog).ToBeVisibleAsync();
            Assert.True(await Overlay.IsModalAsync(dialog));
            await Expect(dialog).ToHaveAccessibleNameAsync("Command palette");
            await keys.AssertFocusAsync(Input);
            Assert.True(await Overlay.IsInertAsync(page.Locator("#screen-user")), $"{path}: the screen behind the palette takes focus.");
            if (mode.IsInteractive())
            {
                await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
                // The commands of the screen come first where it has any; the frame's follow on every screen.
                await AssertActiveAsync(page, path.StartsWith("content-list/entry", StringComparison.Ordinal) ? "Save draft" : "Dashboard");
                await Expect(dialog.GetByRole(AriaRole.Group, new() { Name = "Go to" }).GetByRole(AriaRole.Option)).ToHaveTextAsync(
                    [new Regex("^Dashboard"), new Regex("^Articles"), new Regex("^Site settings"), new Regex("^All components")]);
                ILocator import = dialog.GetByRole(AriaRole.Option, new() { Name = "Import entries" });
                await Expect(import).ToHaveAttributeAsync("aria-disabled", "true");
                await Expect(import).ToHaveAccessibleNameAsync("Import entries Needs a store, which this sample has not");
            }
            else
            {
                await Expect(dialog.GetByRole(AriaRole.Search)).ToHaveCountAsync(1);
                await Expect(dialog.Locator("[role=option]")).ToHaveCountAsync(0);
            }

            await keys.PressAsync("Escape");
            await Expect(dialog).ToBeHiddenAsync();
            await keys.AssertFocusAsync("#screen-user");
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ASearchInThePaletteFindsAnArticleAndOpensItInTheEditorOnTheNextScreenTheShortcutStillWorks(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard", new() { Theme = "dark" });
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        await keys.PressAsync("Control+k");
        await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await keys.TypeAsync("webh");
        await AssertActiveAsync(page, "Getting started with webhooks");
        await Expect(dialog.GetByRole(AriaRole.Group, new() { Name = "Articles" }).GetByRole(AriaRole.Option)).ToHaveCountAsync(6);
        // The last result leads to the page of results, for what the palette does not list.
        ILocator all = dialog.GetByRole(AriaRole.Group, new() { Name = "Search" }).GetByRole(AriaRole.Option);
        await Expect(all).ToHaveTextAsync(new Regex("^Search everything for “webh”\\s*7 articles$"));
        await keys.PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/content-list/entry[?]theme=dark&id=getting-started-with-webhooks$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Getting started with webhooks");
        await Expect(page.Locator("#screen")).ToHaveAttributeAsync("data-interactive", "true");
        await Expect(dialog).ToBeHiddenAsync();

        // The page changed and the document stayed: one press still opens the palette, and it stays open.
        await dialog.EvaluateAsync("el => { window.paletteToggles = []; el.addEventListener('toggle', event => window.paletteToggles.push(event.newState)); }");
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.Equal(["open"], await page.EvaluateAsync<string[]>("() => window.paletteToggles"));
        await AssertActiveAsync(page, "Save draft");

        await keys.TypeAsync("webh");
        await AssertActiveAsync(page, "Getting started with webhooks");
        await keys.PressAsync("ArrowUp");
        await AssertActiveAsync(page, "Search everything for");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/search[?]theme=dark&q=webh$"));
        await Expect(page.Locator("#search-summary")).ToHaveTextAsync("7 results for “webh”");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ACommandOfTheScreenAndACommandOfTheFrameRunFromThePalette(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "content-list/entry?id=whats-new-spring-release");
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Palette);

        // Save draft, by name: the handler of the Save button of the screen runs, and answers as it does there.
        await page.Locator("#entry-title").FillAsync("What's new this spring");
        // A field tells .NET when it is left; the palette is then opened from it again.
        await page.Locator("#entry-title").BlurAsync();
        await Expect(page.Locator("#entry-unsaved")).ToBeVisibleAsync();
        await page.Locator("#entry-title").FocusAsync();
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await keys.TypeAsync("save");
        await AssertActiveAsync(page, "Save draft");
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(".fl-toast", new() { HasText = "Draft saved" })).ToContainTextAsync("Version 15 of the English article.");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 15");
        // Focus is back on the field it was in when the palette opened.
        await keys.AssertFocusAsync("#entry-title");

        // A result that cannot run does nothing, by key or by pointer.
        await keys.PressAsync("Control+k");
        await Expect(dialog).ToBeVisibleAsync();
        await keys.TypeAsync("import");
        await Expect(dialog.GetByRole(AriaRole.Option, new() { Name = "Import entries" })).ToHaveAttributeAsync("aria-disabled", "true");
        // The arrows pass over it: the one result that can run stays the active one.
        await AssertActiveAsync(page, "Search everything for");
        await keys.PressAsync("ArrowUp");
        await AssertActiveAsync(page, "Search everything for");
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Import entries" }).ClickAsync(new() { Force = true });
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/content-list/entry[?]id=whats-new-spring-release$"));
        await page.Locator(Input).FillAsync("");

        // The sidebar, which is a command of the frame: the address takes it, as the button of the sidebar does.
        await keys.TypeAsync("sidebar");
        await AssertActiveAsync(page, "Collapse the sidebar");
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page).ToHaveURLAsync(new Regex("rail=1"));
        await Expect(page.Locator("#screen")).ToContainClassAsync("fl-app-shell--collapsed");
        await keys.PressAsync("Control+k");
        await Expect(dialog.GetByRole(AriaRole.Option, new() { Name = "Expand the sidebar" })).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WhereNothingRunsTheSearchOfEveryScreenAndThePaletteReachThePageOfResults(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 1360, Height = 900 } });
        IPage page = await context.NewPageAsync();
        foreach ((string path, string _) in Screens)
        {
            string address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{path}{(path.Contains('?', StringComparison.Ordinal) ? "&" : "?")}density=compact&locale=fr").AbsoluteUri;
            Assert.True((await page.GotoAsync(address))?.Ok);
            await page.Locator("#screen-search-input").FillAsync("webhooks");
            IResponse found = await page.RunAndWaitForResponseAsync(() => page.Locator("#screen-search-input").PressAsync("Enter"),
                response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
            Assert.True(found.Ok);
            // The frame is kept, and what belongs to the screen that was left is not carried along.
            Assert.EndsWith("/static/search?density=compact&locale=fr&q=webhooks", found.Url, StringComparison.Ordinal);
            await Expect(page.Locator("#search-summary")).ToHaveTextAsync("7 results for “webhooks”");
        }

        // A result is a link to the entry, in the editor.
        await page.Locator("#search-articles .gallery-results a").First.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/static/content-list/entry[?]density=compact&locale=fr&id=getting-started-with-webhooks$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Getting started with webhooks");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task OnAStaticScreenThePaletteIsASearchFormThatGoesToTheSameResults(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings", new() { Direction = "rtl" });
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        KeyboardDriver keys = page.Keys();

        await keys.PressAsync("Control+k");
        await Expect(page.Locator(Palette)).ToBeVisibleAsync();
        await keys.AssertFocusAsync(Input);
        await keys.TypeAsync("settings");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex("/static/search[?]q=settings&dir=rtl$"));
        await Expect(page.Locator("#search-places").GetByRole(AriaRole.Link, new() { Name = "Site settings" })).ToBeVisibleAsync();
        // The page of results is drawn in the frame of the screens, with the search it came from in its header.
        await Expect(page.Locator("#screen.fl-app-shell")).ToHaveAttributeAsync("data-render-mode", mode.Segment());
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Search");
        await Expect(page.Locator("#screen-search-input")).ToHaveValueAsync("settings");
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task At320TheSearchIsInItsPopoverThePaletteFitsAndNothingScrollsSideways(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard", new() { Width = 320, Height = 640, ReducedMotion = true });
        IPage page = sample.Page;
        await ReadyAsync(page, mode);
        KeyboardDriver keys = page.Keys();

        await keys.PressAsync("Control+k");
        ILocator dialog = page.Locator(Palette);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveCSSAsync("opacity", "1");
        await Wcag.AssertNoHorizontalScrollAsync(page);
        var box = await dialog.BoundingBoxAsync() ?? throw new InvalidOperationException("The palette has no box.");
        Assert.Equal(16, box.X, 1.0);
        Assert.Equal(288, box.Width, 1.0);
        await Accessibility.AssertNoViolationsAsync(page);
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();

        // Below 80rem the search of the header is a button with a popover, and its form goes to the page of results too.
        await page.OpenWithKeyAsync("#screen-search-open");
        await Expect(page.Locator("#screen-search-narrow-input")).ToBeFocusedAsync();
        await keys.TypeAsync("spring");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Regex($"/{mode.Segment()}/search[?]q=spring$"));
        await Expect(page.Locator("#search-summary")).ToHaveTextAsync("1 result for “spring”");
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await ScreenChecks.AssertMainDoesNotScrollSidewaysAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
    }

    [Theory]
    [ModeData(Pages = ["dashboard"])]
    public async Task TheOpenPaletteOfAScreenPassesAxeInEachLook(RenderMode mode, string path)
    {
        foreach ((string _, GalleryOptions options) in Accessibility.Looks(mode, path))
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, options with { ReducedMotion = true });
            IPage page = sample.Page;
            await ReadyAsync(page, mode);
            await page.Keyboard.PressAsync("Control+k");
            await Expect(page.Locator(Palette)).ToBeVisibleAsync();
            await Expect(page.Locator(Palette)).ToHaveCSSAsync("opacity", "1");
            if (mode.IsInteractive())
            {
                await Expect(page.Locator($"{Palette} [role=option][aria-selected=true]")).ToHaveCountAsync(1);
            }
            await Accessibility.AssertNoViolationsAsync(page);
        }
    }
}
