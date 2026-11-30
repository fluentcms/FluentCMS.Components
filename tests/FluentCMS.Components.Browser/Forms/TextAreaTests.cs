using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class TextAreaTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptPostKeepsEveryLine(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/text-area?dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Release notes", Exact = true });
        await notes.FillAsync("Faster search\nA new theme\n\nDark mode");

        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#area-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        var posted = HttpUtility.ParseQueryString(response.Request.PostData!);
        Assert.Equal("POST", response.Request.Method);
        Assert.Equal("area-notes", posted["_handler"]);
        Assert.Equal("Faster search\r\nA new theme\r\n\r\nDark mode", posted["Notes.Body"]);
        await Expect(page.Locator("#area-saved")).ToHaveTextAsync("Saved. 4 lines: Faster search | A new theme |  | Dark mode.");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Release notes", Exact = true })).ToHaveValueAsync("Faster search\nA new theme\n\nDark mode");
    }

    [Theory]
    [ModeData]
    public async Task EnterStartsALineTabLeavesAndTheFormSavesInEveryMode(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-area");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator notes = page.Locator("#area-notes");
        await notes.FocusAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("Shorter menus");
        await Expect(notes).ToHaveValueAsync("Faster search\nA new theme\nShorter menus");
        await page.Keys().TabAsync();
        await page.Keys().AssertFocusAsync("#area-submit");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#area-saved")).ToHaveTextAsync("Saved. 3 lines: Faster search | A new theme | Shorter menus.");
    }

    [Theory]
    [ModeData]
    public async Task TheCounterFollowsTypingInAnInteractiveMode(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-area");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator description = page.GetByRole(AriaRole.Textbox, new() { Name = "Description", Exact = true });
        await Expect(description).ToHaveAccessibleDescriptionAsync("Shown under the name in lists. 72 / 500");
        await description.FillAsync("Two\nlines");
        await Expect(description).ToHaveAccessibleDescriptionAsync(mode.IsInteractive() ? "Shown under the name in lists. 9 / 500" : "Shown under the name in lists. 72 / 500");
        ILocator reason = page.GetByRole(AriaRole.Textbox, new() { Name = "Reason", Exact = true });
        await Expect(reason).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(reason).ToHaveAccessibleDescriptionAsync("Shorten the reason to 80 characters. 110 / 80 (30 over the limit)");
    }

    [Theory]
    [ModeData]
    public async Task AutoGrowGrowsWithItsContent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-area");
        IPage page = sample.Page;
        ILocator grow = page.Locator("#area-grow");
        double before = (await grow.BoundingBoxAsync())!.Height;
        await grow.FillAsync(string.Join('\n', Enumerable.Range(1, 8).Select(n => $"Line {n}")));
        await page.WaitForFunctionAsync("([el, before]) => el.getBoundingClientRect().height > before + 40", new object[] { await grow.ElementHandleAsync(), before });
        Assert.Equal("none", await grow.EvaluateAsync<string>("el => getComputedStyle(el).resize"));
    }

    [Theory]
    [ModeData]
    public async Task ReadOnlyIsAStopAndDisabledIsSkippedInTheMatrix(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "text-area");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator row = page.Locator("#textarea-matrix tbody > tr").Nth(1);
        ILocator focus = row.Locator("td").Nth(2).Locator("textarea");
        ILocator readOnly = row.Locator("td").Nth(3).Locator("textarea");
        await focus.FocusAsync();
        await page.Keys().TabAsync();
        await Expect(readOnly).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("x");
        await Expect(readOnly).ToHaveValueAsync("Two lines of text that wrap in the box");
        await page.Keys().TabAsync();
        await Expect(row.Locator("td").Nth(4).Locator("textarea")).ToBeFocusedAsync();
        await page.Keys().TabAsync();
        await Expect(row.Locator("td").Nth(5).Locator("textarea")).Not.ToBeFocusedAsync();
        await Expect(row.Locator("td").Nth(5).Locator("textarea")).ToBeDisabledAsync();
    }
}
