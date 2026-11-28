using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// The policy a strict host sets: no inline style of any kind and pictures from the same origin only. The pixels are
// judged on a page with JavaScript off, so only the markup and the stylesheet of the library are at work. What the
// browser refuses is read from the events it raises (securitypolicyviolation) on a second load of the same page.
public sealed class AvatarPolicyTests(GalleryFixture gallery)
{
    private const string Policy = "style-src 'self'; style-src-attr 'none'; img-src 'self'";

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task PhotosPaintAndAFailedPhotoLeavesReadableInitialsUnderAStrictPolicyWithoutScript(RenderMode mode)
    {
        await using IBrowserContext context = await NewContextAsync(javaScript: false);
        IPage page = await context.NewPageAsync();
        // Console messages of the browser are kept as evidence next to the events of the second test.
        int stylesheetRefusals = 0;
        page.Console += (_, message) =>
        {
            AvatarPixels.Note(page, "policy-console", mode, message.Type + ": " + message.Text);
            if (message.Text.Contains("Refused to apply a stylesheet", StringComparison.Ordinal))
            {
                stylesheetRefusals++;
            }
        };
        IResponse? opened = await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/avatar").AbsoluteUri);
        Assert.NotNull(opened);
        Assert.True(opened.Ok);
        Assert.Contains("style-src-attr 'none'", await opened.HeaderValueAsync("content-security-policy") ?? "", StringComparison.Ordinal);
        await SettledAsync(page);

        // A plain initials avatar, a photo that loads and a photo that fails.
        ILocator initials = page.Locator("#avatar-initials");
        ILocator photo = page.Locator("#avatar-image");
        ILocator failed = page.Locator("#avatar-failed");
        await Expect(initials).ToHaveTextAsync("JW");
        await Expect(failed).ToHaveTextAsync("PN");
        Assert.Empty(await page.Locator("[style]").AllAsync());
        // The stylesheet applied under the policy: the avatar has its category fill.
        Assert.NotEqual("rgba(0, 0, 0, 0)", await initials.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));

        // Nothing has refused a stylesheet of the page. (Playwright puts a stylesheet of its own into the page for each
        // screenshot, and WebKit reports that one as refused, once for each screenshot below: five.)
        Assert.Equal(0, stylesheetRefusals);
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
        AvatarPixels.Note(page, "policy", mode, $"loaded: changed {loaded.Changed:P1}, top pixel {string.Join(',', loaded.TopCenter)}; failed: initials kept {broken.InitialsKept:P1} of {broken.InitialsPixels} px, changed {broken.Changed:P1}");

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

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheBrowserRefusesNothingOfTheAvatarsUnderTheStrictPolicy(RenderMode mode)
    {
        await using IBrowserContext context = await NewContextAsync(javaScript: true);
        // The listener is in place before any script of the page, and sees what the browser itself refuses.
        await context.AddInitScriptAsync("""
            window.__refusals = [];
            document.addEventListener('securitypolicyviolation', event => window.__refusals.push(
              [event.effectiveDirective, event.blockedURI, event.disposition, event.sample].join(' | ')));
            """);
        IPage page = await context.NewPageAsync();
        IResponse? opened = await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/avatar").AbsoluteUri);
        Assert.NotNull(opened);
        Assert.True(opened.Ok);
        await SettledAsync(page);

        // The control: an inline style written by script is refused by this very policy, so the listener works and the
        // policy is the one that was set.
        await page.EvaluateAsync("() => document.body.appendChild(document.createElement('i')).setAttribute('style', 'color: red')");
        await page.WaitForFunctionAsync("() => window.__refusals.some(entry => entry.startsWith('style-src-attr'))");

        string[] refusals = await page.EvaluateAsync<string[]>("() => window.__refusals");
        foreach (string refusal in refusals)
        {
            AvatarPixels.Note(page, "policy-refusals", mode, refusal);
        }

        // Besides the control, the page icon of the gallery (a data: address) is the only thing refused. Nothing is a
        // refusal of a stylesheet, an inline style or a picture of an avatar.
        string[] others = [.. refusals.Where(refusal => !refusal.StartsWith("style-src-attr | inline", StringComparison.Ordinal)
            && !refusal.Contains("| data", StringComparison.Ordinal))];
        Assert.True(others.Length == 0, "The policy refused: " + string.Join(" || ", others));
        Assert.Single(refusals, refusal => refusal.StartsWith("style-src-attr", StringComparison.Ordinal));
        Assert.Equal(1, await page.Locator("[style]").CountAsync());
    }

    private async Task<IBrowserContext> NewContextAsync(bool javaScript)
    {
        IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = javaScript, ViewportSize = new() { Width = 1280, Height = 900 } });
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
        });
        return context;
    }

    // The browser has finished with both photos: the one that loaded has a size, the one that failed has none.
    private static Task<IJSHandle> SettledAsync(IPage page) => page.WaitForFunctionAsync("""
        () => {
          const [loaded, broken] = ['#avatar-image', '#avatar-failed'].map(id => document.querySelector(id + ' img.fl-avatar__image'));
          return loaded.complete && loaded.naturalWidth > 0 && broken.complete && broken.naturalWidth === 0;
        }
        """);
}
