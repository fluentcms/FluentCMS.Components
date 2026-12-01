using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SelectTests(GalleryFixture gallery)
{
    private const string Path = "select";
    private const string Language = "#select-locale";
    private const string Binding = "#select-binding";

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativeSelectedOptionAndKeyboardChoiceReachTheReceiverWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator field = page.Locator(Language);
        await Expect(field).ToHaveValueAsync("en", new() { Timeout = 3000 });
        await Expect(field.Locator("option[selected][value=en]")).ToHaveCountAsync(1);
        await Expect(page.Locator("#select-city optgroup[label=Europe] option[selected]")).ToHaveTextAsync("Lisbon");
        await Expect(page.Locator("select[name=fallback_locale]")).ToHaveValueAsync("fr & en");
        await Expect(page.Locator("select[name=billing_locale]")).ToBeDisabledAsync();
        await FieldIdentity.AssertAsync(page);

        KeyboardDriver keys = page.Keys();
        await keys.TabToAsync(Language);
        await keys.AssertFocusNameAsync("Default language");
        await keys.PressAsync("ArrowDown");
        await Expect(field).ToHaveValueAsync("fr");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Language fallback");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#select-save"); // Disabled billing select is skipped.

        var response = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), IsFormPost);
        Assert.True(response.Ok);
        var form = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("fr", form["Settings.Locale"]);
        Assert.Equal("fr & en", form["fallback_locale"]);
        Assert.True(response.Request.PostData?.Contains("fallback_locale=fr+%26+en", StringComparison.Ordinal) == true);
        Assert.Null(form["billing_locale"]);
        await Expect(page.Locator("#select-saved")).ToHaveTextAsync("Saved. Language: fr. Fallback: fr & en.");
        await Expect(field.Locator("option[selected][value=fr]")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EmptyChoiceStopsNativeSaveAndPostsAnErrorWhenSentToServer(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator field = page.Locator(Language);
        await field.PressAsync("Home");
        await Expect(field).ToHaveValueAsync("");
        Assert.True(await field.EvaluateAsync<bool>("el => el.validity.valueMissing"));
        await page.Locator("#select-save").ClickAsync();
        await Expect(field).ToBeFocusedAsync();
        await Expect(page.Locator("#select-saved")).ToHaveCountAsync(0);

        var response = await page.RunAndWaitForResponseAsync(() => page.Locator("#select-server-check").ClickAsync(), IsFormPost);
        Assert.True(response.Ok);
        Assert.Equal("", HttpUtility.ParseQueryString(response.Request.PostData ?? "")["Settings.Locale"]);
        await Expect(field).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(field).ToHaveAttributeAsync("aria-describedby", "select-locale__error select-locale__help select-language-policy");
        await Expect(field.Locator("option[selected][value='']")).ToHaveCountAsync(1);
        await Expect(page.Locator("#select-locale__error")).ToHaveTextAsync("Choose a default language.");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task KeyboardChangesTheBoundValueAndHostRerendersRetainTheAccessibleName(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAndAssertPaintChangeAsync(Binding, -1, page.Locator(".fl-select:has(> #select-binding)"));
        await keys.AssertFocusNameAsync("Project role");
        ILocator binding = page.Locator(Binding);
        await Expect(binding.Locator("option[value=owner]")).ToBeDisabledAsync();
        await keys.PressAsync("ArrowUp");
        await Expect(page.Locator("#select-current")).ToHaveTextAsync("administrator");
        await Expect(binding).ToHaveValueAsync("administrator");
        await keys.PressAsync("ArrowUp"); // Owner is disabled; the next available choice is the empty prompt.
        await Expect(page.Locator("#select-current")).ToHaveTextAsync("(none)");
        await Expect(binding).ToHaveValueAsync("");

        await page.Locator("#select-set-viewer").ClickAsync();
        await Expect(binding).ToHaveValueAsync("viewer");
        await Expect(binding).ToHaveAccessibleNameAsync("Project role");
        await page.Locator("#select-set-old").ClickAsync();
        await Expect(page.Locator("#select-current")).ToHaveTextAsync("retired");
        await Expect(binding).ToHaveValueAsync("");
        Assert.Equal("", await binding.EvaluateAsync<string>("el => new FormData(el.form).get(el.name)"));
        await Expect(binding).ToHaveAccessibleNameAsync("Project role");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveValidationClearsAfterTheChoiceChanges(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator field = page.Locator(Language);
        await field.PressAsync("Home");
        await page.Locator("#select-server-check").ClickAsync();
        await Expect(field).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#select-locale__error")).ToHaveTextAsync("Choose a default language.");
        await FieldIdentity.AssertAsync(page);

        await field.PressAsync("ArrowDown");
        await Expect(field).ToHaveValueAsync("en");
        await Expect(page.Locator("#select-locale__error")).ToHaveCountAsync(0);
        await Expect(field).ToHaveAttributeAsync("aria-describedby", "select-locale__help select-language-policy");
        Assert.Null(await field.GetAttributeAsync("aria-invalid"));
        await page.Locator("#select-save").ClickAsync();
        await Expect(page.Locator("#select-saved")).ToHaveTextAsync("Saved. Language: en. Fallback: fr & en.");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task BothDensitiesReflowAndKeepNativeTargetsAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path,
                new() { Density = density, Theme = "dark", Direction = "rtl", Width = 320 });
            IPage page = sample.Page;
            var geometry = await page.Locator("main select").EvaluateAllAsync<string[]>("""
                els => els.flatMap(el => {
                  const r = el.getBoundingClientRect();
                  const arrow = el.nextElementSibling;
                  return r.width >= 24 && r.height >= 24 && getComputedStyle(arrow).pointerEvents === 'none' &&
                    arrow.getBoundingClientRect().left < r.left + r.width / 2 ? [] : [`${el.name}: ${r.width} x ${r.height}`];
                })
                """);
            Assert.Empty(geometry);
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await FieldIdentity.AssertAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task KeyboardFocusRemainsVisibleInForcedColorsAndSelectionDoesNotMoveTheBox(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        // Forced colors can paint the border and the outline the same color. Sample the outline's outer pixel.
        await keys.TabToAndAssertPaintChangeAsync(Binding, -1, page.Locator(".fl-select:has(> #select-binding)"));
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("ArrowDown");
            await Expect(page.Locator(Binding)).ToHaveValueAsync("viewer");
        });
    }

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode)
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}");
        IResponse? response = await page.GotoAsync(address.AbsoluteUri);
        Assert.True(response?.Ok);
        // The HTML parser would hide a duplicate attribute in the DOM.
        Assert.DoesNotContain(" selected selected", await response!.TextAsync(), StringComparison.Ordinal);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        return page;
    }

    private static bool IsFormPost(IResponse response) => response.Request.Method == "POST" && new Uri(response.Url).AbsolutePath.EndsWith("/select", StringComparison.Ordinal);
}
