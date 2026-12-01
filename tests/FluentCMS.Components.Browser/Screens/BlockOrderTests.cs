using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// The order of the blocks of an entry: a sortable list whose items each hold a disclosure. The order is a value of the
// draft, so it is read from what the draft says (the line under the list, the unsaved mark, the fields a post sends),
// and not from the order of the elements alone.
public sealed class BlockOrderTests(GalleryFixture gallery)
{
    private const string Path = "content-list/entry?id=whats-new-spring-release";
    private const string Blocks = "#entry-blocks";

    private static ILocator Handle(IPage page, string block) => page.Locator(Blocks).GetByRole(AriaRole.Button, new() { Name = $"Reorder {block}", Exact = true });

    private static ILocator Move(IPage page, string block, string direction) =>
        page.Locator(Blocks).GetByRole(AriaRole.Button, new() { Name = $"Move {block} {direction}", Exact = true });

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeyboardMovesABlockTheDraftTakesTheOrderAndSaveKeepsItAcrossTheLocales(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        KeyboardDriver keys = page.Keys();
        ILocator order = page.Locator("#entry-block-order");
        ILocator hero = page.Locator("#entry-block-hero");

        await Expect(page.Locator(Blocks)).ToHaveAccessibleNameAsync("Blocks, in their order");
        await Expect(order).ToHaveTextAsync("Hero, Quote, Gallery");
        await Expect(Move(page, "Hero", "up")).ToBeDisabledAsync();
        await Expect(Move(page, "Gallery", "down")).ToBeDisabledAsync();
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);

