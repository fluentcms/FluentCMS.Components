using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The split button on its page: two buttons with two names, and neither does the work of the other.
public sealed class SplitButtonTests(GalleryFixture gallery)
{
    private const string Action = "#split-save__action";
    private const string Toggle = "#split-save__toggle";
    private const string Menu = "#split-save__menu";
    private const string Result = "#split-result";

    private static async Task<IPage> OpenAsync(GalleryPage sample)
    {
        await Expect(sample.Page.Locator(Toggle)).ToHaveAttributeAsync("aria-expanded", "false");
        return sample.Page;
    }

    [Theory]
    [ModeData]
    public async Task WithTheKeyboardAloneTheActionRunsAndTheSeparatelyNamedToggleOpensTheMenu(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator(Menu);
        ILocator result = page.Locator(Result);
        bool interactive = mode != RenderMode.Static;

        await keys.StartAtTopAsync();
        await keys.TabToAsync(Action);
        await keys.AssertFocusNameAsync("Save");
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Save", Exact = true }).First.Locator("> button")).ToHaveCountAsync(2);

        // The action never opens the menu, by any key that opens one.
        foreach (string key in new[] { "Enter", "Space", "ArrowDown" })
        {
            await keys.PressAsync(key);
            await Overlay.SettledAsync(page);
            await Expect(menu).ToBeHiddenAsync();
            await keys.AssertFocusAsync(Action);
        }
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 2 · Projects made: 0 · Menu action: none" : "Saved: 0 · Projects made: 0 · Menu action: none");
        await Expect(page.Locator(Toggle)).ToHaveAttributeAsync("aria-expanded", "false");

        // The toggle is the next stop, has its own name, and never runs the action.
        await keys.TabAsync();
        await keys.AssertFocusAsync(Toggle);
        await keys.AssertFocusNameAsync("More ways to save");
        await Expect(page.Locator(Toggle)).ToHaveAttributeAsync("aria-haspopup", "menu");
        foreach (string key in new[] { "Enter", "Space", "ArrowDown" })
        {
            await keys.PressAsync(key);
            await Expect(menu).ToBeVisibleAsync();
            await Expect(page.Locator(Toggle)).ToHaveAttributeAsync("aria-expanded", "true");
            await keys.AssertFocusAsync("#split-save-close");
            await keys.PressAsync("Escape");
            await Expect(menu).ToBeHiddenAsync();
            await Expect(page.Locator(Toggle)).ToHaveAttributeAsync("aria-expanded", "false");
            await keys.AssertFocusAsync(Toggle);
        }
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 2 · Projects made: 0 · Menu action: none" : "Saved: 0 · Projects made: 0 · Menu action: none");

        // A choice in the menu closes it, gives focus back to the toggle, and is not the action.
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#split-save-close");
        await Expect(menu).ToHaveAccessibleNameAsync("More ways to save");
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#split-save-copy");
        await keys.PressAsync("Enter");
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Toggle);
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 2 · Projects made: 0 · Menu action: Save as a copy" : "Saved: 0 · Projects made: 0 · Menu action: none");

