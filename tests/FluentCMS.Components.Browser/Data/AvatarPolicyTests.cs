using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// The policy a strict host sets: no inline style of any kind and pictures from the same origin only. The pages run
// with JavaScript off, so only the markup and the stylesheet of the library are at work.
public sealed class AvatarPolicyTests(GalleryFixture gallery)
{
    private const string Policy = "style-src 'self'; style-src-attr 'none'; img-src 'self'";

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task PhotosPaintAndAFailedPhotoLeavesReadableInitialsUnderAStrictPolicyWithoutScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, ViewportSize = new() { Width = 1280, Height = 900 } });
        // Only the document gets the policy header; everything else goes to the server untouched.
        await context.RouteAsync("**/*", async route =>
        {
            if (route.Request.ResourceType != "document")
            {
                await route.ContinueAsync();
                return;
            }

            IAPIResponse response = await route.FetchAsync();
            Dictionary<string, string> headers = new(response.Headers, StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Security-Policy"] = Policy,
            };
            await route.FulfillAsync(new() { Response = response, Headers = headers });
        });        IPage page = await context.NewPageAsync();
        List<string> violations = [];
        page.Console += (_, message) =>
        {
            // The page icon of the gallery is a data: address and is not an avatar; every other refusal counts.
            if (message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase) && !message.Text.Contains("data:,", StringComparison.Ordinal))
            {
                violations.Add(message.Text);
            }
        };
        IResponse? opened = await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/avatar").AbsoluteUri);
        Assert.NotNull(opened);
        Assert.True(opened.Ok);
        Assert.Contains("img-src 'self'", await opened.HeaderValueAsync("content-security-policy") ?? "", StringComparison.Ordinal);
        await page.WaitForLoadStateAsync(LoadState.Load);
        // The page has asked for both pictures; the missing one is answered by the server.
        await page.WaitForTimeoutAsync(1500);

        // A plain initials avatar, a photo that loads and a photo that fails.
        ILocator initials = page.Locator("#avatar-initials");
        ILocator photo = page.Locator("#avatar-image");
        ILocator failed = page.Locator("#avatar-failed");
        await Expect(initials).ToHaveTextAsync("JW");
        await Expect(failed).ToHaveTextAsync("PN");

        byte[] initialsPng = await initials.ScreenshotAsync();
        byte[] photoPng = await photo.ScreenshotAsync();
        byte[] failedPng = await failed.ScreenshotAsync();
        await photo.Locator(".fl-avatar__image").EvaluateAsync("el => el.remove()");
        await failed.Locator(".fl-avatar__image").EvaluateAsync("el => el.remove()");
        byte[] photoInitialsOnly = await photo.ScreenshotAsync();
        byte[] failedInitialsOnly = await failed.ScreenshotAsync();

        // The pixels are read in a page of their own, since a page without script and under a policy cannot decode them.
        await using GalleryPage scratch = await gallery.OpenBlankAsync("");
        AvatarPixels.Result loaded = await AvatarPixels.CompareAsync(scratch.Page, photoPng, photoInitialsOnly);
        AvatarPixels.Result broken = await AvatarPixels.CompareAsync(scratch.Page, failedPng, failedInitialsOnly);
        AvatarPixels.Keep(page, "policy-initials", mode, "plain", initialsPng);
        AvatarPixels.Keep(page, "policy-photo", mode, "loaded", photoPng);
        AvatarPixels.Keep(page, "policy-photo", mode, "initials-only", photoInitialsOnly);
        AvatarPixels.Keep(page, "policy-photo", mode, "failed", failedPng);
        AvatarPixels.Note(page, "policy", mode, $"loaded: changed {loaded.Changed:P1}, top pixel {string.Join(',', loaded.TopCenter)}; failed: initials kept {broken.InitialsKept:P1} of {broken.InitialsPixels} px, changed {broken.Changed:P1}; violations {violations.Count}");

        // WebKit also logs "Refused to apply a stylesheet" for the three same-origin stylesheets and applies them all the same (the
        // avatar is styled, checked below), so those messages are recorded and what the policy refuses of the avatar is judged.
        string[] refused = [.. violations.Where(message => !message.StartsWith("Refused to apply a stylesheet", StringComparison.Ordinal))];
        Assert.True(refused.Length == 0, "The policy refused: " + string.Join(" | ", refused));
        Assert.Empty(await page.Locator("[style]").AllAsync());
        // The stylesheet applied under the policy: the avatar has its category fill.
        Assert.NotEqual("rgba(0, 0, 0, 0)", await initials.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        // The loaded photo covers the initials. The photo is square, so its top band (orange) reaches the top of the avatar.
        Assert.True(loaded.Changed > 0.5, $"The photo painted over only {loaded.Changed:P1} of its avatar under the policy.");
        Assert.True(loaded.TopCenter[0] > 190 && loaded.TopCenter[2] < 140, $"The photo does not reach the top edge: pixel {string.Join(',', loaded.TopCenter)}.");
        // The failed photo may leave a glyph of the browser, but the initials stay readable: they are still painted.
        Assert.True(broken.InitialsPixels > 20, "The comparison found no initials, so it proves nothing.");
        Assert.True(broken.InitialsKept >= 0.9, $"Only {broken.InitialsKept:P1} of the initials is still painted when the photo fails.");

        // The name is announced once, by the avatar. Neither the initials nor the photo is a second name.
        await Expect(photo).ToHaveAccessibleNameAsync("Ada Lindqvist");
        await Expect(failed).ToHaveAccessibleNameAsync("Priya Nair");
        Assert.Equal(0, await failed.GetByRole(AriaRole.Img).CountAsync());
        Assert.Equal(0, await photo.GetByRole(AriaRole.Img).CountAsync());
        await Expect(failed).ToHaveRoleAsync(AriaRole.Img);
    }
}
