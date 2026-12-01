using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The "Updating while typing" specimen of the Field page: UpdateOnInput, AdvisoryMaxLength and a keyboard save.
public sealed class LiveTextTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AKeyboardSaveGetsTheTextAsTypedAndLeavingTheFieldSendsNothingMore(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator slug = page.Locator("#live-slug");
        ILocator heard = page.Locator("#live-heard");

        await slug.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await slug.PressSequentiallyAsync("-26");
        await Expect(heard).ToHaveTextAsync("3");
        await page.Locator("#live-summary").FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Backspace");
        await page.Locator("#live-summary").PressSequentiallyAsync("Line one");
        await page.Keyboard.PressAsync("Enter");
        await page.Locator("#live-summary").PressSequentiallyAsync("two");

        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToHaveTextAsync("Saved. Slug “news-26”, code “A1”, summary “Line one\ntwo”.");
        await Expect(page.Locator("#live-summary")).ToBeFocusedAsync();

        // Leaving the field raises change, which the live binding does not listen to.
        await page.Keyboard.PressAsync("Tab");
        await slug.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(heard).ToHaveTextAsync("3");

        // Clear by selecting all, then type again: the save reads the latest text each time.
        await slug.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Delete");
        await Expect(heard).ToHaveTextAsync("4");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToContainTextAsync("Slug “”");
        await slug.PressSequentiallyAsync("x");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToContainTextAsync("Slug “x”");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task WithoutAnEditFormTheShortcutSavesTheReplyAsTyped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator note = page.Locator("#live-note");
        await note.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await note.PressSequentiallyAsync(" two");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-note-saved")).ToHaveTextAsync("Saved. Reply “Draft two”.");
        await Expect(note).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APasteOverAnAdvisoryLimitStaysWholeAndSaysByHowMuch(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "The paste reads the real clipboard, which only Chromium lets a test write and read here.");
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        await page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await page.EvaluateAsync("() => navigator.clipboard.writeText('abcdef')");

        ILocator slug = page.Locator("#live-slug");
        ILocator meta = page.Locator("#live-slug__meta");
        await slug.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("ControlOrMeta+v");
        await Expect(slug).ToHaveValueAsync("abcdef");
        await Expect(meta).ToHaveTextAsync("6 / 5 (1 over the limit)");
        await Expect(meta).ToHaveClassAsync("fl-field__meta fl-field__meta--over");
        await Expect(meta.Locator(".fl-visually-hidden")).ToHaveCSSAsync("position", "absolute");
        await Expect(slug).ToHaveAccessibleDescriptionAsync("Advisory limit of 5. 6 / 5 (1 over the limit)");
        await Expect(meta).Not.ToHaveAttributeAsync("aria-live", new System.Text.RegularExpressions.Regex(".*"));
        await Expect(slug).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToContainTextAsync("Slug “abcdef”");

        await page.Keyboard.PressAsync("Backspace");
        await Expect(meta).ToHaveTextAsync("5 / 5");
        await Expect(meta).ToHaveClassAsync("fl-field__meta");

        // The native limit still stops a paste and typing past it.
        ILocator code = page.Locator("#live-code");
        await code.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("ControlOrMeta+v");
        await Expect(code).ToHaveValueAsync("abcde");
        await code.PressSequentiallyAsync("g");
        await Expect(code).ToHaveValueAsync("abcde");
        await Expect(page.Locator("#live-code__meta")).ToHaveTextAsync("5 / 5");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToContainTextAsync("code “abcde”");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnUnfinishedCompositionIsHeldBackAndTheFinishedTextArrivesOnce(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "The composition is driven through the Chrome DevTools Protocol.");
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator slug = page.Locator("#live-slug");
        ILocator heard = page.Locator("#live-heard");
        await slug.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Delete");
        await Expect(heard).ToHaveTextAsync("1");

        ICDPSession session = await page.Context.NewCDPSessionAsync(page);
        foreach (string step in new[] { "k", "か", "かn", "かな" })
        {
            await session.SendAsync("Input.imeSetComposition", new Dictionary<string, object>
            {
                ["text"] = step, ["selectionStart"] = step.Length, ["selectionEnd"] = step.Length,
            });
        }
        await Expect(slug).ToHaveValueAsync("かな");
        // A save in the middle of the composition still has the last finished value.
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 300))");
        await Expect(heard).ToHaveTextAsync("1");

        await session.SendAsync("Input.insertText", new Dictionary<string, object> { ["text"] = "仮名" });
        await Expect(slug).ToHaveValueAsync("仮名");
        await Expect(heard).ToHaveTextAsync("2");
        await page.Keyboard.PressAsync("ControlOrMeta+s");
        await Expect(page.Locator("#live-saved")).ToContainTextAsync("Slug “仮名”");
        await Expect(page.Locator("#live-slug__meta")).ToHaveTextAsync("2 / 5");
        await page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 300))");
        await Expect(heard).ToHaveTextAsync("2");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeTheShortcutPostsTheNativeValueAndNothingClaimsToUpdate(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        ILocator slug = page.Locator("#live-slug");
        await slug.FillAsync("abcdef");
        await Expect(page.Locator("#live-slug__meta")).ToHaveTextAsync("4 / 5");
        await Expect(page.Locator("#live-heard")).ToHaveTextAsync("0");
        await Expect(page.Locator("#live-note-save")).ToBeDisabledAsync();

        IResponse response = await page.RunAndWaitForResponseAsync(
            () => slug.PressAsync("ControlOrMeta+s"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        await Expect(page.Locator("#live-saved")).ToHaveTextAsync("Saved. Slug “abcdef”, code “A1”, summary “Spring launch”.");
        await Expect(page.Locator("#live-slug")).ToHaveValueAsync("abcdef");
        await Expect(page.Locator("#live-slug__meta")).ToHaveTextAsync("6 / 5 (1 over the limit)");
    }
}