        // Tab leaves the menu for what follows the whole button.
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#split-save-close");
        await keys.TabAsync();
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#split-save-icon__action");
    }

    [Theory]
    [ModeData]
    public async Task APressOnOneHalfLeavesTheOtherAloneAndTheToggleStaysPressedWhileTheMenuIsOpen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator("#split-new__menu");
        ILocator toggle = page.Locator("#split-new__toggle");
        ILocator result = page.Locator(Result);
        bool interactive = mode != RenderMode.Static;

        await page.Locator("#split-new__action").ClickAsync();
        await Overlay.SettledAsync(page);
        await Expect(menu).ToBeHiddenAsync();
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 0 · Projects made: 1 · Menu action: none" : "Saved: 0 · Projects made: 0 · Menu action: none");

        // A button paints its states as a layer over its fill; the open toggle keeps the pressed layer.
        string rest = await toggle.EvaluateAsync<string>("el => getComputedStyle(el).backgroundImage");
        await toggle.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Mouse.MoveAsync(2, 2);
        await Expect(toggle).Not.ToHaveCSSAsync("background-image", rest);
        await keys.AssertFocusAsync("#split-new-template");
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 0 · Projects made: 1 · Menu action: none" : "Saved: 0 · Projects made: 0 · Menu action: none");

        // A press outside, on no control: the heading is above the buttons, where no menu lies.
        await page.Locator("#variants > h2").ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await Expect(toggle).ToHaveCSSAsync("background-image", rest);
        await keys.AssertFocusAsync("#split-new__toggle");

        await toggle.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await page.Locator("#split-new-folder").ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#split-new__toggle");
        await Expect(result).ToHaveTextAsync(interactive ? "Saved: 0 · Projects made: 1 · Menu action: Folder" : "Saved: 0 · Projects made: 0 · Menu action: none");

        // The toggle of another split button closes this menu and opens its own.
        await toggle.ClickAsync();
        await Expect(menu).ToBeVisibleAsync();
        await page.Locator(Toggle).ClickAsync();
        await Expect(menu).ToBeHiddenAsync();
        await Expect(page.Locator(Menu)).ToBeVisibleAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.Locator(Toggle)).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync(Toggle);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ABusyActionKeepsFocusAndTheToggleTellsItsStateAgainWhenTheWorkEnds(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator action = page.Locator("#split-publish__action");
        ILocator toggle = page.Locator("#split-publish__toggle");

        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
        await action.FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(action).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(toggle).ToBeDisabledAsync();
        await keys.AssertFocusAsync("#split-publish__action");
        await Expect(action).ToHaveAccessibleNameAsync("Publish");

        // The toggle is an invoker again when the work ends, and says that its menu is closed before it is ever opened.
        await page.Locator("#split-publish-finish").ClickAsync();
        await Expect(action).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(toggle).ToHaveJSPropertyAsync("disabled", false);
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
        await toggle.FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#split-publish__menu")).ToBeVisibleAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.AssertFocusAsync("#split-publish-later");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task DisabledAndBusyLeaveNothingToOpenAndTheBusyActionKeepsItsWidth(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button");
        IPage page = await OpenAsync(sample);
        ILocator rows = page.Locator("#split-button-states tbody tr");
        await Expect(rows).ToHaveCountAsync(2);
        for (int row = 0; row < 2; row++)
        {
            ILocator disabled = rows.Nth(row).Locator("td").Nth(4);
            await Expect(disabled.Locator("button:disabled")).ToHaveCountAsync(2);
            ILocator busy = rows.Nth(row).Locator("td").Nth(5);
            ILocator action = busy.Locator(".fl-split-button__action");
            await Expect(action).ToHaveAttributeAsync("aria-busy", "true");
            await Expect(action).ToHaveJSPropertyAsync("disabled", false);
            await Expect(busy.Locator(".fl-split-button__toggle")).ToBeDisabledAsync();
            await Expect(busy.Locator(".fl-split-button__toggle")).Not.ToHaveAttributeAsync("popovertarget", new System.Text.RegularExpressions.Regex(".*"));
            // The spinner lies over the words, so the busy action is as wide as the one at rest.
            double rest = (await rows.Nth(row).Locator("td").Nth(0).Locator(".fl-split-button").BoundingBoxAsync())!.Width;
            double waiting = (await busy.Locator(".fl-split-button").BoundingBoxAsync())!.Width;
            Assert.Equal(rest, waiting, 0.5);
        }
    }

    // With JavaScript off: the action is a link or posts its form, the toggle opens the menu, and the items do the same.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutJavaScriptTheActionAndTheItemsFollowLinksAndPostTheirForm(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/split-button?density=compact");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator posted = page.Locator("#split-posted");
        ILocator menu = page.Locator("#split-post__menu");

        await page.Locator("#split-link__toggle").ClickAsync();
        await Expect(page.Locator("#split-link__menu")).ToBeVisibleAsync();
        await page.Locator("#split-link-overlays").ClickAsync();
        await Expect(page.Locator("h1")).ToHaveTextAsync("Overlays");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("#split-link__menu")).ToBeHiddenAsync();
        await page.Locator("a#split-link__action").ClickAsync();
        await Expect(page.Locator("h1")).ToHaveTextAsync("Menu");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);

        IResponse save = await page.RunAndWaitForResponseAsync(() => page.Locator("#split-post__action").ClickAsync(),
            answer => answer.Request.IsNavigationRequest && answer.Request.Method == "POST");
        Assert.True(save.Ok);
        Assert.Contains("do=save", save.Request.PostData ?? "", StringComparison.Ordinal);
        Assert.DoesNotContain("do=save-", save.Request.PostData ?? "", StringComparison.Ordinal);
        await Expect(posted).ToHaveTextAsync("Posted: save");
        await Expect(menu).ToBeHiddenAsync();

        // The toggle posts nothing: it opens the menu, and an item of the menu posts its own value.
        await page.Locator("#split-post__toggle").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(menu).ToBeVisibleAsync();
        await Expect(posted).ToHaveTextAsync("Posted: save");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("#split-post-close")).ToBeFocusedAsync();
        IResponse close = await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Enter"),
            answer => answer.Request.IsNavigationRequest && answer.Request.Method == "POST");
        Assert.Contains("do=save-and-close", close.Request.PostData ?? "", StringComparison.Ordinal);
        await Expect(posted).ToHaveTextAsync("Posted: save-and-close");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
    }

    // With the script the same form still posts: the close of the menu does not stand in the way of the submit.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeTheSubmitActionAndASubmitItemPostWithTheScriptRunning(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator posted = page.Locator("#split-posted");

        await page.Locator("#split-post__action").FocusAsync();
        IResponse save = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), answer => answer.Request.Method == "POST");
        Assert.True(save.Ok);
        await Expect(posted).ToHaveTextAsync("Posted: save");

        await Expect(page.Locator("#split-post__toggle")).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Locator("#split-post__toggle").FocusAsync();
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusAsync("#split-post-close");
        await Expect(posted).ToHaveTextAsync("Posted: save");
        await keys.PressAsync("End");
        await keys.AssertFocusAsync("#split-post-copy");
        IResponse copy = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), answer => answer.Request.Method == "POST");
        Assert.Contains("do=save-as-copy", copy.Request.PostData ?? "", StringComparison.Ordinal);
        await Expect(posted).ToHaveTextAsync("Posted: save-as-copy");
    }
}
