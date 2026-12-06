using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SliderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task TheKeysMoveTheValueAndTheValueBesideItFollows(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "slider");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator across = page.Locator("#slider-focal-x");
        ILocator shown = page.Locator(".fl-slider:has(> #slider-focal-x) > .fl-slider__value");
        await Expect(across).ToHaveAccessibleNameAsync("Focal point, across");
        await Expect(across).ToHaveAttributeAsync("aria-valuetext", "50 per cent");

        // Back from the slider after it, with the keyboard alone.
        await page.Locator("#slider-focal-y").FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(across).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(across).ToHaveValueAsync("51");
        await Expect(shown).ToHaveTextAsync("51");
        await page.Keyboard.PressAsync("End");
        await Expect(across).ToHaveValueAsync("100");
        await Expect(shown).ToHaveTextAsync("100");
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(across).ToHaveValueAsync("1");
        await Expect(shown).ToHaveTextAsync("1");

        if (mode.IsInteractive())
        {
            await Expect(across).ToHaveAttributeAsync("aria-valuetext", "1 per cent");
            await Expect(page.Locator("#slider-focal-value")).ToHaveTextAsync("1, 30");
        }
        else
        {
            // No .NET runs: the text rendered for 50 would be wrong, so the number is read instead.
            await Expect(across).Not.ToHaveAttributeAsync("aria-valuetext", "50 per cent");
            await Expect(page.Locator("#slider-focal-value")).ToHaveTextAsync("50, 30");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutScriptTheFormPostsTheValueAndTheReadOnlyValue(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, Locale = "fr-FR" });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/slider");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("#slider-width")).ToBeDisabledAsync();

        await page.Locator("#slider-quality").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        var posted = await SubmitAsync(page);
        Assert.Equal(("0", "1280"), (posted["Image.Quality"], posted["Image.Width"]));
        await Expect(page.Locator("#slider-quality")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#slider-quality")).ToHaveAccessibleDescriptionAsync("Choose a quality of at least 30. Higher is sharper and larger.");
        await Expect(page.Locator("#slider-saved")).ToHaveCountAsync(0);

        await page.Locator("#slider-quality").FocusAsync();
        await page.Keyboard.PressAsync("End");
        posted = await SubmitAsync(page);
        Assert.Equal(("100", "1280"), (posted["Image.Quality"], posted["Image.Width"]));
        await Expect(page.Locator("#slider-saved")).ToHaveTextAsync("Saved. Quality 100, width 1280 px.");
        await Expect(page.Locator("#slider-quality")).ToHaveValueAsync("100");
    }

    private static async Task<System.Collections.Specialized.NameValueCollection> SubmitAsync(IPage page)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#slider-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        var posted = HttpUtility.ParseQueryString(response.Request.PostData!);
        Assert.Equal("slider-image", posted["_handler"]);
        return posted;
    }
}
