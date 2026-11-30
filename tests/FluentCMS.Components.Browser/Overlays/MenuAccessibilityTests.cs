using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class MenuAccessibilityTests(GalleryFixture gallery)
{
    private static readonly (string Page, string Button, string Menu)[] Menus =
    [
        ("menu", "#menu-actions-open", "#menu-actions"),
        ("menu", "#menu-more-open", "#menu-more"),
        ("menu", "#menu-view-open", "#menu-view"),
        ("menu", "#menu-export-open", "#menu-export"),
        ("menu", "#menu-account-open", "#menu-account"),
        ("menu", "#menu-post-open", "#menu-post"),
        ("menu", "#menu-edge-open", "#menu-edge"),
        ("split-button", "#split-save__toggle", "#split-save__menu"),
        ("split-button", "#split-new__toggle", "#split-new__menu"),
        ("split-button", "#split-post__toggle", "#split-post__menu"),
    ];

    private static readonly string[] Pages = ["menu", "split-button"];

    private static IEnumerable<(string Button, string Menu)> MenusOf(string page) =>
        Menus.Where(menu => menu.Page == page).Select(menu => (menu.Button, menu.Menu));

    [Theory]
    [ModeData(Pages = ["menu", "split-button"])]
    public Task GalleryPassesAxe(RenderMode mode, string page) => Accessibility.AssertNoViolationsAsync(gallery, mode, page);

    // A closed menu is not in the accessibility tree, so each is scanned while it is open, in both densities. The
    // markup is the same in every mode.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenMenuPassesAxeAndEveryTargetIsLargeEnoughInBothDensities(RenderMode mode)
    {
        foreach (GalleryOptions options in new[]
        {
            new GalleryOptions { ReducedMotion = true, Density = "comfortable" },
            new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" },
        })
        {
            foreach (string path in Pages)
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, path, options);
                IPage page = sample.Page;
                await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", options.Density!);
                await Wcag.AssertTargetSizesAsync(page);
                foreach ((string button, string menu) in MenusOf(path))
                {
                    await page.Locator(button).ClickAsync();
                    await Expect(page.Locator(menu)).ToBeVisibleAsync();
                    await Accessibility.AssertNoViolationsAsync(page);
                    await Wcag.AssertTargetSizesAsync(page);
                    await page.Keyboard.PressAsync("Escape");
                    await Expect(page.Locator(menu)).ToBeHiddenAsync();
                }
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ThePagesAndEveryOpenMenuReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (string path in Pages)
        {
            foreach (string direction in new[] { "ltr", "rtl" })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, path, new GalleryOptions { Width = 320, Height = 640, Direction = direction, ReducedMotion = true });
                IPage page = sample.Page;
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await Wcag.AssertTargetSizesAsync(page);
                foreach ((string button, string menu) in MenusOf(path))
                {
                    await page.Locator(button).ClickAsync();
                    await Expect(page.Locator(menu)).ToBeVisibleAsync();
                    var box = await page.Locator(menu).BoundingBoxAsync() ?? throw new InvalidOperationException("The menu has no box.");
                    Assert.True(box.X >= 0 && box.X + box.Width <= 320, $"{menu} spans {box.X} to {box.X + box.Width} of 320 pixels in {direction}.");
                    Assert.True(box.Y >= 0 && box.Y + box.Height <= 640, $"{menu} spans {box.Y} to {box.Y + box.Height} of 640 pixels in {direction}.");
                    await Wcag.AssertNoHorizontalScrollAsync(page);
                    await page.Keyboard.PressAsync("Escape");
                    await Expect(page.Locator(menu)).ToBeHiddenAsync();
                }
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ForcedColoursKeepTheEdgeOfTheMenuTheFocusRingAndTheDisabledItem(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        KeyboardDriver keys = page.Keys();
        ILocator menu = page.Locator("#menu-actions");

        await page.Locator("#menu-actions-open").FocusAsync();
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#menu-rename");
        await Expect(menu).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await menu.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        await Expect(page.Locator("#menu-rename")).ToHaveCSSAsync("outline-style", "solid");
        await Expect(page.Locator("#menu-duplicate")).ToHaveCSSAsync("outline-style", "none");
        // The system's own colours tell the disabled item from the others.
        Assert.True(await page.Locator("#menu-move").EvaluateAsync<bool>("""
            item => {
              const probe = document.body.appendChild(document.createElement('span'));
              probe.style.color = 'GrayText';
              const gray = getComputedStyle(probe).color;
              probe.remove();
              return getComputedStyle(item).color === gray && getComputedStyle(item.previousElementSibling).color !== gray;
            }
            """));

        await using GalleryPage split = await gallery.OpenAsync(mode, "split-button", new GalleryOptions { ReducedMotion = true });
        await split.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        foreach (string half in new[] { "#split-new__action", "#split-new__toggle" })
        {
            await Expect(split.Page.Locator(half)).ToHaveCSSAsync("border-top-style", "solid");
            Assert.NotEqual("0px", await split.Page.Locator(half).EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        }
        await split.Page.Locator("#split-new__action").FocusAsync();
        await split.Page.Keyboard.PressAsync("Tab");
        await Expect(split.Page.Locator("#split-new__toggle")).ToHaveCSSAsync("outline-style", "solid");
    }

    // Reduced motion on an action: the menu opens, focus moves, the action runs and the menu closes with nothing moving.
    [Theory]
    [ModeData]
    public async Task NothingMovesUnderReducedMotionWhileAMenuOpensAndItsActionRuns(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await Expect(page.Locator("#menu-actions-open")).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Locator("#menu-actions-open").ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#menu-actions-open").ClickAsync();
            await Expect(page.Locator("#menu-actions")).ToBeVisibleAsync();
            await Expect(page.Locator("#menu-actions")).ToHaveCSSAsync("transition-duration", "0s, 0s, 0s");
            await keys.AssertFocusAsync("#menu-rename");
            await keys.PressAsync("ArrowDown");
            await keys.PressAsync("Enter");
            await Expect(page.Locator("#menu-actions")).ToBeHiddenAsync();
            await keys.AssertFocusAsync("#menu-actions-open");
        });

        await using GalleryPage split = await gallery.OpenAsync(mode, "split-button", new GalleryOptions { ReducedMotion = true });
        await Expect(split.Page.Locator("#split-save__toggle")).ToHaveAttributeAsync("aria-expanded", "false");
        await split.Page.Locator("#split-save").ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(split.Page, async () =>
        {
            await split.Page.Locator("#split-save__action").ClickAsync();
            await split.Page.Locator("#split-save__toggle").ClickAsync();
            await Expect(split.Page.Locator("#split-save__menu")).ToBeVisibleAsync();
            await split.Page.Locator("#split-save-copy").ClickAsync();
            await Expect(split.Page.Locator("#split-save__menu")).ToBeHiddenAsync();
        });
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheStateMatricesPaintEachStateWithoutChangingALiveControl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = sample.Page;
        await Expect(page.Locator("#menu-states .fl-menu__item")).ToHaveCountAsync(24);
        await Expect(page.Locator("#menu-states [data-force]")).ToHaveCountAsync(12);
        await Expect(page.Locator("#menu-states .fl-menu[popover]")).ToHaveCountAsync(0);
        await page.WaitForFunctionAsync("""
            () => [...document.querySelectorAll('#menu-states tbody tr')].every(row => {
              const [rest, hover, focus, pressed, disabled, busy] = row.querySelectorAll('.fl-menu__item');
              const css = el => getComputedStyle(el);
              return css(rest).backgroundColor !== css(hover).backgroundColor && css(hover).backgroundColor !== css(pressed).backgroundColor
                && css(rest).outlineStyle === 'none' && css(focus).outlineStyle !== 'none'
                && css(disabled).color !== css(rest).color && css(disabled).cursor === 'not-allowed'
                && busy.getAttribute('aria-busy') === 'true' && !!busy.querySelector('.fl-icon--spin') && css(busy).color === css(disabled).color;
            })
            """);
        // The mark keeps its place when the item is not checked, and shows only when it is.
        Assert.True(await page.Locator("#menu-states").EvaluateAsync<bool>("""
            section => {
              const [, checked, unchecked] = section.querySelectorAll('tbody tr');
              const mark = row => row.querySelector('.fl-menu__mark');
              return getComputedStyle(mark(checked)).visibility === 'visible' && getComputedStyle(mark(unchecked)).visibility === 'hidden'
                && mark(checked).getBoundingClientRect().width === mark(unchecked).getBoundingClientRect().width;
            }
            """));
        Assert.True(await page.Locator("#menu-rename").EvaluateAsync<bool>("""
            item => {
              const paint = () => getComputedStyle(item).backgroundColor + getComputedStyle(item).outlineStyle;
              const rest = paint();
              item.dataset.force = 'hover focus-visible active';
              return paint() === rest;
            }
            """));

        await using GalleryPage split = await gallery.OpenAsync(mode, "split-button");
        await Expect(split.Page.Locator("#split-button-states .fl-split-button")).ToHaveCountAsync(12);
        await split.Page.WaitForFunctionAsync("""
            () => [...document.querySelectorAll('#split-button-states tbody tr')].every(row => {
              const [rest, hover, focus, pressed] = row.querySelectorAll('.fl-split-button');
              const css = (group, part) => getComputedStyle(group.querySelector('.fl-split-button__' + part));
              // A button paints hover and pressed as a layer over its fill.
              return css(rest, 'action').backgroundImage !== css(hover, 'action').backgroundImage
                && css(rest, 'toggle').backgroundImage === css(hover, 'toggle').backgroundImage
                && css(rest, 'toggle').outlineStyle === 'none' && css(focus, 'toggle').outlineStyle !== 'none' && css(focus, 'action').outlineStyle === 'none'
                && css(rest, 'toggle').backgroundImage !== css(pressed, 'toggle').backgroundImage
                && css(rest, 'action').backgroundImage === css(pressed, 'action').backgroundImage;
            })
            """);
    }
}
