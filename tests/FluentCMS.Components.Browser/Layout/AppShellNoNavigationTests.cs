using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class AppShellNoNavigationTests(GalleryFixture gallery)
{
    private const string Path = "app-shell/no-navigation";

    private static async Task<LocatorBoundingBoxResult> BoxAsync(IPage page, string selector)
    {
        LocatorBoundingBoxResult? box = await page.Locator(selector).BoundingBoxAsync();
        Assert.True(box is not null, $"{selector} has no box.");
        return box;
    }

    private static async Task AssertSpansTheShellAsync(IPage page, string selector, int width)
    {
        LocatorBoundingBoxResult shell = await BoxAsync(page, "#bare");
        LocatorBoundingBoxResult part = await BoxAsync(page, selector);
        Assert.True(Math.Abs(part.X - shell.X) < 0.5 && Math.Abs(part.Width - shell.Width) < 0.5,
            $"At {width} pixels {selector} is {part.X} + {part.Width}, the shell {shell.X} + {shell.Width}.");
    }

    [Theory]
    [ModeData]
    public async Task ThereIsNoSidebarNoDrawerAndNoMenuButtonAndTheHeaderAndTheMainRegionTakeTheWidth(RenderMode mode)
    {
        foreach (int width in new[] { 1280, 320 })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = width, Height = 700 });
            IPage page = sample.Page;

            await Expect(page.Locator("aside")).ToHaveCountAsync(0);
            await Expect(page.Locator("dialog")).ToHaveCountAsync(0);
            await Expect(page.Locator(".fl-app-shell__menu, [commandfor]")).ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Complementary)).ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Banner)).ToHaveCountAsync(1);
            await Expect(page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);
            await Expect(page.Locator("h1")).ToHaveCountAsync(1);

            await AssertSpansTheShellAsync(page, "header.fl-app-shell__header", width);
            await AssertSpansTheShellAsync(page, "main.fl-app-shell__main", width);
        }
    }

    [Theory]
    [ModeData]
    public async Task TheBrandShowsAtEveryWidth(RenderMode mode)
    {
        foreach (int width in new[] { 320, 800, 1280 })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = width, Height = 700 });
            IPage page = sample.Page;

            await Expect(page.Locator(".fl-app-shell__start")).ToBeVisibleAsync();
            await Expect(page.Locator("#bare-brand")).ToBeVisibleAsync();
            await Expect(page.Locator("#bare-brand > span")).ToHaveTextAsync("FluentCMS");
            await Expect(page.Locator("#bare-brand > svg.fl-icon")).ToBeVisibleAsync();
            LocatorBoundingBoxResult brand = await BoxAsync(page, "#bare-brand");
            Assert.True(brand.X >= 0 && brand.X + brand.Width <= width && brand.Height >= 24,
                $"At {width} pixels the brand is {brand.X} + {brand.Width} x {brand.Height}.");
        }
    }

    [Theory]
    [ModeData]
    public async Task TheSkipLinkIsTheFirstStopAndEnterMovesFocusToTheMainRegion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync(".fl-app-shell__skip");
        await keys.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => location.hash === '#bare-main'");
        await keys.AssertFocusAsync("#bare-main");
    }

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task ThePageDoesNotScrollSidewaysAt320(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 320, Height = 700 });
        await Wcag.AssertNoHorizontalScrollAsync(sample.Page);
    }

    [Theory]
    [ModeData]
    public async Task InForcedColoursAndRightToLeftTheBrandIsAtTheStart(RenderMode mode)
    {
        foreach ((string direction, bool forced) in new[] { ("ltr", true), ("rtl", false), ("rtl", true) })
        {
            foreach (int width in new[] { 320, 1280 })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = width, Height = 700, Direction = direction });
                IPage page = sample.Page;
                if (forced)
                {
                    await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
                }

                await Expect(page.Locator("#bare-brand")).ToBeVisibleAsync();
                LocatorBoundingBoxResult header = await BoxAsync(page, "header.fl-app-shell__header");
                LocatorBoundingBoxResult brand = await BoxAsync(page, "#bare-brand");
                LocatorBoundingBoxResult account = await BoxAsync(page, "#bare-account");
                string where = $"{direction}{(forced ? ", forced colours" : "")}, {width} pixels";
                if (direction == "rtl")
                {
                    Assert.True(brand.X > account.X + account.Width, $"{where}: the brand at {brand.X} is not after the account at {account.X} + {account.Width}.");
                    Assert.True(header.X + header.Width - (brand.X + brand.Width) < 48, $"{where}: the brand ends {brand.X + brand.Width} in a header that ends at {header.X + header.Width}.");
                }
                else
                {
                    Assert.True(brand.X + brand.Width < account.X, $"{where}: the brand at {brand.X} + {brand.Width} is not before the account at {account.X}.");
                    Assert.True(brand.X - header.X < 48, $"{where}: the brand starts at {brand.X} in a header that starts at {header.X}.");
                }
            }
        }
    }
}
