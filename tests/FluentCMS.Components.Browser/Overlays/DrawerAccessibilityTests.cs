using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class DrawerAccessibilityTests(GalleryFixture gallery)
{
    private static readonly (string Opener, string Drawer)[] Drawers =
    [
        ("#drawer-edit-open", "#drawer-edit"),
        ("#drawer-places-open", "#drawer-places"),
        ("#drawer-large-open", "#drawer-large"),
        ("#drawer-bound-open", "#drawer-bound"),
    ];

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "drawer");

    // A closed drawer is not in the accessibility tree, so each is scanned while it is open, in both densities. The
    // markup is the same in every mode (DrawerPrerenderTests).
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenDrawerPassesAxeAndKeepsItsTargetsLargeEnoughInBothDensities(RenderMode mode)
    {
        foreach ((string opener, string drawer) in Drawers)
        {
            foreach (GalleryOptions options in new[]
            {
                new GalleryOptions { ReducedMotion = true, Theme = "light", Density = "comfortable" },
                new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" },
            })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", options);
                IPage page = sample.Page;
                await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", options.Density!);
                await Wcag.AssertTargetSizesAsync(page);

                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(drawer)).ToBeVisibleAsync();
                await Accessibility.AssertNoViolationsAsync(page);
                await Wcag.AssertTargetSizesAsync(page);
                string[] small = await page.Locator($"{drawer} :is(a, button, input)").EvaluateAllAsync<string[]>("""
                    els => els.filter(el => el.checkVisibility() && el.type !== 'checkbox').flatMap(el => {
                      const {width, height} = el.getBoundingClientRect();
                      return width >= 24 && height >= 24 ? [] : [`${el.localName}#${el.id}.${el.className}: ${width} x ${height}`];
                    })
                    """);
                Assert.Empty(small);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AtThreeHundredTwentyPixelsThePageAndEachOpenDrawerReflowAndThePageStaysInSight(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { Width = 320, Height = 640, Direction = direction, ReducedMotion = true });
            IPage page = sample.Page;
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);

            foreach ((string opener, string drawer) in Drawers)
            {
                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(drawer)).ToBeVisibleAsync();
                await Wcag.AssertNoHorizontalScrollAsync(page);
                var box = await page.Locator(drawer).BoundingBoxAsync() ?? throw new InvalidOperationException("The drawer has no box.");
                // 40 pixels of the page stay beside it, whatever its size.
                Assert.Equal(280, box.Width, 1.0);
                Assert.True(box.X >= 0 && box.X + box.Width <= 320, $"{drawer} spans {box.X} to {box.X + box.Width} of 320 pixels.");
                // Nothing inside is wider than the drawer.
                Assert.True(await page.Locator(drawer).EvaluateAsync<bool>("el => [el, ...el.children].every(part => part.scrollWidth <= part.clientWidth + 1)"), $"{drawer} scrolls sideways.");
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator(drawer)).ToBeHiddenAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ForcedColoursKeepTheEdgeOfTheDrawerAndTheFocusOfItsControls(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        KeyboardDriver keys = page.Keys();

        await page.Locator("#drawer-edit-open").FocusAsync();
        await keys.PressAsync("Enter");
        ILocator drawer = page.Locator("#drawer-edit");
        await Expect(drawer).ToBeVisibleAsync();
        // The shadow and the backdrop go; the border towards the page and the lines of the header and the footer stay.
        await Expect(drawer).ToHaveCSSAsync("border-inline-start-style", "solid");
        Assert.NotEqual("0px", await drawer.EvaluateAsync<string>("el => getComputedStyle(el).borderInlineStartWidth"));
        await Expect(drawer.Locator(".fl-drawer__header")).ToHaveCSSAsync("border-bottom-style", "solid");
        await Expect(drawer.Locator(".fl-drawer__footer")).ToHaveCSSAsync("border-top-style", "solid");

        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#drawer-edit .fl-drawer__close");
        Assert.NotEqual("none", await drawer.Locator(".fl-drawer__close").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        var mark = await drawer.Locator(".fl-drawer__close svg").BoundingBoxAsync();
        Assert.NotNull(mark);
        Assert.True(mark.Width > 8 && mark.Height > 8);
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileADrawerOpensAndClosesOnEachSide(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            foreach ((string opener, string drawer) in Drawers.Take(2))
            {
                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(drawer)).ToBeVisibleAsync();
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator(drawer)).ToBeHiddenAsync();
            }
        });
    }
}
