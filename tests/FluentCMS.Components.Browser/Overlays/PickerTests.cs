using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The picker recipe of the Dialog and Drawer pages (decision record 0014), with no API beyond OpenChanged and OnClose:
// one answer for each opening, never for a close that the model refused, and focus moved by the caller only once the
// browser has closed the dialog.
public sealed class PickerTests(GalleryFixture gallery)
{
    private const string Field = "#dialog-picker-field";
    private const string Open = "#dialog-picker-open";
    private const string Change = "#dialog-picker-change";
    private const string Chosen = "#dialog-picker-chosen";
    private const string Picker = "#dialog-picker-dialog";
    private const string Model = "#dialog-picker-model";
    private const string Heard = "#dialog-picker-heard";

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        // Each control that takes focus, and the modal dialogs that were open as it did.
        await sample.Page.EvaluateAsync("""
            () => {
              window.flFocus = [];
              document.addEventListener('focusin', event => window.flFocus.push(
                `${event.target.id || event.target.localName}:${[...document.querySelectorAll('dialog:modal')].map(dialog => dialog.id).join('+') || 'none'}`), true);
            }
            """);
        return sample.Page;
    }

    private static Task<string[]> FocusSeenAsync(IPage page) => page.EvaluateAsync<string[]>("() => window.flFocus");

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AChoiceIsAnsweredOnceAfterTheDialogClosedAndTheCallerFocusesTheResult(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator picker = page.Locator(Picker);

        await PressOnAsync(page, Open);
        await Expect(picker).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(picker));
        await keys.AssertFocusNameAsync("Close");
        // Firefox stops on the body of the dialog first, where the tiles make it scroll; the other browsers do not.
        await keys.TabToAsync($"{Picker}-harbour", RunSettings.Browser == "firefox" ? 2 : 1);
        await keys.PressAsync("Enter");

        await Expect(picker).ToBeHiddenAsync();
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: harbour");
        // A close by .NET is no toggle of the page: the picker hears no callback of the dialog.
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: answer: harbour");
        await Expect(page.Locator(Chosen)).ToHaveTextAsync("Featured image: Harbour at dawn");
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
        await keys.AssertFocusAsync(Chosen);
        // The caller moved focus once no dialog was modal. Before it, focus went back to the opener, or, where the
        // render that closed the dialog also took the opener away, to the region around it.
        string[] focus = await FocusSeenAsync(page);
        Assert.Equal("dialog-picker-chosen:none", focus[^1]);
        Assert.True(focus[^2] is "dialog-picker-open:none" or "dialog-picker-field:none", string.Join(", ", focus));
        Assert.False(await Overlay.IsInertAsync(page.Locator(Change)));
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task At320AndInTheCompactDensityTheTilesFitTheSmallDialogInOneColumn(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { Width = 320, Height = 640, Density = density });
            IPage page = await ReadyAsync(sample, mode);
            ILocator picker = page.Locator(Picker);
            await PressOnAsync(page, Open);
            await Expect(picker).ToBeVisibleAsync();

            string[] faults = await picker.EvaluateAsync<string[]>("""
                dialog => {
                  const faults = [], body = dialog.querySelector('.fl-dialog__body'), grid = dialog.querySelector('.fl-tile-grid');
                  const frame = dialog.getBoundingClientRect(), box = grid.getBoundingClientRect();
                  if (frame.left < 0 || frame.right > innerWidth) faults.push(`the dialog is ${frame.left} to ${frame.right}`);
                  if (body.scrollWidth > body.clientWidth + 1) faults.push(`the body is ${body.scrollWidth} wide in ${body.clientWidth}`);
                  for (const tile of grid.children) {
                    const r = tile.getBoundingClientRect(), picture = tile.querySelector('img').getBoundingClientRect();
                    if (Math.abs(r.left - box.left) > 0.5 || Math.abs(r.width - box.width) > 0.5) faults.push(`a tile is ${r.left} + ${r.width} in ${box.left} + ${box.width}`);
                    if (picture.width < 1 || picture.height < 1) faults.push(`a picture is ${picture.width} by ${picture.height}`);
                  }
                  return faults;
                }
                """);
            Assert.True(faults.Length == 0, $"{density}: {string.Join("; ", faults)}");
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EscapeAndCancelAreAnsweredAsCancelledAfterFocusIsBackOnTheOpener(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator picker = page.Locator(Picker);

        await page.Locator(Open).ClickAsync();
        await Expect(picker).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(picker).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Open);
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: cancelled");
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: OpenChanged(false) → OnClose → answer: cancelled");

        await PressOnAsync(page, Open);
        await Expect(picker).ToBeVisibleAsync();
        await PressOnAsync(page, $"{Picker}-cancel");
        await Expect(picker).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Open);
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 2 · Answers: 2 · Last answer: cancelled");
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: OpenChanged(false) → OnClose → answer: cancelled");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ARefusedCloseIsNotAnsweredAndTheSameRequestGoesOn(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator picker = page.Locator(Picker);
        ILocator refuse = page.Locator($"{Picker}-refuse");

        await PressOnAsync(page, Open);
        await Expect(picker).ToBeVisibleAsync();
        await refuse.CheckAsync();
        await keys.PressAsync("Escape");
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: OpenChanged(false) → OnClose");
        await page.WaitForFunctionAsync("selector => document.querySelector(selector).matches(':modal')", Picker);
        await page.Locator($"{Picker}-cancel").ClickAsync();
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: OpenChanged(false) → OnClose → OpenChanged(false) → OnClose");
        await page.WaitForFunctionAsync("selector => document.querySelector(selector).matches(':modal')", Picker);
        await Overlay.SettledAsync(page);
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 1 · Answers: 0 · Last answer: none");

        await refuse.UncheckAsync();
        await page.Locator($"{Picker}-forest").ClickAsync();
        await Expect(picker).ToBeHiddenAsync();
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: forest");
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: OpenChanged(false) → OnClose → OpenChanged(false) → OnClose → answer: forest");
        await keys.AssertFocusAsync(Chosen);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ASecondPressAndAReadThatEndsAfterEscapeAnswerNothing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator picker = page.Locator(Picker);
        ILocator model = page.Locator(Model);

        await page.Locator(Open).ClickAsync();
        await Expect(picker).ToBeVisibleAsync();
        await page.Locator($"{Picker}-slow").CheckAsync();
        await page.Locator($"{Picker}-harbour").DblClickAsync();
        await page.Locator($"{Picker}-harbour").ClickAsync();
        await Expect(page.Locator($"{Picker}-status")).ToHaveTextAsync("Reading Harbour at dawn…");
        await Expect(picker).ToBeHiddenAsync();
        await Overlay.SettledAsync(page);
        await Expect(model).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: harbour");
        await keys.AssertFocusAsync(Chosen);

        // Escape while the image is read: the request is answered as cancelled, and the read that ends later belongs
        // to no request, so the next one stays open.
        await page.Locator(Change).ClickAsync();
        await Expect(picker).ToBeVisibleAsync();
        await page.Locator($"{Picker}-forest").ClickAsync();
        await Expect(page.Locator($"{Picker}-status")).ToHaveTextAsync("Reading Forest path…");
        await keys.PressAsync("Escape");
        await Expect(picker).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Requests: 2 · Answers: 2 · Last answer: cancelled");
        await keys.AssertFocusAsync(Change);

        await keys.PressAsync("Enter");
        await Expect(picker).ToBeVisibleAsync();
        await Expect(page.Locator($"{Picker}-status")).ToHaveTextAsync("Choose an image.");
        await page.WaitForTimeoutAsync(1500);
        await Expect(picker).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(picker));
        await Expect(model).ToHaveTextAsync("Requests: 3 · Answers: 2 · Last answer: cancelled");
        await Expect(page.Locator(Chosen)).ToHaveTextAsync("Featured image: Harbour at dawn");

        await page.Locator($"{Picker}-city").ClickAsync();
        await Expect(picker).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Requests: 3 · Answers: 3 · Last answer: city");
        await Expect(page.Locator(Chosen)).ToHaveTextAsync("Featured image: City at night");
    }

    // The picker leaves the page while open: no close is reported, the request is answered as cancelled when the
    // picker is disposed, and focus goes back by the rules of record 0006. The opener is disabled with the picker gone,
    // so focus goes to the region around it.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APickerTakenOutOfThePageWhileOpenIsAnsweredAsCancelled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();

        await PressOnAsync(page, Open);
        await Expect(page.Locator(Picker)).ToBeVisibleAsync();
        await PressOnAsync(page, $"{Picker}-remove");
        await Expect(page.Locator(Picker)).ToHaveCountAsync(0);
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: cancelled");
        await Expect(page.Locator(Heard)).ToHaveTextAsync("Heard: answer: cancelled");
        await Expect(page.Locator(Open)).ToBeDisabledAsync();
        await keys.AssertFocusAsync(Field);
        Assert.False(await Overlay.IsInertAsync(page.Locator("#dialog-picker-restore")));

        await page.Locator("#dialog-picker-restore").ClickAsync();
        await Expect(page.Locator(Open)).ToBeEnabledAsync();
        await page.Locator(Open).ClickAsync();
        await Expect(page.Locator(Picker)).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(page.Locator(Model)).ToHaveTextAsync("Requests: 2 · Answers: 2 · Last answer: cancelled");
        await keys.AssertFocusAsync(Open);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APickerInADrawerGivesFocusBackInsideTheDrawerAndTheDrawerHearsOnlyItsOwnClose(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator drawer = page.Locator("#drawer-post");
        ILocator picker = page.Locator("#drawer-cover-dialog");
        ILocator drawerModel = page.Locator("#drawer-post-model");

        await PressOnAsync(page, "#drawer-post-open");
        await Expect(drawer).ToBeVisibleAsync();
        await Expect(drawer).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await PressOnAsync(page, "#drawer-cover-open");
        await Expect(picker).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(picker));
        Assert.True(await Overlay.IsInertUnderAnotherModalAsync(page.Locator("#drawer-cover-open")), "The drawer under the picker takes focus.");

        await keys.PressAsync("Escape");
        await Expect(picker).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#drawer-cover-open");
        Assert.True(await Overlay.IsModalAsync(drawer));
        await Expect(page.Locator("#drawer-cover-model")).ToHaveTextAsync("Requests: 1 · Answers: 1 · Last answer: cancelled");

        await keys.PressAsync("Enter");
        await Expect(picker).ToBeVisibleAsync();
        await page.Locator("#drawer-cover-dialog-city").ClickAsync();
        await Expect(picker).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#drawer-cover-chosen");
        // The caller moved focus once the picker had closed, and the drawer is still the modal dialog.
        Assert.Equal("drawer-cover-chosen:drawer-post", (await FocusSeenAsync(page))[^1]);
        await Expect(page.Locator("#drawer-cover-chosen")).ToHaveTextAsync("Cover image: City at night");
        await Expect(page.Locator("#drawer-cover-open")).ToHaveCountAsync(0);
        Assert.True(await Overlay.IsModalAsync(drawer));
        await Overlay.SettledAsync(page);
        await Expect(drawerModel).ToHaveTextAsync("Drawer closed: 0");

        await keys.PressAsync("Escape");
        await Expect(drawer).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#drawer-post-open");
        await Expect(drawerModel).ToHaveTextAsync("Drawer closed: 1");
    }

    // Choosing needs .NET. The drawer around it stays the browser's.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingThePickerCannotBeOpened(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "drawer");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();

        await PressOnAsync(page, "#drawer-post-open");
        await Expect(page.Locator("#drawer-post")).ToBeVisibleAsync();
        await Expect(page.Locator("#drawer-cover-open")).ToBeDisabledAsync();
        await keys.PressAsync("Escape");
        await Expect(page.Locator("#drawer-post")).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#drawer-post-open");
    }
}
