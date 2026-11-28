using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class TemporalTests(GalleryFixture gallery)
{
    private const string Path = "date-time";
    private const string Start = "#temporal-start";
    private const string LiveTime = "#temporal-live-time";
    private const string LiveLocal = "#temporal-live-local";

    [Theory]
    [ModeData]
    public async Task NativeIndicatorsDoNotUseBlockedImageData(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var blocked = new System.Collections.Concurrent.ConcurrentQueue<string>();
        page.Console += (_, message) =>
        {
            if (message.Text.Contains("data:image/svg+xml", StringComparison.Ordinal) &&
                message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase))
            {
                blocked.Enqueue(message.Text);
            }
        };
        await GoToStrictAsync(page, mode);
        await Expect(page.Locator("#temporal-sample-date")).ToHaveValueAsync("2026-11-24");
        await Expect(page.Locator("#temporal-sample-time")).ToHaveValueAsync("09:30");
        await Expect(page.Locator("#temporal-sample-date")).ToHaveCSSAsync("font-variant-numeric", "tabular-nums");
        await Expect(page.Locator("#temporal-sample-time")).ToHaveCSSAsync("font-variant-numeric", "tabular-nums");
        // Painting the inputs forces browser-specific indicator mask loads.
        await page.Locator("#date-input .gallery-demo").ScreenshotAsync();
        await page.Locator("#time-input .gallery-demo").ScreenshotAsync();
        Assert.Empty(blocked);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task PostsInvariantValuesAndReturnsTheTypedModelWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, Locale = "fr-FR" });
        IPage page = await context.NewPageAsync();
        await GoToStrictAsync(page, mode);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        await Expect(page.Locator(Start)).ToHaveValueAsync("2026-11-24");
        await page.Locator(Start).FillAsync("2026-12-02");
        await page.Locator("#temporal-end").FillAsync("2026-12-05");
        await page.Locator("#temporal-reminder").FillAsync("2026-12-02T18:35");
        await page.Locator("#temporal-quiet").FillAsync("09:30:15");
        await Expect(page.Locator("#temporal-audit")).ToHaveAttributeAsync("readonly", "");
        await Expect(page.Locator("#temporal-locked")).ToBeDisabledAsync();

        var form = await PostAsync(page, "#temporal-save");
        Assert.Equal("2026-12-02", form["Settings.Start"]);
        Assert.Equal("2026-12-05", form["Settings.End"]);
        Assert.Equal("2026-12-02T18:35", form["Settings.Reminder"]);
        Assert.Equal("09:30:15", form["Settings.QuietTime"]);
        Assert.Equal("2026-11-26", form["audit_date"]);
        Assert.Null(form["preset_time"]);
        await Expect(page.Locator("#temporal-saved")).ToHaveTextAsync(
            "Saved. Start: 2026-12-02. End: 2026-12-05. Local: 2026-12-02T18:35:00 (Unspecified). Time: 09:30:15. Audit: 2026-11-26.");
        await FieldIdentity.AssertAsync(page);

        await ClearOptionalTemporalAsync(page, "temporal-end");
        await ClearOptionalTemporalAsync(page, "temporal-quiet");
        ILocator save = page.Locator("#temporal-save");
        if (!await save.EvaluateAsync<bool>("el => el === document.activeElement"))
        {
            await page.Keys().TabToAsync("#temporal-save", maxPresses: 40);
        }
        await Expect(save).ToBeFocusedAsync();
        form = await PostAsync(page, "#temporal-save", keyboard: true);
        Assert.Equal("", form["Settings.End"]);
        Assert.Equal("", form["Settings.QuietTime"]);
        await Expect(page.Locator("#temporal-saved")).ToHaveTextAsync(
            "Saved. Start: 2026-12-02. End: (empty). Local: 2026-12-02T18:35:00 (Unspecified). Time: (empty). Audit: 2026-11-26.");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativeConstraintsAndServerValidationBothRejectInvalidValues(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        await GoToStrictAsync(page, mode);
        ILocator field = page.Locator(Start);
        await field.FillAsync("");
        Assert.True(await field.EvaluateAsync<bool>("el => el.validity.valueMissing"));
        await page.Locator("#temporal-save").ClickAsync();
        await Expect(field).ToBeFocusedAsync();
        await Expect(page.Locator("#temporal-saved")).ToHaveCountAsync(0);
        var posted = await PostAsync(page, "#temporal-check");
        Assert.Equal("", posted["Settings.Start"]);
        await Expect(page.Locator("#temporal-start__error")).ToHaveTextAsync("Enter a start date.");
        await Expect(field).ToHaveAttributeAsync("aria-describedby", "temporal-start__error temporal-start__help");

        await field.FillAsync("2026-11-19");
        await page.Locator("#temporal-quiet").FillAsync("06:30:15");
        foreach (string selector in new[] { Start, "#temporal-quiet" })
        {
            ILocator input = page.Locator(selector);
            // A text fallback has no native min/max; the server must still reject the posted value.
            Assert.Equal(await input.EvaluateAsync<bool>("el => el.type !== 'text'"),
                await input.EvaluateAsync<bool>("el => el.validity.rangeUnderflow"));
        }
        posted = await PostAsync(page, "#temporal-check");
        Assert.Equal("2026-11-19", posted["Settings.Start"]);
        Assert.Equal("06:30:15", posted["Settings.QuietTime"]);
        await Expect(page.Locator("#temporal-start__error")).ToHaveTextAsync("Choose a start date from November 20 to December 31.");
        await Expect(page.Locator("#temporal-quiet__error")).ToHaveTextAsync("Choose a quiet time from 08:00 to 22:00.");
        await Expect(page.Locator("#temporal-saved")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveEditsKeepWallClockAndNames(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { TimezoneId = "America/Los_Angeles", Locale = "en-US" });
        IPage page = await context.NewPageAsync();
        await GoToStrictAsync(page, mode);
        ILocator local = page.Locator(LiveLocal);
        ILocator time = page.Locator(LiveTime);
        await local.FillAsync("2026-12-02T18:35");
        await Expect(page.Locator("#temporal-live-value")).ToHaveTextAsync("2026-12-02T18:35:00 (Unspecified)");
        await time.FillAsync("19:20:32");
        await Expect(page.Locator("#temporal-live-time-value")).ToHaveTextAsync("19:20:32");
        await time.FillAsync("");
        await Expect(page.Locator("#temporal-live-time-value")).ToHaveTextAsync("(empty)");
        await page.Locator("#temporal-set").ClickAsync();
        await Expect(local).ToHaveValueAsync("2026-11-25T14:15");
        await Expect(local).ToHaveAccessibleNameAsync("Local reminder");
        await Expect(time).ToHaveAccessibleNameAsync("Reminder time");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task GalleryPassesAxe(RenderMode mode)
    {
        foreach (string query in new[] { "?theme=light&dir=ltr", "?theme=dark&dir=ltr", "?theme=light&dir=rtl" })
        {
            await using GalleryPage sample = await gallery.OpenBlankAsync("");
            IPage page = sample.Page;
            await GoToStrictAsync(page, mode, query);
            string scheme = query.Contains("theme=dark", StringComparison.Ordinal) ? "dark" : "light";
            string direction = query.EndsWith("rtl", StringComparison.Ordinal) ? "rtl" : "ltr";
            await Expect(page.Locator("html")).ToHaveCSSAsync("color-scheme", scheme);
            await Expect(page.Locator("html")).ToHaveCSSAsync("direction", direction);
            await Accessibility.AssertNoViolationsAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task BothDensitiesKeepActualNativeTargetsAndReflow(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenBlankAsync("", new() { Width = 320 });
            IPage page = sample.Page;
            await GoToStrictAsync(page, mode, $"?theme=dark&dir=rtl&density={density}");
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            string[] shortInputs = await page.Locator("main input:not([type=hidden])").EvaluateAllAsync<string[]>("""
                inputs => inputs.flatMap(el => {
                  const r = el.getBoundingClientRect();
                  return r.width >= 24 && r.height >= 24 ? [] : [`${el.id}: ${r.width} x ${r.height}`];
                })
                """);
            Assert.Empty(shortInputs);
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await FieldIdentity.AssertAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task NativeKeyboardEditKeepsFocusWithReducedMotion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("", new() { ReducedMotion = true });
        IPage page = sample.Page;
        await GoToStrictAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        // The native controls before this example contribute several real segment stops each.
        await keys.TabToAsync(LiveLocal, maxPresses: 120);
        await keys.TabToAndAssertPaintChangeAsync(LiveTime, 0, page.Locator(".fl-time-input:has(> #temporal-live-time)"));
        await keys.AssertFocusAsync(LiveTime);
        ILocator time = page.Locator(LiveTime);
        await Expect(time).ToHaveAccessibleNameAsync("Reminder time");
        bool native = await time.EvaluateAsync<bool>("el => el.type === 'time'");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            if (native)
            {
                await keys.PressAsync("ArrowUp");
            }
            else
            {
                await keys.PressAsync("Control+A");
                await keys.TypeAsync("10:30:15");
            }
            await Expect(time).ToHaveValueAsync("10:30:15");
            await keys.AssertFocusAsync(LiveTime);
        });
    }

    private async Task GoToStrictAsync(IPage page, RenderMode mode, string query = "?theme=light")
    {
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}{query}");
        await ApplyStrictPolicyAsync(page, address);
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        string ready = $"main[data-render-mode='{mode.Segment()}']" + (mode.IsInteractive() ? "[data-interactive=true]" : "");
        await Expect(page.Locator(ready)).ToBeVisibleAsync(new() { Timeout = 30000 });
    }

    internal static Task ApplyStrictPolicyAsync(IPage page, Uri address) => page.RouteAsync("**/date-time*", async route =>
    {
        IAPIResponse response = await route.FetchAsync();
        string socket = new UriBuilder(address) { Scheme = "ws", Path = "", Query = "" }.Uri.GetLeftPart(UriPartial.Authority);
        var headers = new Dictionary<string, string>(response.Headers, StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Security-Policy"] = $"default-src 'self'; style-src 'self'; img-src 'self'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self' {socket}; object-src 'none'; base-uri 'self'; form-action 'self'",
        };
        await route.FulfillAsync(new() { Response = response, Headers = headers });
    });

    private static async Task ClearOptionalTemporalAsync(IPage page, string id)
    {
        ILocator input = page.Locator($"#{id}");
        await page.Locator($"label[for='{id}']").ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(input).ToBeFocusedAsync();
        if (await input.EvaluateAsync<bool>("el => el.type === 'text'"))
        {
            await page.Keyboard.PressAsync("ControlOrMeta+A");
            await page.Keyboard.PressAsync("Backspace");
        }
        else
        {
            // A partial date or time may look empty through .value. Clear every visible segment.
            for (int i = 0; i < 4; i++)
            {
                await page.Keyboard.PressAsync("Backspace");
                if (i < 3)
                {
                    await page.Keyboard.PressAsync("ArrowRight");
                }
            }
        }
        for (int i = 0; i < 8 && await input.EvaluateAsync<bool>("el => el === document.activeElement"); i++)
        {
            await page.Keyboard.PressAsync("Tab");
        }
        await Expect(input).Not.ToBeFocusedAsync();
        await Expect(input).ToHaveValueAsync("");
        Assert.True(await input.EvaluateAsync<bool>("el => el.validity.valid"), $"{id} must be empty and valid before native submit.");
    }

    private static async Task<System.Collections.Specialized.NameValueCollection> PostAsync(IPage page, string submitter, bool keyboard = false)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => keyboard ? page.Keyboard.PressAsync("Enter") : page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/date-time", StringComparison.Ordinal));
        Assert.Equal(200, response.Status);
        return HttpUtility.ParseQueryString(response.Request.PostData ?? "");
    }
}
