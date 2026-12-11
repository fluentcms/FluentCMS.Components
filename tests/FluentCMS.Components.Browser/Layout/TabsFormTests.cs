using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// A form with a required field on each of two tabs, refused by the browser's own check.
public sealed class TabsFormTests(GalleryFixture gallery)
{
    private const string Set = "#tabs-form-tabs";

    private static ILocator Tab(IPage page, string name) =>
        page.Locator(Set).GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    // The browser's message is drawn outside the page, so the control is checked for one and for being in view.
    private static async Task ExpectRefusedAtAsync(IPage page, string tab, string hidden, ILocator control)
    {
        await Expect(Tab(page, tab)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator(Set).GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true })).ToBeVisibleAsync();
        await Expect(page.Locator($"#{await Tab(page, hidden).GetAttributeAsync("aria-controls")}")).ToBeHiddenAsync();
        await Expect(control).ToBeVisibleAsync();
        await Expect(control).ToBeFocusedAsync();
        Assert.True(await control.EvaluateAsync<bool>("control => control.matches(':invalid') && control.validationMessage !== ''"));
    }

    [Theory]
    [ModeData]
    public async Task ARefusedSubmitShowsThePanelOfTheFirstInvalidControlAndThePostCarriesEveryPanel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await TabsTests.TabsReadyAsync(page);
        ILocator name = page.Locator("#tabs-form-name");
        ILocator email = page.Locator("#tabs-form-email");

        await Tab(page, "Contact").ClickAsync();
        await Expect(name).ToBeHiddenAsync();
        await page.Locator("#tabs-form-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await ExpectRefusedAtAsync(page, "Name", "Contact", name);

        await page.Keyboard.TypeAsync("Ada Lovelace");
        await page.Keyboard.PressAsync("Enter");
        await ExpectRefusedAtAsync(page, "Contact", "Name", email);

        await page.Keyboard.TypeAsync("ada@example.com");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#tabs-form-saved")).ToHaveTextAsync("Saved Ada Lovelace, ada@example.com.");
        if (mode.IsInteractive())
        {
            // The bound tab heard the change, so the render after the submit keeps it.
            await Expect(Tab(page, "Contact")).ToHaveAttributeAsync("aria-selected", "true");
        }
    }
}
