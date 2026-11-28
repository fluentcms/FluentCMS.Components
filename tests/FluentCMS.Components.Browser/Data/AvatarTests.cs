using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class AvatarTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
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
    public async Task AFailedImageLeavesTheInitialsVisibleAndPaintsNothingOverThem(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        ILocator avatar = page.Locator("#avatar-failed");
        await avatar.ScrollIntoViewIfNeededAsync();
        await page.WaitForFunctionAsync("() => { const i = document.querySelector('#avatar-failed img'); return i.complete && i.naturalWidth === 0; }");
        await Expect(avatar).ToHaveTextAsync("PN");
        string markup = await avatar.InnerHTMLAsync();
        string cover = await avatar.Locator("img").EvaluateAsync<string>("img => getComputedStyle(img, '::before').content");
        Assert.Equal("\"PN\"", cover);
        byte[] withBrokenImage = await avatar.ScreenshotAsync();
        await avatar.Locator("img").EvaluateAsync("img => img.remove()");
        byte[] initialsOnly = await avatar.ScreenshotAsync();

        // The browser's own broken-image icon would change about a quarter of the pixels. The cover draws the
        // initials itself, so only antialiasing may differ.
        double changed = await page.EvaluateAsync<double>("""
            async ([a, b]) => {
              const load = async png => {
                const image = await createImageBitmap(await (await fetch('data:image/png;base64,' + png)).blob());
                const canvas = new OffscreenCanvas(image.width, image.height);
                const context = canvas.getContext('2d');
                context.drawImage(image, 0, 0);
                return context.getImageData(0, 0, image.width, image.height).data;
              };
              const [x, y] = [await load(a), await load(b)];
              let different = 0;
              for (let i = 0; i < x.length; i += 4) {
                if (Math.abs(x[i] - y[i]) + Math.abs(x[i + 1] - y[i + 1]) + Math.abs(x[i + 2] - y[i + 2]) > 60) different++;
              }
              return different / (x.length / 4);
            }
            """, new[] { Convert.ToBase64String(withBrokenImage), Convert.ToBase64String(initialsOnly) });
        Assert.True(changed < 0.03, $"A failed image changed {changed:P1} of the avatar; the broken-image icon shows. Markup: {markup}");
        // The working image does cover its initials: it is a real image.
        Assert.True(await page.Locator("#avatar-image img").EvaluateAsync<bool>("i => i.complete && i.naturalWidth > 0"));
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheAvatarEdge(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#avatar-initials").EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#avatar-group .fl-avatar").First.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
    }

    [Theory]
    [ModeData]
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