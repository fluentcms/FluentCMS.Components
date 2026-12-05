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
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ANavigationThatArrivesLaterBringsTheSidebarAndTheDrawerAndLeavesTheMainRegionAndFocusAlone(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 1280, Height = 360 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator toggle = page.Locator("#bare-toggle");
        await Expect(toggle).ToHaveTextAsync("Add the navigation");

        double before = await page.EvaluateAsync<double>("""
            () => {
              const main = document.querySelector('#bare-main');
              main.__kept = true;
              main.scrollTop = main.scrollHeight;
              document.querySelector('#bare-toggle').focus({ preventScroll: true });
              return main.scrollTop;
            }
            """);
        Assert.True(before > 0, "The main region does not scroll, so its position proves nothing.");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("aside.fl-app-shell__sidebar")).ToBeVisibleAsync();
        await Expect(page.Locator("#bare-nav")).ToBeVisibleAsync();
        await Expect(toggle).ToHaveTextAsync("Remove the navigation");
        await Expect(page.Locator("#bare-brand")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync("#bare-toggle");
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('#bare-main').__kept === true"), "The main region is a new element.");
        Assert.Equal(before, await page.EvaluateAsync<double>("() => document.querySelector('#bare-main').scrollTop"), 0.5);

        await page.SetViewportSizeAsync(320, 360);
        ILocator menu = page.Locator(".fl-app-shell__menu");
        ILocator drawer = page.Locator("#bare-drawer");
        await Expect(menu).ToBeVisibleAsync();
        await menu.FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(page.Locator("#bare-nav")).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync(".fl-app-shell__menu");

        await page.EvaluateAsync("() => document.querySelector('#bare-toggle').focus()");
        await keys.PressAsync("Enter");
        await Expect(toggle).ToHaveTextAsync("Add the navigation");
        await keys.AssertFocusAsync("#bare-toggle");
        await Expect(page.Locator("aside")).ToHaveCountAsync(0);
        await Expect(page.Locator("dialog")).ToHaveCountAsync(0);
        await Expect(page.Locator(".fl-app-shell__menu, [commandfor]")).ToHaveCountAsync(0);
        await Expect(page.Locator("#bare-brand")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('#bare-main').__kept === true"), "The main region is a new element.");
        foreach (int width in new[] { 320, 1280 })
        {
            await page.SetViewportSizeAsync(width, 360);
            await AssertSpansTheShellAsync(page, "header.fl-app-shell__header", width);
            await AssertSpansTheShellAsync(page, "main.fl-app-shell__main", width);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ANavigationTakenAwayWhileItsDrawerIsOpenLeavesFocusInTheMainRegion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 320, Height = 600 });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator toggle = page.Locator("#bare-toggle");
        await page.EvaluateAsync("() => document.querySelector('#bare-toggle').focus()");
        await keys.PressAsync("Enter");
        await Expect(toggle).ToHaveTextAsync("Remove the navigation");

        await page.Locator(".fl-app-shell__menu").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#bare-drawer")).ToBeVisibleAsync();

        // The page behind the modal drawer is inert, so the press stands for the application taking the navigation away.
        // A key after it makes it no press of the reader's, which focus would otherwise go back to.
        await page.EvaluateAsync("""
            () => {
              document.querySelector('#bare-toggle').click();
              document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Shift' }));
            }
            """);
        await Expect(toggle).ToHaveTextAsync("Add the navigation");
        await Expect(page.Locator("dialog")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync("#bare-main");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeTheButtonThatAddsTheNavigationIsDisabled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        await Expect(sample.Page.Locator("#bare-toggle")).ToBeDisabledAsync();
        await Expect(sample.Page.Locator("#bare-state-title")).ToHaveTextAsync("You are not in a workspace yet");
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
    public async Task InForcedColoursAndRightToLeftTheBrandIsDrawnAsALinkAndShowsItsFocusRing(RenderMode mode)
    {
        foreach ((string direction, bool forced) in new[] { ("ltr", true), ("rtl", false), ("rtl", true) })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 320, Height = 700, Direction = direction });
            IPage page = sample.Page;
            if (forced)
            {
                await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
            }

            string where = $"{direction}{(forced ? ", forced colours" : "")}";
            string[] colours = await page.Locator("#bare-brand").EvaluateAsync<string[]>("""
                brand => [brand, brand.querySelector('span'), brand.querySelector('svg'), brand.closest('header')]
                  .map((el, i) => getComputedStyle(el)[i === 3 ? 'backgroundColor' : 'color'])
                """);
            Assert.True(colours[1] != colours[3] && colours[2] != colours[3], $"{where}: the name is {colours[1]} and the logo {colours[2]} on {colours[3]}.");
            if (forced)
            {
                // The system draws the name as a link; the logo keeps its own colour, as a picture does.
                Assert.True(colours[1] == colours[0], $"{where}: the link is {colours[0]} and its name {colours[1]}.");
            }

            KeyboardDriver keys = page.Keys();
            await keys.StartAtTopAsync();
            await keys.TabToAndAssertPaintChangeAsync("#bare-brand", -3);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ALongBrandNameIsCutAt320AndLeavesTheAccountInView(RenderMode mode)
    {
        const string name = "Northwind Traders Content Management for Every Region";
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 320, Height = 700, Direction = direction });
            IPage page = sample.Page;
            ILocator text = page.Locator("#bare-brand > span");
            await text.EvaluateAsync("(el, name) => { el.textContent = name; }", name);

            // Not scrollWidth: Firefox leaves out what overflows on the start side of the box.
            Assert.True(await text.EvaluateAsync<bool>("""
                el => {
                  const whole = document.createRange();
                  whole.selectNodeContents(el);
                  return whole.getBoundingClientRect().width > el.clientWidth + 1 && getComputedStyle(el).textOverflow.startsWith('ellipsis');
                }
                """), $"{direction}: the name is not cut with an ellipsis.");
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true })).ToHaveCountAsync(1);
            await Expect(page.Locator("#bare-account")).ToBeVisibleAsync();
            LocatorBoundingBoxResult header = await BoxAsync(page, "header.fl-app-shell__header");
            LocatorBoundingBoxResult brand = await BoxAsync(page, "#bare-brand");
            LocatorBoundingBoxResult account = await BoxAsync(page, "#bare-account");
            bool apart = direction == "rtl" ? brand.X >= account.X + account.Width : brand.X + brand.Width <= account.X;
            bool inside = brand.X >= header.X && brand.X + brand.Width <= header.X + header.Width
                && account.X >= header.X && account.X + account.Width <= header.X + header.Width;
            Assert.True(apart && inside,
                $"{direction}: the brand is {brand.X} + {brand.Width} and the account {account.X} + {account.Width} in a header of {header.X} + {header.Width}.");
            await Wcag.AssertNoHorizontalScrollAsync(page);
        }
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
