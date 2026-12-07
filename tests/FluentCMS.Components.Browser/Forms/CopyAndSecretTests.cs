using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class CopyAndSecretTests(GalleryFixture gallery)
{
    private const string Secret = "cs-2b7e-91d4-c0ffee-5a83";

    // The clipboard is replaced, so that a copy and a refusal are the same in every engine and need no permission.
    private const string FakeClipboard = """
        () => {
          window.copied = [];
          window.refuseCopy = false;
          Object.defineProperty(navigator, 'clipboard', { configurable: true, value: {
            writeText: text => window.refuseCopy ? Promise.reject(new DOMException('Refused', 'NotAllowedError')) : (window.copied.push(text), Promise.resolve()),
          } });
        }
        """;

    [Theory]
    [ModeData]
    public async Task TheKeyboardShowsASecretCopiesItAndSelectsItWhenTheClipboardIsRefused(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        await page.EvaluateAsync(FakeClipboard);

        ILocator box = page.Locator(".fl-input:has(> #input-copy-secret)");
        ILocator input = page.Locator("#input-copy-secret");
        ILocator show = box.GetByRole(AriaRole.Button, new() { Name = "Show value" });
        ILocator copy = box.Locator("button[data-fl-copy]");
        ILocator announced = page.Locator(".fl-toast-region__announcement");
        await Expect(input).ToBeHiddenAsync();
        await Expect(box.Locator(".fl-input__mask")).ToBeVisibleAsync();
        await Expect(box.Locator(".fl-input__mask")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("The value is hidden"));

        await show.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(show).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(input).ToBeVisibleAsync();
        await Expect(input).ToHaveValueAsync(Secret);
        await page.Keyboard.PressAsync("Enter");
        await Expect(show).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(input).ToBeHiddenAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(copy).ToBeFocusedAsync();
        await Expect(copy).ToHaveAccessibleNameAsync("Copy");
        await page.Keyboard.PressAsync("Enter");
        await Expect(copy).ToHaveAttributeAsync("data-fl-copied", "Copy");
        Assert.Equal([Secret], await page.EvaluateAsync<string[]>("() => window.copied"));
        await Expect(copy).ToBeFocusedAsync();
        await Expect(input).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            await Expect(announced).ToHaveTextAsync("Copied");
            await Expect(copy).ToHaveAccessibleNameAsync("Copy");
        }
        else
        {
            await Expect(announced).ToHaveCountAsync(0);
            await Expect(copy).ToHaveAccessibleNameAsync("Copied");
        }
        await Expect(copy).Not.ToHaveAttributeAsync("data-fl-copied", new System.Text.RegularExpressions.Regex(".*"), new() { Timeout = 5000 });
        await Expect(copy).ToHaveAccessibleNameAsync("Copy");

        await page.EvaluateAsync("() => { window.refuseCopy = true; }");
        await page.Keyboard.PressAsync("Enter");
        await Expect(show).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(input).ToBeFocusedAsync();
        Assert.Equal([0, Secret.Length], await input.EvaluateAsync<int[]>("input => [input.selectionStart, input.selectionEnd]"));
        if (mode.IsInteractive())
        {
            await Expect(announced.Last).ToHaveTextAsync("Could not copy. Select the value and copy it by hand.");
        }
    }

    [Fact]
    public async Task WithScriptingOffTheSecretsShowAndTheButtonsAreLeftOut()
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        foreach ((string route, string control) in new[] { ("text-input", "#input-copy-secret"), ("text-area", "#area-copy-secret") })
        {
            Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{RenderMode.Static.Segment()}/{route}").AbsoluteUri))?.Ok);
            ILocator value = page.Locator(control);
            await Expect(value).ToBeVisibleAsync();
            await Expect(value).ToHaveValueAsync(new System.Text.RegularExpressions.Regex(".+"));
            ILocator box = value.Locator("xpath=..");
            await Expect(box.Locator(":is(.fl-input__mask, .fl-textarea-box__mask)")).ToBeHiddenAsync();
            await Expect(box.Locator("button[data-fl-copy]")).ToBeHiddenAsync();
            await Expect(box.Locator("button[data-fl-secret]")).ToBeHiddenAsync();
        }
    }
}