        // What is typed in a block moves with it, and the block stays open.
        await page.Locator("#entry-hero-heading").FillAsync("Spring has come");
        // A field tells .NET when it is left.
        await page.Locator("#entry-hero-heading").BlurAsync();
        await Expect(page.Locator("#entry-unsaved")).ToBeVisibleAsync();
        await page.Locator("#entry-save").ClickAsync();
        await Expect(page.Locator(".fl-toast", new() { HasText = "Draft saved" })).ToBeVisibleAsync();
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);

        // Space on the summary of a block opens and closes it, and lifts nothing.
        await page.Locator("#entry-block-quote summary").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(page.Locator("#entry-block-quote")).ToHaveJSPropertyAsync("open", true);
        await Expect(Handle(page, "Quote")).ToHaveAttributeAsync("aria-pressed", "false");

        // The handle lifts the block; two places down and a drop are one change of the draft.
        await Handle(page, "Hero").FocusAsync();
        await keys.PressAsync("Space");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await Expect(page.Locator("#entry-blocks-status")).ToHaveTextAsync("Hero, place 3 of 3");
        // A lift is provisional: the draft has not changed yet.
        await Expect(order).ToHaveTextAsync("Hero, Quote, Gallery");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await keys.PressAsync("Space");
        await Expect(order).ToHaveTextAsync("Quote, Gallery, Hero");
        await Expect(page.Locator("#entry-unsaved")).ToBeVisibleAsync();
        await keys.AssertFocusNameAsync("Reorder Hero");
        await Expect(hero).ToHaveJSPropertyAsync("open", true);
        await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Spring has come");
        Assert.Equal(["entry-block-quote", "entry-block-gallery", "entry-block-hero"],
            await page.Locator($"{Blocks} > li.fl-sortable-list__item details").EvaluateAllAsync<string[]>("els => els.map(el => el.id)"));

        // Discard puts the saved order back.
        await page.GetByRole(AriaRole.Button, new() { Name = "More publishing actions" }).ClickAsync();
        await page.Locator("#entry-discard-item").ClickAsync();
        await Expect(order).ToHaveTextAsync("Hero, Quote, Gallery");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        // The screen puts focus on its Discard button after a discard; the next step waits for that to have happened.
        await keys.AssertFocusAsync("#entry-discard");

        // A button moves a block by one place. Save draft keeps the order: it is there after a visit to another locale.
        await Move(page, "Gallery", "up").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(order).ToHaveTextAsync("Hero, Gallery, Quote");
        await keys.AssertFocusNameAsync("Move Gallery up");
        await page.Locator("#entry-save").ClickAsync();
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        ILocator tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Locale of this entry" });
        await tabs.GetByRole(AriaRole.Link, new() { Name = "FR · French" }).ClickAsync();
        await Expect(tabs.Locator("[aria-current=page]")).ToContainTextAsync("FR · French");
        // Each locale has its own draft, and the French one still has the order of the sample.
        await Expect(order).ToHaveTextAsync("Hero, Quote, Gallery");
        await tabs.GetByRole(AriaRole.Link, new() { Name = "EN · English" }).ClickAsync();
        await Expect(tabs.Locator("[aria-current=page]")).ToContainTextAsync("EN · English");
        await Expect(order).ToHaveTextAsync("Hero, Gallery, Quote");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        Assert.Equal(["entry-block-hero", "entry-block-gallery", "entry-block-quote"],
            await page.Locator($"{Blocks} > li.fl-sortable-list__item details").EvaluateAllAsync<string[]>("els => els.map(el => el.id)"));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAMoveIsPostedWithTheFormAndTheOrderComesBackAndIsSavedWithTheDraft(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 1360, Height = 900 } });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}").AbsoluteUri))?.Ok);
        ILocator order = page.Locator("#entry-block-order");

        // No handle: nothing could answer one. The two buttons of a block are submit buttons of the form of the entry.
        await Expect(page.Locator($"{Blocks} .fl-sortable-list__handle")).ToHaveCountAsync(0);
        // With no handle to go back under, the fields of the open block stay inside their item.
        var item = await page.Locator($"{Blocks} > li").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The block has no box.");
        var field = await page.Locator("#entry-hero-heading").BoundingBoxAsync() ?? throw new InvalidOperationException("The field has no box.");
        Assert.True(field.X >= item.X && field.X + field.Width <= item.X + item.Width, $"The Hero heading spans {field.X} to {field.X + field.Width}, its block {item.X} to {item.X + item.Width}.");
        await Expect(page.Locator($"{Blocks} > li")).ToHaveCountAsync(3);
        await Expect(Move(page, "Hero", "up")).ToBeDisabledAsync();
        ILocator down = Move(page, "Hero", "down");
        await Expect(down).ToHaveAttributeAsync("type", "submit");
        await Expect(down).ToHaveAttributeAsync("name", "move");
        await Expect(down).ToHaveAttributeAsync("value", "0:1:hero");

        // The move sends the whole form, so what was typed is not lost.
        await page.Locator("#entry-hero-heading").FillAsync("Spring has come");
        IRequest moved = await page.RunAndWaitForRequestAsync(() => down.ClickAsync(), request => request.IsNavigationRequest && request.Method == "POST");
        Assert.Contains("move=0%3A1%3Ahero", moved.PostData, StringComparison.Ordinal);
        Assert.Contains("Draft.Blocks=hero%2Cquote%2Cgallery", moved.PostData, StringComparison.Ordinal);
        Assert.DoesNotContain("do=", moved.PostData, StringComparison.Ordinal);
        await Expect(order).ToHaveTextAsync("Quote, Hero, Gallery");
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("The order of the blocks was changed");
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("Quote, Hero, Gallery");
        await Expect(page.Locator("#entry-unsaved")).ToBeVisibleAsync();
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 14");
        await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Spring has come");
        Assert.Equal(["entry-block-quote", "entry-block-hero", "entry-block-gallery"],
            await page.Locator($"{Blocks} > li details").EvaluateAllAsync<string[]>("els => els.map(el => el.id)"));
        await Expect(Move(page, "Quote", "up")).ToBeDisabledAsync();

        // A second move starts from the order the page was sent, and Save draft sends it with the entry.
        await Move(page, "Hero", "down").ClickAsync();
        await Expect(order).ToHaveTextAsync("Quote, Gallery, Hero");
        IRequest saved = await page.RunAndWaitForRequestAsync(() => page.Locator("#entry-save").ClickAsync(), request => request.IsNavigationRequest && request.Method == "POST");
        Assert.Contains("do=save", saved.PostData, StringComparison.Ordinal);
        Assert.Contains("Draft.Blocks=quote%2Cgallery%2Chero", saved.PostData, StringComparison.Ordinal);
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("Draft saved");
        await Expect(page.Locator("#entry-version")).ToHaveTextAsync("Version 15");
        await Expect(order).ToHaveTextAsync("Quote, Gallery, Hero");
        await Expect(page.Locator("#entry-unsaved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#entry-hero-heading")).ToHaveValueAsync("Spring has come");

        // Enter in a field is still Save, not a move: the first submit button of the form is Save draft.
        await page.Locator("#entry-title").PressAsync("Enter");
        await Expect(page.Locator("#entry-result-alert")).ToContainTextAsync("Draft saved");
        await Expect(order).ToHaveTextAsync("Quote, Gallery, Hero");
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task APointerDragsABlockAndALiftedBlockPassesAxe(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true, CapturesPointer = true });
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        ILocator handle = Handle(page, "Gallery");
        await handle.ScrollIntoViewIfNeededAsync();
        await handle.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        await Accessibility.AssertNoViolationsAsync(page);
        await page.Keyboard.PressAsync("Escape");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");

        // The blocks have different heights, one of them open: the place follows the pointer over them all the same.
        // The list starts at the top of the region, so that the first block and the handle of the last are in the window.
        await Scrolling.IntoViewAsync(page.Locator(Blocks));
        var grip = await handle.BoundingBoxAsync() ?? throw new InvalidOperationException("The handle has no box.");
        var first = await page.Locator($"{Blocks} > li").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The block has no box.");
        Scrolling.AssertInWindow(page, first.Y + 4, "The place the block is dragged to");
        Scrolling.AssertInWindow(page, grip.Y + grip.Height / 2, "The handle of the block");
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(grip.Y + grip.Height / 2));
        await page.Mouse.DownAsync();
        double scrolled = await page.Locator(".fl-app-shell__main").EvaluateAsync<double>("main => main.scrollTop");
        await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(first.Y + 4), new() { Steps = 15 });
        await Expect(page.Locator($"{Blocks} > li.fl-sortable-list__place")).ToHaveCountAsync(1);
        // The place of the drop makes the list longer, and the region does not scroll under the pointer for it.
        await Scrolling.AtRestAsync(page);
        Assert.Equal(scrolled, await page.Locator(".fl-app-shell__main").EvaluateAsync<double>("main => main.scrollTop"));
        await Expect(page.Locator("#entry-block-order")).ToHaveTextAsync("Hero, Quote, Gallery");
        await page.Mouse.UpAsync();
        await Expect(page.Locator("#entry-block-order")).ToHaveTextAsync("Gallery, Hero, Quote");
        await Expect(page.Locator("#entry-unsaved")).ToBeVisibleAsync();
        await Overlay.SettledAsync(page);
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
    }
}
