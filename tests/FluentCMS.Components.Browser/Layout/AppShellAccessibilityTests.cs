using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class AppShellAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "app-shell");

    [Theory]
    [ModeData]
    public async Task TheOpenNarrowDrawerPassesAxeInRightToLeftAndDark(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700, Direction = "rtl", Theme = "dark" });
        IPage page = sample.Page;
        await page.Locator(".fl-app-shell__menu").ClickAsync();
        await Expect(page.Locator("#shell-nav")).ToBeVisibleAsync();

        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepEveryActionableTargetAtLeast24By24WideAndInTheDrawer(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage wide = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Density = density });
            await Expect(wide.Page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Wcag.AssertTargetSizesAsync(wide.Page);

            await using GalleryPage narrow = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Density = density, Width = 320, Height = 700 });
            await Wcag.AssertTargetSizesAsync(narrow.Page);
            await narrow.Page.Locator(".fl-app-shell__menu").ClickAsync();
            await Expect(narrow.Page.Locator("#shell-nav")).ToBeVisibleAsync();
            await Wcag.AssertTargetSizesAsync(narrow.Page);
            string[] small = await narrow.Page.Locator("#shell-drawer a, #shell-drawer button, #shell-drawer summary").EvaluateAllAsync<string[]>("""
                els => els.filter(el => el.checkVisibility()).flatMap(el => {
                  const {width, height} = el.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${el.localName}.${el.className}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
        }
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheSkipLinkTheMainFocusAndTheHeaderBorder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync(".fl-app-shell__skip");
        Assert.NotEqual("none", await page.Locator(".fl-app-shell__skip").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#shell-main");
        Assert.NotEqual("none", await page.Locator("#shell-main").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        await Expect(page.Locator("header.fl-app-shell__header")).ToHaveCSSAsync("border-bottom-style", "solid");
        Assert.NotEqual("0px", await page.Locator("aside.fl-app-shell__sidebar").EvaluateAsync<string>("el => getComputedStyle(el).borderInlineEndWidth"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileTheDrawerOpensAndCloses(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new GalleryOptions { Width = 320, Height = 700, ReducedMotion = true });
        IPage page = sample.Page;
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator(".fl-app-shell__menu").ClickAsync();
            await Expect(page.Locator("#shell-nav")).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Escape");
            await Expect(page.Locator("#shell-nav")).ToBeHiddenAsync();
        });
    }
}
