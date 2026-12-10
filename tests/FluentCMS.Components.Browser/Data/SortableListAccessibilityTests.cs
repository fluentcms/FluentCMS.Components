using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// The list has two forms: submit buttons and no handle in static rendering, and the handle of an interactive mode,
// whose markup SortableListPrerenderTests proves to be the prerendered one. Its look is checked in static and in server.
public sealed class SortableListAccessibilityTests(GalleryFixture gallery)
{
    private const string Columns = "#sortable-columns";

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "sortable-list");

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task EveryControlIsATargetOfTwentyFourPixelsInBothDensities(RenderMode mode)
    {
        foreach (string? density in new[] { null, "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Density = density });
            await Expect(sample.Page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density ?? "comfortable");
            await Wcag.AssertTargetSizesAsync(sample.Page);
            string list = mode.IsInteractive() ? Columns : "#sortable-fields";
            foreach (ILocator control in await sample.Page.Locator($"{list} button").AllAsync())
            {
                var box = await BoxAsync(control);
                Assert.True(box.Width >= 24 && box.Height >= 24, $"A control of the list is {box.Width} by {box.Height} pixels in {density ?? "comfortable"} density.");
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AWrappingListBreaksALongValueAndPutsTheActionsUnderItAt320(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Width = 320 });
        ILocator items = sample.Page.Locator("#sortable-hosts > .fl-sortable-list__item");
        await Expect(items).ToHaveCountAsync(2);
        string[] problems = await items.EvaluateAllAsync<string[]>("""
            els => els.flatMap((el, i) => {
              const item = el.getBoundingClientRect();
              const content = el.querySelector('.fl-sortable-list__content').getBoundingClientRect();
              const actions = el.querySelector('.fl-sortable-list__actions').getBoundingClientRect();
              const under = actions.top >= content.bottom - 1;
              const inside = content.right <= item.right && actions.right <= item.right && el.scrollWidth <= el.clientWidth;
              return inside && (under || i > 0) ? [] : [`item ${i}: under ${under}, inside ${inside}`];
            })
            """);
        Assert.True(problems.Length == 0, string.Join("; ", problems));
    }

    // The blocks wrap: at 320 pixels the buttons leave the row of the summary, and the content takes the row less the
    // handle, in both directions.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AtThreeHundredTwentyTheButtonsOfAWrappingListGoUnderTheContentWhichTakesTheRowLessTheHandle(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Width = 320, Height = 640, Direction = direction });
            IPage page = sample.Page;
            ILocator items = page.Locator("#sortable-blocks > .fl-sortable-list__item");
            await Expect(items).ToHaveCountAsync(3);
            string[] problems = await items.EvaluateAllAsync<string[]>("""
                els => els.flatMap((el, i) => {
                  const style = getComputedStyle(el);
                  const rtl = style.direction === 'rtl';
                  const item = el.getBoundingClientRect();
                  const handle = el.querySelector(':scope > .fl-sortable-list__handle').getBoundingClientRect();
                  const content = el.querySelector(':scope > .fl-sortable-list__content').getBoundingClientRect();
                  const actions = el.querySelector(':scope > .fl-sortable-list__actions').getBoundingClientRect();
                  const gap = parseFloat(style.columnGap);
                  const end = rtl ? item.left + parseFloat(style.borderLeftWidth) + parseFloat(style.paddingLeft)
                                  : item.right - parseFloat(style.borderRightWidth) - parseFloat(style.paddingRight);
                  const start = rtl ? handle.left - gap : handle.right + gap;
                  const width = Math.abs(end - start);
                  const found = [];
                  if (Math.abs(content.width - width) > 1) found.push(`content ${content.width} of ${width}`);
                  if (actions.top < content.bottom - 1) found.push('actions beside the content');
                  if (actions.left < item.left || actions.right > item.right) found.push('actions outside the item');
                  return found.map(problem => `item ${i}: ${problem}`);
                })
                """);
            Assert.True(problems.Length == 0, $"{direction}: {string.Join("; ", problems)}");
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            await Accessibility.AssertNoViolationsAsync(page.Locator("#content"));
        }
    }

    // A lifted item and the place of a drop are states that last while an item is held, so they are scanned held.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ALiftedItemAndThePlaceOfADropPassAxeInEachLook(RenderMode mode)
    {
        foreach (GalleryOptions options in new[] { new GalleryOptions { ReducedMotion = true, CapturesPointer = true }, new GalleryOptions { ReducedMotion = true, CapturesPointer = true, Theme = "dark", Density = "compact", Direction = "rtl" } })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", options);
            IPage page = sample.Page;
            await FormsPage.ScriptReadyAsync(page);
            await FormsPage.FocusSettledAsync(page, mode);
            ILocator handle = page.Locator(Columns).GetByRole(AriaRole.Button, new() { Name = "Reorder Status" });
            await handle.FocusAsync();
            await page.Keyboard.PressAsync("Space");
            await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
            await page.Keyboard.PressAsync("ArrowDown");
            await Expect(page.Locator("#sortable-columns-status")).ToHaveTextAsync("Status, place 3 of 5");
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            await page.Keyboard.PressAsync("Escape");
            await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");

            await Scrolling.IntoViewAsync(page.Locator(Columns), "center");
            var grip = await BoxAsync(handle);
            var last = await BoxAsync(page.Locator($"{Columns} > li").Last);
            Scrolling.AssertInWindow(page, last.Y + last.Height - 2, "The place the item is dragged to");
            await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(grip.Y + grip.Height / 2));
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync((float)(grip.X + grip.Width / 2), (float)(last.Y + last.Height - 2), new() { Steps = 10 });
            await Expect(page.Locator($"{Columns} > li.fl-sortable-list__place")).ToHaveCountAsync(1);
            await Accessibility.AssertNoViolationsAsync(page);
            await page.Keyboard.PressAsync("Escape");
            await page.Mouse.UpAsync();
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ALiftedItemIsRaisedWithTheAccentOnItsBorderAndItsHandle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Theme = "light", ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator item = page.Locator($"{Columns} > li[data-fl-sortable-item=status]");
        ILocator handle = item.Locator(".fl-sortable-list__handle");
        const string look = "el => { const style = getComputedStyle(el); return [style.borderTopColor, style.boxShadow, style.backgroundColor]; }";
        string[] rest = await item.EvaluateAsync<string[]>(look);
        string[] restHandle = await handle.EvaluateAsync<string[]>(look);

        await handle.ClickAsync();
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        string[] lifted = await item.EvaluateAsync<string[]>(look);
        Assert.NotEqual(rest[0], lifted[0]);
        Assert.Equal("none", rest[1]);
        Assert.NotEqual("none", lifted[1]);
        Assert.NotEqual(restHandle[2], (await handle.EvaluateAsync<string[]>(look))[2]);
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task RightToLeftPutsTheHandleAtTheStartAndTheButtonsAtTheEnd(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Direction = "rtl" });
        IPage page = sample.Page;
        string list = mode.IsInteractive() ? Columns : "#sortable-fields";
        ILocator item = page.Locator($"{list} > li").Nth(1);
        var content = await BoxAsync(item.Locator(".fl-sortable-list__content"));
        var actions = await BoxAsync(item.Locator(".fl-sortable-list__actions"));
        Assert.True(actions.X + actions.Width <= content.X + 1, "The buttons are not at the inline end of the item.");
        if (mode.IsInteractive())
        {
            var handle = await BoxAsync(item.Locator(".fl-sortable-list__handle"));
            Assert.True(handle.X >= content.X + content.Width - 1, "The handle is not at the inline start of the item.");
        }
        else
        {
            // With no handle the content keeps the same inset on both sides.
            var box = await BoxAsync(item);
            Assert.Equal(actions.X - box.X, box.X + box.Width - (content.X + content.Width), 1.0);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ForcedColoursMarkTheLiftedItemAndKeepTheFocusOfTheHandle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        ILocator item = page.Locator($"{Columns} > li[data-fl-sortable-item=status]");
        ILocator handle = item.Locator(".fl-sortable-list__handle");
        string rest = await item.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor");
        await Expect(item).ToHaveCSSAsync("border-top-style", "solid");

        await handle.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.NotEqual(rest, await item.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
        Assert.NotEqual("none", await handle.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        // A button that cannot move its item is drawn as one that is off.
        ILocator off = page.Locator(Columns).GetByRole(AriaRole.Button, new() { Name = "Move Project up" });
        ILocator on = page.Locator(Columns).GetByRole(AriaRole.Button, new() { Name = "Move Project down" });
        Assert.NotEqual(await on.EvaluateAsync<string>("el => getComputedStyle(el).color"), await off.EvaluateAsync<string>("el => getComputedStyle(el).color"));
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task ThePageReflowsAtThreeHundredTwentyPixelsAndAnItemKeepsItsControlsInside(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { Width = 320, Height = 640, ReducedMotion = true });
        IPage page = sample.Page;
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
        foreach (string list in new[] { Columns, "#sortable-fields", "#sortable-tags", "#sortable-blocks" })
        {
            foreach (ILocator item in await page.Locator($"{list} > li").AllAsync())
            {
                var box = await BoxAsync(item);
                foreach (ILocator control in await item.Locator("button").AllAsync())
                {
                    var button = await BoxAsync(control);
                    Assert.True(button.X >= box.X && button.X + button.Width <= box.X + box.Width + 0.5, $"A button of {list} reaches past its item.");
                }
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ReducedMotionHoldsWhileAnItemIsLiftedAndDropped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "sortable-list", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator handle = page.Locator(Columns).GetByRole(AriaRole.Button, new() { Name = "Reorder Status" });
        await handle.ScrollIntoViewIfNeededAsync();
        await handle.FocusAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await handle.HoverAsync();
            await page.Keyboard.PressAsync("Space");
            await Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
            await page.Keyboard.PressAsync("Space");
            await Expect(handle).ToHaveAttributeAsync("aria-pressed", "false");
        });
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
