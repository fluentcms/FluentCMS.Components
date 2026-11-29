using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class AvatarTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(Page = "avatar", Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, "avatar");

    [Theory]
    [ModeData]
    public async Task AStandaloneAvatarIsOneNamedImageAndADecorativeOneIsNotExposed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=static]")).ToBeVisibleAsync();

        await Expect(page.Locator("#avatar-initials")).ToHaveAccessibleNameAsync("Jonas Weber");
        await Expect(page.Locator("#avatar-initials")).ToHaveRoleAsync(AriaRole.Img);
        await Expect(page.Locator("#avatar-image")).ToHaveAccessibleNameAsync("Ada Lindqvist");
        await Expect(page.Locator("#avatar-icon")).ToHaveAccessibleNameAsync("Automation");
        // The image inside an avatar adds no second name: its alt is empty and the avatar's children are presentational.
        Assert.Equal(0, await page.Locator("#avatar-image").GetByRole(AriaRole.Img).CountAsync());

        Assert.Equal(0, await page.Locator("#avatar-with-name").GetByRole(AriaRole.Img).CountAsync());
        await Expect(page.Locator("#avatar-with-name > .fl-avatar")).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(page.Locator("#avatar-link")).ToHaveAccessibleNameAsync("Profile of Jonas Weber");
        Assert.Equal(0, await page.Locator("#avatar-link").GetByRole(AriaRole.Img).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Profile of Jonas Weber", Exact = true }).CountAsync());
        await Expect(page.Locator("#avatar-text-link")).ToHaveAccessibleNameAsync("Priya Nair");
        await Expect(page.Locator("#avatar-group")).ToHaveAccessibleNameAsync("Members: 7");
        Assert.Equal(5, await page.Locator("#avatar-group").GetByRole(AriaRole.Img).CountAsync());
        await Expect(page.Locator("#avatar-group").GetByRole(AriaRole.Img, new() { Name = "3 more members" })).ToHaveTextAsync("+3");
    }

    [Theory]
    [ModeData]
    public async Task APhotoCoversItsInitialsAndAFailedOneLeavesThemReadable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        ILocator failed = page.Locator("#avatar-failed");
        ILocator working = page.Locator("#avatar-image");
        await failed.ScrollIntoViewIfNeededAsync();
        // Both photos have settled: the browser has finished with each img, and the one that loaded has a size.
        await page.WaitForFunctionAsync("""
            () => {
              const [loaded, broken] = ['#avatar-image', '#avatar-failed'].map(id => document.querySelector(id + ' img.fl-avatar__image'));
              return loaded.complete && loaded.naturalWidth > 0 && broken.complete && broken.naturalWidth === 0;
            }
            """);        await Expect(failed).ToHaveTextAsync("PN");

        byte[] failedPixels = await failed.ScreenshotAsync();
        byte[] workingPixels = await working.ScreenshotAsync();
        await failed.Locator(".fl-avatar__image").EvaluateAsync("el => el.remove()");
        await working.Locator(".fl-avatar__image").EvaluateAsync("el => el.remove()");
        byte[] failedInitialsOnly = await failed.ScreenshotAsync();
        byte[] workingInitialsOnly = await working.ScreenshotAsync();

        AvatarPixels.Result broken = await AvatarPixels.CompareAsync(page, failedPixels, failedInitialsOnly);
        // Positive control: the same comparison does see a working photo painting over its initials.
        AvatarPixels.Result loaded = await AvatarPixels.CompareAsync(page, workingPixels, workingInitialsOnly);
        AvatarPixels.Keep(page, "photo-failed", mode, "failed", failedPixels);
        AvatarPixels.Keep(page, "photo-failed", mode, "initials-only", failedInitialsOnly);
        AvatarPixels.Keep(page, "photo-failed", mode, "working", workingPixels);
        AvatarPixels.Note(page, "photo", mode, $"failed: initials kept {broken.InitialsKept:P1} of {broken.InitialsPixels} px, changed {broken.Changed:P1}; working: changed {loaded.Changed:P1}");

        Assert.True(loaded.Changed > 0.5, $"The comparison did not see the working photo ({loaded.Changed:P1} changed), so it proves nothing.");
        Assert.True(broken.InitialsPixels > 20, "The comparison found no initials, so it proves nothing.");
        Assert.True(broken.InitialsKept >= 0.9, $"Only {broken.InitialsKept:P1} of the initials is still painted when the photo fails.");
    }

    [Theory]
    [ModeData(Page = "avatar", Check = PageCheck.Look)]
    public async Task ForcedColoursKeepTheAvatarEdge(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        Assert.SkipUnless(await page.EvaluateAsync<bool>("() => matchMedia('(forced-colors: active)').matches"), "The forced-colors media query did not become active, so there is no forced-colours edge to check.");
        Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#avatar-initials").EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#avatar-group .fl-avatar").First.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
    }

    [Theory]
    [ModeData(Page = "avatar", Check = PageCheck.Look)]
    public async Task BothDensitiesKeepLinkTargetsAtLeast24By24AndRightToLeftReflowsAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar", new GalleryOptions { Density = density, Direction = "rtl" });
            IPage page = sample.Page;
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            string[] small = await page.Locator("#avatar-link, #avatar-text-link").EvaluateAllAsync<string[]>("""
                links => links.flatMap(link => {
                  const {width, height} = link.getBoundingClientRect();
                  return width >= 24 && height >= 24 ? [] : [`${link.outerHTML}: ${width} x ${height}`];
                })
                """);
            Assert.Empty(small);
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
        }
    }
}
