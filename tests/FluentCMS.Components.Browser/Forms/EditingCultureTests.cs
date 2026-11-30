using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The editing-culture recipe: an English browser that edits in the formats of the account.
public sealed partial class EditingCultureTests(GalleryFixture gallery)
{
    private static readonly GalleryOptions English = new() { Locale = "en-US" };

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnEnglishBrowserEditsInFrenchFormatsAndTheHostGetsTheIntendedValues(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "editing-culture?formats=fr-FR", English);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        Assert.Equal("en-US", await page.EvaluateAsync<string>("() => navigator.language"));
        ILocator date = page.Locator("#culture-date");
        await Expect(date).ToHaveValueAsync("14/03/2026");

        await date.FillAsync("31/12/2026");
        await page.Keyboard.PressAsync("Tab");
        await Expect(date).ToHaveAccessibleDescriptionAsync("Read as jeudi 31 décembre 2026. e.g. 31/12/2026");
        await page.Locator("#culture-time").FillAsync("14:05");
        await page.Locator("#culture-amount").FillAsync("1234,5");
        await page.Locator("#culture-save").ClickAsync();

        await Expect(page.Locator("#culture-status")).ToHaveTextAsync("Saved 2026-12-31, 14:05 and 1234.5.");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2026, 12, 31)");
        await Expect(page.Locator("#culture-typed-time")).ToHaveTextAsync("TimeOnly(14, 5)");
        await Expect(page.Locator("#culture-typed-amount")).ToHaveTextAsync("1234.5m");
        await Expect(page.Locator("#culture-wire-amount")).ToHaveTextAsync("1234.5");
        await Expect(page.Locator("#culture-shown-date")).ToHaveTextAsync("jeudi 31 décembre 2026");
        await Expect(page.Locator("#culture-shown-amount")).ToHaveTextAsync(GroupedFrench());

        // A partial value is kept to correct, described by the error, and does not replace the last one that read.
        await date.FillAsync("31/12/20");
        await page.Keyboard.PressAsync("Tab");
        await Expect(date).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(date).ToHaveAccessibleDescriptionAsync("Enter a date as 31/12/2026. Read as jeudi 31 décembre 2026. e.g. 31/12/2026");
        await Expect(date).ToHaveValueAsync("31/12/20");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2026, 12, 31)");
        await date.FillAsync("31/12/2027");
        await page.Keyboard.PressAsync("Tab");
        await Expect(date).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2027, 12, 31)");

        // Clearing the optional date gives null; clearing the required price is an error and keeps the last price.
        await date.FillAsync("");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("null");
        await Expect(page.Locator("#culture-wire-date")).ToHaveTextAsync("null");
        ILocator amount = page.Locator("#culture-amount");
        await amount.FillAsync("");
        await page.Keyboard.PressAsync("Tab");
        await Expect(amount).ToHaveAccessibleDescriptionAsync("Enter a price. e.g. 1234,5");
        // The field is required, so the browser's own check holds the form back until it has a value.
        await page.Locator("#culture-save").ClickAsync();
        Assert.True(await amount.EvaluateAsync<bool>("el => el.validity.valueMissing"));
        await Expect(page.Locator("#culture-status")).ToHaveCountAsync(0);
        await Expect(page.Locator("#culture-typed-amount")).ToHaveTextAsync("1234.5m");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheSameTextMeansSomethingElseInEnglishFormatsAndIsNeverReadAnotherWay(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "editing-culture?formats=en-US", English);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator date = page.Locator("#culture-date");
        ILocator amount = page.Locator("#culture-amount");
        await Expect(date).ToHaveValueAsync("03/14/2026");

        await amount.FillAsync("1234,5");
        await page.Keyboard.PressAsync("Tab");
        await Expect(amount).ToHaveAccessibleDescriptionAsync("Enter a price as 1234.5, with no thousands separator. e.g. 1234.5");
        await Expect(page.Locator("#culture-typed-amount")).ToHaveTextAsync("19.9m");

        await date.FillAsync("31/12/2026");
        await page.Keyboard.PressAsync("Tab");
        await Expect(date).ToHaveAccessibleDescriptionAsync(new Regex("^Enter a date as 12/31/2026\\."));
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2026, 3, 14)");

        await date.FillAsync("01/02/2026");
        await page.Keyboard.PressAsync("Tab");
        await Expect(date).ToHaveAccessibleDescriptionAsync("Read as Friday, January 2, 2026. e.g. 12/31/2026");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2026, 1, 2)");

        // The same day in the French formats is written the other way round.
        await page.Locator("#culture-switch a", new() { HasText = "French (France)" }).ClickAsync();
        await Expect(date).ToHaveValueAsync("02/01/2026");
        await Expect(date).ToHaveAccessibleDescriptionAsync("Read as vendredi 2 janvier 2026. e.g. 31/12/2026");
        await Expect(amount).ToHaveValueAsync("19,9");
        await Expect(page.Locator("#culture-typed-date")).ToHaveTextAsync("DateOnly(2026, 1, 2)");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AStaticFormPostsTheTextAndTheServerReadsItInTheAccountFormats(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "editing-culture?formats=fr-FR", English);
        IPage page = sample.Page;
        await page.Locator("#culture-date").FillAsync("01/02/2026");
        await page.Locator("#culture-time").FillAsync("14:05");
        await page.Locator("#culture-amount").FillAsync("1234,5");
        await SubmitAsync(page);
        await Expect(page.Locator("#culture-status")).ToHaveTextAsync("Saved 2026-02-01, 14:05 and 1234.5.");
        await Expect(page.Locator("#culture-date")).ToHaveAccessibleDescriptionAsync("Read as dimanche 1 février 2026. e.g. 31/12/2026");
        Assert.Contains("formats=fr-FR", page.Url, StringComparison.Ordinal);

        await page.Locator("#culture-amount").FillAsync("1.234,5");
        await SubmitAsync(page);
        await Expect(page.Locator("#culture-status")).ToHaveTextAsync("Not saved: correct the fields with an error.");
        await Expect(page.Locator("#culture-amount")).ToHaveValueAsync("1.234,5");
        await Expect(page.Locator("#culture-amount")).ToHaveAttributeAsync("aria-invalid", "true");
    }

    private static async Task SubmitAsync(IPage page)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#culture-save").ClickAsync(),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
    }

    // French groups digits with a narrow no-break space, which ICU and NLS write differently.
    [GeneratedRegex("^1[\\u202F\\u00A0 ]234,50 EUR$")]
    private static partial Regex GroupedFrench();
}
