using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The Focus page: FocusAsync on the inputs and the button, called by the host after a render.
public sealed class FocusTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SavingWithAnErrorOnAnotherTabFocusesTheInputOfThatField(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "focus");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator meta = page.Locator("#focus-meta-title");
        await Expect(meta).ToBeHiddenAsync();

        await page.Locator("#focus-reveal-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#focus-reveal-status")).ToHaveTextAsync("Not saved: the meta title is missing.");
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = "SEO" })).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(meta).ToBeVisibleAsync();
        await Expect(meta).ToBeFocusedAsync();
        Assert.Equal("INPUT", await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
        await Expect(meta).ToHaveAccessibleDescriptionAsync("Enter a meta title.");

        await page.Keyboard.TypeAsync("Spring");
        await page.Keyboard.PressAsync("Tab");
        // The render that follows the change asks for no focus: Tab reached the clear action of the field.
        await Expect(page.Locator("#reveal .fl-input:has(> #focus-meta-title) > button.fl-input__action")).ToBeFocusedAsync();
        await page.Locator("#focus-reveal-save").ClickAsync();
        await Expect(page.Locator("#focus-reveal-status")).ToHaveTextAsync("Saved “Spring release” with the meta title “Spring”.");
        await Expect(page.Locator("#focus-reveal-save")).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EachControlFocusesItsNativeElementAndADisabledOneAnswersFalse(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "focus");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        (string Key, string Id, string Tag)[] targets =
        [
            ("text", "focus-text", "INPUT"), ("area", "focus-area", "TEXTAREA"), ("select", "focus-select", "SELECT"),
            ("checkbox", "focus-checkbox", "INPUT"), ("date", "focus-date", "INPUT"), ("time", "focus-time", "INPUT"),
            ("number", "focus-number", "INPUT"), ("combo", "focus-combo", "INPUT"), ("link", "focus-link", "A"),
        ];
        foreach ((string key, string id, string tag) in targets)
        {
            await page.Locator($"#focus-ask-{key}").ClickAsync();
            await Expect(page.Locator("#focus-answer")).ToHaveTextAsync($"{key}: true");
            await Expect(page.Locator($"#{id}")).ToBeFocusedAsync();
            Assert.Equal(tag, await page.EvaluateAsync<string>("() => document.activeElement.tagName"));
        }
        await Expect(page.Locator("#focus-combo")).ToHaveAttributeAsync("role", "combobox");

        ILocator ask = page.Locator("#focus-ask-disabled");
        await ask.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#focus-answer")).ToHaveTextAsync("disabled: false");
        await Expect(ask).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task WhenAnActionLeavesTheHostFocusesANamedSurvivor(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "focus");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator status = page.Locator("#focus-survivor-status");

        await page.Locator("#focus-archive-beta").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(status).ToHaveTextAsync("Archived Beta. The old button answered false; focus moved to Archive Gamma: true.");
        await Expect(page.Locator("#focus-archive-gamma")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Space");
        await Expect(status).ToHaveTextAsync("Archived Gamma. The old button answered false; focus moved to Archive Alpha: true.");
        await Expect(page.Locator("#focus-archive-alpha")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(status).ToHaveTextAsync("Archived Alpha. The old button answered false; focus moved to Add a row: true.");
        await Expect(page.Locator("#focus-add")).ToBeFocusedAsync();
        await Expect(page.Locator("#focus-rows > li")).ToHaveCountAsync(0);

        await page.Locator("#focus-publish").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#focus-publish")).ToBeDisabledAsync();
        await Expect(status).ToHaveTextAsync("Published. Focus moved to Unpublish: true.");
        await Expect(page.Locator("#focus-unpublish")).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeNothingAsksForFocusAndTheMarkupIsUnchanged(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "focus");
        IPage page = sample.Page;
        await Expect(page.Locator("#focus-reveal-save")).ToBeDisabledAsync();
        await Expect(page.Locator("#focus-ask-text")).ToBeDisabledAsync();
        await Expect(page.Locator("#focus-archive-alpha")).ToBeDisabledAsync();
        await Expect(page.Locator("#focus-answer")).ToHaveTextAsync("none yet");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => [...document.querySelectorAll('main *')].filter(e => [...e.attributes].some(a => a.name.startsWith('_bl_'))).length"));
        // The jump link of a tab still shows its panel without a script of the host.
        await page.GetByRole(AriaRole.Tab, new() { Name = "SEO" }).Or(page.Locator("#focus-tabs a", new() { HasText = "SEO" })).First.ClickAsync();
        await Expect(page.Locator("#focus-meta-title")).ToBeVisibleAsync();
    }
}
