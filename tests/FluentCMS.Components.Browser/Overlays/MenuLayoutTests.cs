using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// Where the stylesheet puts a menu against its button. The markup is the same in every mode, so static rendering is enough.
public sealed class MenuLayoutTests(GalleryFixture gallery)
{
    private const double Tolerance = 1.5;

    private sealed record Box(double Left, double Top, double Right, double Bottom);

    private static void AssertNear(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) <= Tolerance, $"{what}: expected {expected}, found {actual}.");

    private static async Task<Box> BoxAsync(ILocator element)
    {
        var box = await element.BoundingBoxAsync() ?? throw new InvalidOperationException($"{element} has no box.");
        return new Box(box.X, box.Y, box.X + box.Width, box.Y + box.Height);
    }

    // The button is put in the middle of the window first, where its menu has room below, unless the test placed it.
    private static async Task<(Box Button, Box Menu)> OpenAsync(IPage page, string button, string menu, bool placed = false)
    {
        await Expect(page.Locator(button)).ToHaveAttributeAsync("aria-expanded", "false");
        if (!placed)
        {
            await page.Locator(button).EvaluateAsync("el => el.scrollIntoView({ block: 'center' })");
        }
        await page.Locator(button).ClickAsync();
        await Expect(page.Locator(menu)).ToBeVisibleAsync();
        return (await BoxAsync(page.Locator(button)), await BoxAsync(page.Locator(menu)));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AMenuLiesUnderItsButtonAlongTheStartEdgeOrTheEndEdgeInBothDirections(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            bool rtl = direction == "rtl";
            await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { Direction = direction, ReducedMotion = true });
            IPage page = sample.Page;

            (Box button, Box menu) = await OpenAsync(page, "#menu-actions-open", "#menu-actions");
            AssertNear(button.Bottom + 4, menu.Top, $"The menu is not 4 pixels under its button in {direction}");
            AssertNear(rtl ? button.Right : button.Left, rtl ? menu.Right : menu.Left, $"The start edges of the button and of the menu differ in {direction}");
            Assert.True(rtl ? menu.Left < button.Left : menu.Right > button.Right, $"The menu is not wider than its button in {direction}.");
            await page.Keyboard.PressAsync("Escape");

            (button, menu) = await OpenAsync(page, "#menu-more-open", "#menu-more");
            AssertNear(button.Bottom + 4, menu.Top, $"The menu is not 4 pixels under its button in {direction}");
            AssertNear(rtl ? button.Left : button.Right, rtl ? menu.Left : menu.Right, $"The end edges of the button and of the menu differ in {direction}");
            Assert.True(rtl ? menu.Right > button.Right : menu.Left < button.Left, $"The menu does not reach past its button in {direction}.");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheMenuOfASplitButtonLiesAlongTheEndEdgeOfTheWholeButtonInBothDirections(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            bool rtl = direction == "rtl";
            await using GalleryPage sample = await gallery.OpenAsync(mode, "split-button", new GalleryOptions { Direction = direction, ReducedMotion = true });
            IPage page = sample.Page;

            (Box toggle, Box menu) = await OpenAsync(page, "#split-save__toggle", "#split-save__menu");
            Box group = await BoxAsync(page.Locator("#split-save"));
            Box action = await BoxAsync(page.Locator("#split-save__action"));
            AssertNear(toggle.Bottom + 4, menu.Top, $"The menu is not 4 pixels under the toggle in {direction}");
            AssertNear(rtl ? group.Left : group.Right, rtl ? menu.Left : menu.Right, $"The end edges of the whole button and of the menu differ in {direction}");
            // The toggle is the half at the end, in the direction of the text.
            Assert.True(rtl ? toggle.Right <= action.Left + Tolerance : toggle.Left >= action.Right - Tolerance, $"The toggle is not at the end in {direction}.");
            Assert.True(toggle.Right - toggle.Left >= 24 && toggle.Bottom - toggle.Top >= 24, "The toggle is smaller than 24 by 24 pixels.");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AButtonAtTheEdgeOfTheWindowTurnsItsMenuToTheSideThatHasRoom(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            bool rtl = direction == "rtl";
            await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { Direction = direction, Width = 560, Height = 700, ReducedMotion = true });
            IPage page = sample.Page;

            // The menu asks for the start edge of its button, and the button is at the end of the row.
            (Box button, Box menu) = await OpenAsync(page, "#menu-edge-open", "#menu-edge");
            double width = menu.Right - menu.Left;
            Assert.True(rtl ? button.Right - width < 0 : button.Left + width > 560, $"The window has room for the menu along the start edge in {direction}: the case is not the one under test.");
            Assert.True(menu.Left >= 0 && menu.Right <= 560, $"The menu spans {menu.Left} to {menu.Right} of 560 pixels in {direction}.");
            AssertNear(rtl ? button.Left : button.Right, rtl ? menu.Left : menu.Right, $"The end edges of the button and of the turned menu differ in {direction}");
            AssertNear(button.Bottom + 4, menu.Top, $"The menu is not 4 pixels under its button in {direction}");
            await page.Keyboard.PressAsync("Escape");
            await Expect(page.Locator("#menu-edge")).ToBeHiddenAsync();

            // With the button at the bottom of the window the menu opens upwards, and the keys still reach every item.
            await page.Locator("#menu-edge-open").EvaluateAsync("button => scrollBy(0, button.getBoundingClientRect().bottom - innerHeight + 6)");
            (button, menu) = await OpenAsync(page, "#menu-edge-open", "#menu-edge", placed: true);
            Assert.True(button.Bottom > 700 - 40, "The button is not at the bottom of the window.");
            AssertNear(button.Top - 4, menu.Bottom, $"The menu is not 4 pixels over its button in {direction}");
            Assert.True(menu.Top >= 0 && menu.Left >= 0 && menu.Right <= 560, "The menu left the window.");
            KeyboardDriver keys = page.Keys();
            await keys.AssertFocusAsync("#menu-edge-title");
            await keys.PressAsync("End");
            await keys.AssertFocusAsync("#menu-edge-owner");
            await keys.PressAsync("Escape");
            await keys.AssertFocusAsync("#menu-edge-open");
        }
    }

    // The menu follows its button when the page scrolls under it, since the browser anchors it.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AnOpenMenuFollowsItsButtonWhenThePageScrolls(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        (Box button, Box menu) = await OpenAsync(page, "#menu-actions-open", "#menu-actions");
        // The browser moves an anchored element for a scroll when it next renders, not when layout is read, so
        // the boxes are read after two frames.
        await page.EvaluateAsync("() => { scrollBy(0, 60); return new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))); }");
        Box moved = await BoxAsync(page.Locator("#menu-actions-open"));
        Box followed = await BoxAsync(page.Locator("#menu-actions"));
        AssertNear(button.Top - 60, moved.Top, "The button did not move with the page");
        AssertNear(menu.Top - 60, followed.Top, "The menu did not follow its button");
        Assert.True(await Overlay.IsOpenAsync(page.Locator("#menu-actions")));
    }
}
