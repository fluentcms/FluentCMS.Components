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
        ILocator failed = page.Locator("#avatar-failed");
        ILocator working = page.Locator("#avatar-image");
        await failed.ScrollIntoViewIfNeededAsync();
        // The server answers for the missing file, and the page has had time to act on its own request for it.
        Assert.Equal(404, await page.EvaluateAsync<int>("async () => (await fetch('/missing-avatar.png')).status"));
        await page.WaitForTimeoutAsync(1000);
        await Expect(failed).ToHaveTextAsync("PN");

        byte[] failedPixels = await failed.ScreenshotAsync();
        byte[] workingPixels = await working.ScreenshotAsync();
        await failed.Locator(".fl-avatar__image").EvaluateAsync("image => image.remove()");
        await working.Locator(".fl-avatar__image").EvaluateAsync("image => image.remove()");
        byte[] failedInitialsOnly = await failed.ScreenshotAsync();
        byte[] workingInitialsOnly = await working.ScreenshotAsync();

        double failedChange = await ChangedFractionAsync(page, failedPixels, failedInitialsOnly);
        // Positive control: the same comparison does see a working image painting over its initials.
        double workingChange = await ChangedFractionAsync(page, workingPixels, workingInitialsOnly);
        Evidence(page, "failed-avatar", failedPixels, failedInitialsOnly, workingPixels, failedChange, workingChange);

        Assert.True(workingChange > 0.2, $"The comparison did not see the working image ({workingChange:P1} changed), so it proves nothing.");
        Assert.True(failedChange < 0.001, $"A failed image changed {failedChange:P1} of the avatar: something is painted over the initials.");
    }

    private static async Task<double> ChangedFractionAsync(IPage page, byte[] first, byte[] second) =>
        await page.EvaluateAsync<double>("""
            async ([a, b]) => {
              const load = async png => {
                const image = await createImageBitmap(await (await fetch('data:image/png;base64,' + png)).blob());
                const canvas = Object.assign(document.createElement('canvas'), {width: image.width, height: image.height});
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
            """, new[] { Convert.ToBase64String(first), Convert.ToBase64String(second) });

    // With FLUENTCMS_EVIDENCE set, the pixels that were compared are kept for a person to look at.
    private static void Evidence(IPage page, string name, byte[] failed, byte[] initialsOnly, byte[] working, double failedChange, double workingChange)
    {
        if (Environment.GetEnvironmentVariable("FLUENTCMS_EVIDENCE") is not { Length: > 0 } folder)
        {
            return;
        }

        string engine = page.Context.Browser?.BrowserType.Name ?? "unknown";
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, $"{name}-{engine}-failed-image.png"), failed);
        File.WriteAllBytes(Path.Combine(folder, $"{name}-{engine}-initials-only.png"), initialsOnly);
        File.WriteAllBytes(Path.Combine(folder, $"{name}-{engine}-working-image.png"), working);
        File.AppendAllText(Path.Combine(folder, $"{name}.txt"), $"{engine} {page.Url}: failed changed {failedChange:P2}, working changed {workingChange:P2}{Environment.NewLine}");
    }

    [Theory]
    [ModeData]
    public async Task ForcedColoursKeepTheAvatarEdge(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        Assert.SkipUnless(await page.EvaluateAsync<bool>("() => matchMedia('(forced-colors: active)').matches"), $"{page.Context.Browser?.BrowserType.Name} does not emulate forced colours.");
        // WebKit matches the media query but keeps the author colour, a transparent border, in computed style.
        Assert.SkipWhen(page.Context.Browser?.BrowserType.Name == "webkit", "WebKit does not apply forced colours to borders.");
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
