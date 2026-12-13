using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class NumberInputTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptPostKeepsARejectedNumberThenSavesBlankZeroAndAFraction(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false, Locale = "fr-FR" });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/number-input?density=compact");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("#form .fl-number-input__step").First).ToBeHiddenAsync();
        ILocator seats = Box(page, "Seats");

        // A valid number the input allows (max 50) but the host refuses (plan of 20).
        await seats.FillAsync("30");
        var posted = await SubmitAsync(page);
        Assert.Equal("30", posted["Plan.Seats"]);
        Assert.Equal("", posted["Plan.Limit"]);
        Assert.Equal("12.5", posted["Plan.Weight"]);
        seats = Box(page, "Seats");
        await Expect(seats).ToHaveValueAsync("30");
        await Expect(seats).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(seats).ToHaveAccessibleDescriptionAsync("Your plan allows from 1 to 20 seats. Up to 20 on your plan.");
        await Expect(page.Locator("#number-saved")).ToHaveCountAsync(0);

        // Corrected, zero is a value and the native arrow key steps the fraction by 0.5.
        await seats.FillAsync("8");
        await Box(page, "Daily limit").FillAsync("0");
        await Box(page, "Weight").FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Box(page, "Weight")).ToHaveValueAsync("13");
        posted = await SubmitAsync(page);
        Assert.Equal(("8", "0", "13"), (posted["Plan.Seats"], posted["Plan.Limit"], posted["Plan.Weight"]));
        await Expect(page.Locator("#number-saved")).ToHaveTextAsync("Saved. Seats 8, daily limit 0, weight 13 kg.");
        await Expect(Box(page, "Seats")).Not.ToHaveAttributeAsync("aria-invalid", "true");

        // Blank is no value, and a typed fraction posts with a dot whatever the page's locale.
        await Box(page, "Daily limit").FillAsync("");
        await Box(page, "Weight").FillAsync("2.5");
        posted = await SubmitAsync(page);
        Assert.Equal(("", "2.5"), (posted["Plan.Limit"], posted["Plan.Weight"]));
        await Expect(page.Locator("#number-saved")).ToHaveTextAsync("Saved. Seats 8, daily limit none, weight 2.5 kg.");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task MalformedTextIsKeptOutOfTheValueAndNotSubmitted(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/number-input");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);

        // The native control keeps malformed text out of its value and refuses to submit.
        ILocator seats = Box(page, "Seats");
        await seats.FocusAsync();
        await page.Keyboard.PressAsync("Control+A");
        await page.Keyboard.TypeAsync("1e");
        Assert.True(await seats.EvaluateAsync<bool>("el => el.validity.badInput && el.value === ''"));
        bool navigated = false;
        page.Request += (_, request) => navigated |= request.IsNavigationRequest;
        await page.Locator("#number-submit").PressAsync("Enter");
        await page.WaitForTimeoutAsync(500);
        Assert.False(navigated);
        // The framework's own parse of malformed text is covered by FlNumberInputTests (bUnit): the browser never posts it.
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task UpdateOnInputSendsEachNumberAndKeepsAPartialTextAsTyped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator input = page.Locator("#number-live");
        ILocator value = page.Locator("#number-live-value");
        ILocator changes = page.Locator("#number-live-changes");

        await input.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Delete");
        await Expect(value).ToHaveTextAsync("none");
        await Expect(changes).ToHaveTextAsync("1");

        // "-" is not a number yet: nothing is sent and the box keeps it, so the next digit makes -5.
        await input.PressSequentiallyAsync("-");
        await input.PressSequentiallyAsync("5");
        await Expect(value).ToHaveTextAsync("-5");
        await Expect(changes).ToHaveTextAsync("2");

        // "1e" is not a number either and stays as typed: Backspace removes the "e", not the "1".
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await input.PressSequentiallyAsync("1e");
        await Expect(value).ToHaveTextAsync("1");
        await Expect(changes).ToHaveTextAsync("3");
        Assert.True(await input.EvaluateAsync<bool>("input => input.validity.badInput"));
        await page.Keyboard.PressAsync("Backspace");
        await input.PressSequentiallyAsync("2");
        await Expect(value).ToHaveTextAsync("12");
        await Expect(changes).ToHaveTextAsync("4");
        await Expect(input).Not.ToHaveAttributeAsync("aria-invalid", "true");

        // Leaving the field sends nothing more.
        await page.Keyboard.PressAsync("Tab");
        await Expect(changes).ToHaveTextAsync("4");
        await Expect(input).ToHaveValueAsync("12");
    }

    [Theory]
    [ModeData]
    public async Task OneStepIsOneChangeAndTheLimitsTurnTheStepsOff(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator input = page.Locator("#number-copies");
        (ILocator down, ILocator up) = Steps(page, "#number-copies");
        await Expect(down).ToHaveAccessibleNameAsync("Decrease");
        await Expect(up).ToHaveAccessibleNameAsync("Increase");
        await Expect(up).ToHaveAttributeAsync("tabindex", "-1");

        await up.ClickAsync();
        await Expect(input).ToHaveValueAsync("4");
        await Expect(page.Locator("#number-copies-value")).ToHaveTextAsync(mode.IsInteractive() ? "4" : "3");
        await Expect(page.Locator("#number-copies-changes")).ToHaveTextAsync(mode.IsInteractive() ? "1" : "0");

        for (int i = 0; i < 6; i++)
        {
            await up.ClickAsync();
        }
        await Expect(input).ToHaveValueAsync("10");
        await Expect(up).ToBeDisabledAsync();
        await Expect(down).ToBeEnabledAsync();
        await Expect(page.Locator("#number-copies-changes")).ToHaveTextAsync(mode.IsInteractive() ? "7" : "0");

        // The native arrow key, then a step at the lower limit.
        await input.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(input).ToHaveValueAsync("9");
        await Expect(up).ToBeEnabledAsync();
        await input.FillAsync("0");
        await page.Keyboard.PressAsync("Tab");
        await Expect(down).ToBeDisabledAsync();
        await Expect(page.Locator("#number-copies-value")).ToHaveTextAsync(mode.IsInteractive() ? "0" : "3");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AValueSetFromDotNetMovesTheInputAndItsLimits(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        (_, ILocator up) = Steps(page, "#number-copies");
        await Expect(up).ToBeEnabledAsync();
        await page.Locator("#number-copies-max").ClickAsync();
        await Expect(page.Locator("#number-copies")).ToHaveValueAsync("10");
        await Expect(page.Locator("#number-copies")).ToHaveAttributeAsync("data-fl-value", "10");
        await Expect(up).ToBeDisabledAsync();
        await Expect(page.Locator("#number-copies-changes")).ToHaveTextAsync("0");
    }

    // Static: the browser's own form reset. Interactive: Blazor sets the value as a property, so a native reset
    // has no rendered value to return to; the page resets its own model on the same button.
    [Theory]
    [ModeData]
    public async Task TheResetButtonBringsBackTheValueTheModelAndTheSteps(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator input = page.Locator("#number-reset");
        ILocator model = page.Locator("#number-reset-value");
        (_, ILocator up) = Steps(page, "#number-reset");
        await up.ClickAsync();
        await up.ClickAsync();
        await Expect(input).ToHaveValueAsync("50");
        await Expect(up).ToBeDisabledAsync();
        await Expect(model).ToHaveTextAsync(mode.IsInteractive() ? "50" : "48");

        await page.Locator("#number-reset-button").ClickAsync();
        await Expect(input).ToHaveValueAsync("48");
        await Expect(model).ToHaveTextAsync("48");
        await Expect(up).ToBeEnabledAsync();

        // Another change after the reset starts from the reset value and reaches the limit again.
        await up.ClickAsync();
        await Expect(input).ToHaveValueAsync("49");
        await Expect(model).ToHaveTextAsync(mode.IsInteractive() ? "49" : "48");
        await Expect(up).ToBeEnabledAsync();
        await up.ClickAsync();
        await Expect(input).ToHaveValueAsync("50");
        await Expect(up).ToBeDisabledAsync();
        await Expect(model).ToHaveTextAsync(mode.IsInteractive() ? "50" : "48");
    }

    // The gallery matrix forces only the box's states; a step's own hover, pressed and focus are real here.
    [Theory]
    [ModeData]
    public async Task AStepButtonShowsHoverPressAndFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        (_, ILocator up) = Steps(page, "#number-copies");
        await up.ScrollIntoViewIfNeededAsync();
        const string paint = "el => [getComputedStyle(el).backgroundColor, getComputedStyle(el).color, getComputedStyle(el).outlineStyle].join('|')";
        string rest = await up.EvaluateAsync<string>(paint);

        await up.HoverAsync();
        await Expect(page.Locator(".fl-number-input:has(> #number-copies) > .fl-number-input__step:hover")).ToHaveCountAsync(1);
        string hover = await up.EvaluateAsync<string>(paint);
        await page.Mouse.DownAsync();
        string pressed = await up.EvaluateAsync<string>(paint);
        await page.Mouse.UpAsync();
        await page.Mouse.MoveAsync(0, 0);

        // Out of the tab order: the keyboard reaches the number input, whose arrows step it, and from there
        // script moves focus to the step, as a keyboard user's tool would. Focus moved by script from an
        // element that shows focus shows it too, in every engine. A modifier key alone does not switch
        // Firefox or WebKit to keyboard modality, and a press has already focused the step there.
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#number-copies", maxPresses: 120);
        Assert.True(await page.Locator("#number-copies").EvaluateAsync<bool>("el => el.matches(':focus-visible')"));
        Assert.Equal("solid", await page.Locator(".fl-number-input:has(> #number-copies)").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        await up.EvaluateAsync("el => el.focus()");
        await Expect(up).ToBeFocusedAsync();
        Assert.True(await up.EvaluateAsync<bool>("el => el.matches(':focus-visible')"));
        string focus = await up.EvaluateAsync<string>(paint);

        Assert.NotEqual(rest, hover);
        Assert.NotEqual(hover, pressed);
        Assert.EndsWith("|none", rest, StringComparison.Ordinal);
        Assert.EndsWith("|solid", focus, StringComparison.Ordinal);
    }

    [Theory]
    [ModeData]
    public async Task ReadOnlyAndDisabledLockTheStepsAndOnlyReadOnlyIsAStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "number-input");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        ILocator cells = page.Locator("#number-matrix tbody > tr").First.Locator("td");
        ILocator readOnly = cells.Nth(3).Locator("input");
        ILocator disabled = cells.Nth(5).Locator("input");
        await Expect(cells.Nth(3).Locator("button:disabled")).ToHaveCountAsync(2);
        await Expect(cells.Nth(5).Locator("button:disabled")).ToHaveCountAsync(2);
        await Expect(disabled).ToBeDisabledAsync();
        await cells.Nth(2).Locator("input").FocusAsync();
        await page.Keys().TabAsync();
        await Expect(readOnly).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(readOnly).ToHaveValueAsync("12");
        await cells.Nth(3).Locator("button").Last.ClickAsync(new() { Force = true });
        await Expect(readOnly).ToHaveValueAsync("12");
        await Expect(page.Locator("#number-at-limit + .fl-number-input__step + .fl-number-input__step")).ToBeDisabledAsync();
    }

    [Theory]
    [ModeData]
    public async Task TheStepsStillWorkAfterNavigatingToThePage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-area");
        IPage page = sample.Page;
        await page.Locator(".gallery-nav a", new() { HasText = "Number input" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Number input", Level = 1 })).ToBeVisibleAsync();
        await FormsPage.FocusSettledAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        (ILocator down, _) = Steps(page, "#number-copies");
        await down.ClickAsync();
        await Expect(page.Locator("#number-copies")).ToHaveValueAsync("2");
        await Expect(page.Locator("#number-copies-changes")).ToHaveTextAsync(mode.IsInteractive() ? "1" : "0");
        await Expect(page.Locator("#number-at-limit + .fl-number-input__step + .fl-number-input__step")).ToBeDisabledAsync();
        await FieldIdentity.AssertAsync(page);
    }

    private static ILocator Box(IPage page, string name) =>
        page.Locator("#form").GetByRole(AriaRole.Spinbutton, new() { Name = name, Exact = true });

    private static (ILocator Down, ILocator Up) Steps(IPage page, string input) =>
        (page.Locator($".fl-number-input:has(> {input}) > .fl-number-input__step").First, page.Locator($".fl-number-input:has(> {input}) > .fl-number-input__step").Last);

    private static async Task<System.Collections.Specialized.NameValueCollection> SubmitAsync(IPage page)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#number-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        var posted = HttpUtility.ParseQueryString(response.Request.PostData!);
        Assert.Equal("number-plan", posted["_handler"]);
        return posted;
    }
}
