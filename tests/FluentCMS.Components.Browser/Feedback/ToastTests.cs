using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// IFlToastService and FlToastRegion on their gallery page (decision record 0008). A toast needs code that runs, so
// these run in the two interactive modes; the static mode has the alert of the page that comes back.
// The tests that wait out the real time of a toast, and those that prove a rule of the service or of the renderer that
// is the same code in both modes, run on the server alone: the WebAssembly job of a pull request is the slow one.
public sealed class ToastTests(GalleryFixture gallery)
{
    private const string Region = ".fl-toast-region";
    private const string Home = ".fl-toast-region-home";
    private const string Dialog = "#toast-dialog";
    private const string DialogOpen = "#toast-dialog-open";

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample.Page;
    }

    private static ILocator Toast(IPage page, string title) => page.Locator(".fl-toast", new() { HasText = title });

    private static async Task<string[]> TitlesAsync(IPage page, string list) =>
        [.. await page.Locator($"{Region} > [aria-live='{list}'] .fl-toast__title").AllTextContentsAsync()];

    // The region is a child of the place named, and shown: a popover that is not shown is not drawn.
    private static async Task AssertRegionInAsync(IPage page, string parent)
    {
        await Expect(page.Locator($"{parent} > {Region}")).ToHaveCountAsync(1);
        await Expect(page.Locator(Region)).ToHaveCountAsync(1);
        await page.WaitForFunctionAsync("selector => document.querySelector(selector).matches(':popover-open')", Region);
    }

    // Focus is on the last stop that Tab made before it went into a toast.
    private static async Task AssertFocusCameBackAsync(IPage page)
    {
        const string before = "window.flTabStops.findLast(el => el && !el.closest('.fl-toast'))";
        try
        {
            await page.WaitForFunctionAsync($"() => {before} === document.activeElement", null, new() { Timeout = 5000 });
        }
        catch (TimeoutException)
        {
            string[] seen = await page.EvaluateAsync<string[]>($"() => [document.activeElement, {before}].map(el => el ? el.outerHTML.slice(0, 120) : 'nothing')");
            Assert.Fail($"Focus is on {seen[0]}; before the toast it was on {seen[1]}.");
        }
    }

    // .NET has heard that the page opened the dialog: a press sent before then could be answered in the old state.
    private static Task HeardAsync(IPage page, int toggle) =>
        Expect(page.Locator(Dialog)).ToHaveAttributeAsync("data-fl-overlay-open", $"1:{toggle}");

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATimedToastLeavesByItselfAndAnErrorStaysUntilItIsClosed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        await AssertRegionInAsync(page, Home);
        await Expect(page.Locator(Region)).ToHaveRoleAsync(AriaRole.Region);
        await Expect(page.Locator(Region)).ToHaveAccessibleNameAsync("Notifications");
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);

        await page.Locator("#toast-fail").ClickAsync();
        await page.Locator("#toast-stay").ClickAsync();
        await page.Locator("#toast-short").ClickAsync();
        ILocator failed = Toast(page, "The changes were not saved");
        ILocator export = Toast(page, "The export is ready");
        ILocator draft = Toast(page, "Draft saved");
        await Expect(draft).ToBeVisibleAsync();
        Assert.Equal(["The changes were not saved"], await TitlesAsync(page, "assertive"));
        Assert.Equal(["The export is ready", "Draft saved"], await TitlesAsync(page, "polite"));

        // The one with a time goes; the error, and the one that was told to stay, do not.
        await Expect(draft).ToBeHiddenAsync(new() { Timeout = 8000 });
        await page.WaitForTimeoutAsync(1500);
        await Expect(failed).ToBeVisibleAsync();
        await Expect(export).ToBeVisibleAsync();
        Assert.Equal(["The export is ready"], await TitlesAsync(page, "polite"));

        await export.Locator(".fl-toast__close").ClickAsync();
        await Expect(export).ToBeHiddenAsync();
        await failed.Locator(".fl-toast__close").ClickAsync();
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);
        Assert.Equal("Undo ran 0 times · Reload ran 0 times · Try again ran 0 times", await page.Locator("#toast-model").InnerTextAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheTimeOfAToastStopsUnderThePointerAndStartsAgainWhenItLeaves(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        ILocator saved = Toast(page, "Project saved");

        await page.Locator("#toast-save").ClickAsync();
        await saved.HoverAsync();
        // Longer than its five seconds.
        await page.WaitForTimeoutAsync(6500);
        await Expect(saved).ToBeVisibleAsync();

        await page.Mouse.MoveAsync(4, 4);
        await page.WaitForTimeoutAsync(2500);
        await Expect(saved).ToBeVisibleAsync();
        await Expect(saved).ToBeHiddenAsync(new() { Timeout = 12000 });
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheTimeOfAToastStopsWhileFocusIsInsideAndStartsAgainWhenFocusLeaves(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator saved = Toast(page, "Project saved");

        // The button of the form is the last control of the page but one, so Tab reaches the toast within its time.
        await page.Locator("#toast-static-save").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(saved).ToBeVisibleAsync();
        await keys.TabToAsync(".fl-toast__close", maxPresses: 4);
        await keys.AssertFocusNameAsync("Close");
        // Longer than its five seconds.
        await page.WaitForTimeoutAsync(6500);
        await Expect(saved).ToBeVisibleAsync();
        await keys.AssertFocusAsync(".fl-toast__close");

        await keys.ShiftTabAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement.closest('.fl-toast')"));
        await page.WaitForTimeoutAsync(2500);
        await Expect(saved).ToBeVisibleAsync();
        await Expect(saved).ToBeHiddenAsync(new() { Timeout = 12000 });
        // The toast left by its time, and the focus of the reader was not moved.
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync("pre.gallery-example");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeyboardRunsAnActionOnceAndClosesAToastAndFocusGoesBackToWhereItCameFrom(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator failed = Toast(page, "The changes were not saved");

        await page.Locator("#toast-fail").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(failed).ToBeVisibleAsync();
        await keys.TabToAsync(".fl-toast--danger .fl-toast__actions > button");
        await keys.AssertFocusNameAsync("Try again");
        await keys.PressAsync("Enter");
        await Expect(failed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Try again ran 1 times");
        // The control that had focus before the toast took it has it again.
        await AssertFocusCameBackAsync(page);

        await page.Locator("#toast-fail").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(failed).ToBeVisibleAsync();
        await keys.TabToAsync(".fl-toast--danger .fl-toast__close");
        await keys.AssertFocusNameAsync("Close");
        await keys.PressAsync("Space");
        await Expect(failed).ToBeHiddenAsync();
        await AssertFocusCameBackAsync(page);
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Try again ran 1 times");
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ThePointerRunsUndoOnceAndFocusStaysWhereTheReaderPutIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        ILocator deleted = Toast(page, "Project deleted");
        const string focus = "() => document.activeElement?.id || document.activeElement?.localName";

        await page.Locator("#toast-delete").ClickAsync();
        await Expect(deleted).ToBeVisibleAsync();
        string before = await page.EvaluateAsync<string>(focus);
        await deleted.Locator(".fl-toast__action").ClickAsync();
        await Expect(deleted).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Undo ran 1 times");
        await Overlay.SettledAsync(page);
        Assert.Equal(before, await page.EvaluateAsync<string>(focus));

        // Two clicks before .NET has answered the first: the action runs once more, not twice.
        await page.Locator("#toast-delete").ClickAsync();
        await Expect(deleted).ToBeVisibleAsync();
        await deleted.Locator(".fl-toast__action").EvaluateAsync("el => { el.click(); el.click(); }");
        await Expect(deleted).ToBeHiddenAsync();
        await Overlay.SettledAsync(page);
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Undo ran 2 times");

        await page.Locator("#toast-delete").ClickAsync();
        await Expect(deleted).ToBeVisibleAsync();
        await deleted.Locator(".fl-toast__close").ClickAsync();
        await Expect(deleted).ToBeHiddenAsync();
        await Overlay.SettledAsync(page);
        Assert.Equal(before, await page.EvaluateAsync<string>(focus));
        await Expect(page.Locator("#toast-model")).ToContainTextAsync("Undo ran 2 times");
    }

    // A toast that leaves must not make the toasts after it again: a new element in a live list is read a second time,
    // and focus inside it would be lost.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AToastThatLeavesKeepsTheElementsAndTheFocusOfTheToastsAfterIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        await page.Locator("#toast-fail").ClickAsync();
        await page.Locator("#toast-all").ClickAsync();
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(7);
        await page.EvaluateAsync("() => document.querySelectorAll('.fl-toast').forEach((toast, index) => { toast.flMark = index; })");
        ILocator undo = Toast(page, "Project deleted").Locator(".fl-toast__action");
        await undo.FocusAsync();

        // The first of each list leaves, by script so that the press does not move focus.
        await page.EvaluateAsync("() => document.querySelectorAll('.fl-toast-region__list > .fl-toast:first-child > .fl-toast__close').forEach(close => close.click())");
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(5);
        await Overlay.SettledAsync(page);

        int[] marks = await page.EvaluateAsync<int[]>("() => [...document.querySelectorAll('.fl-toast')].map(toast => toast.flMark ?? -1)");
        Assert.Equal([1, 3, 4, 5, 6], marks);
        await Expect(undo).ToBeFocusedAsync();
        Assert.Equal(["The changes were not saved"], await TitlesAsync(page, "assertive"));
        Assert.Equal(["Project saved", "Project deleted", "A new version is ready", "Saved without the image"], await TitlesAsync(page, "polite"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task UnderAnOpenModalDialogThePointerPressesUndoAndTheCloseButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        ILocator dialog = page.Locator(Dialog);
        ILocator removed = Toast(page, "Member removed");
        ILocator members = page.Locator("#toast-dialog-model");

        // A toast that is there before the dialog opens goes into the dialog with the region.
        await page.Locator("#toast-fail").ClickAsync();
        await Expect(Toast(page, "The changes were not saved")).ToBeVisibleAsync();
        await page.Locator(DialogOpen).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await HeardAsync(page, 1);
        await AssertRegionInAsync(page, Dialog);
        await Expect(Toast(page, "The changes were not saved")).ToBeVisibleAsync();

        await page.Locator("#toast-dialog-remove").ClickAsync();
        await Expect(removed).ToBeVisibleAsync();
        await Expect(members).ToHaveTextAsync("The team has 3 members.");
        ILocator undo = removed.Locator(".fl-toast__action");
        Assert.False(await Overlay.IsInertAsync(undo), "The action of a toast is inert while the dialog is open.");
        Assert.True(await Overlay.IsInertAsync(page.Locator("#toast-save")), "The page behind the dialog is not inert.");
        // Over the dialog and its backdrop, not under them: the press reaches the button.
        Assert.True(await undo.EvaluateAsync<bool>("""
            el => { const box = el.getBoundingClientRect(); return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2) === el; }
            """));

        await undo.ClickAsync();
        await Expect(removed).ToBeHiddenAsync();
        await Expect(members).ToHaveTextAsync("The team has 4 members.");
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 4 members · Undo ran 1 times");
        // The dialog may be closed by a press on its backdrop; a press on a toast is none.
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));

        await page.Locator("#toast-dialog-remove").ClickAsync();
        await Expect(removed).ToBeVisibleAsync();
        await removed.Locator(".fl-toast__close").ClickAsync();
        await Expect(removed).ToBeHiddenAsync();
        await Expect(members).ToHaveTextAsync("The team has 3 members.");
        await Toast(page, "The changes were not saved").Locator(".fl-toast__close").ClickAsync();
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 3 members · Undo ran 1 times");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task UnderAnOpenModalDialogTheKeyboardAloneReachesUndoAndFocusStaysInTheDialog(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        ILocator removed = Toast(page, "Member removed");

        await page.Locator(DialogOpen).FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(page, 1);
        await AssertRegionInAsync(page, Dialog);
        await keys.TabToAsync("#toast-dialog-remove", maxPresses: 4);
        await keys.PressAsync("Enter");
        await Expect(removed).ToBeVisibleAsync();

        // After the last control of the dialog comes the action of the toast.
        await keys.TabAsync();
        await keys.AssertFocusAsync("#toast-dialog-done");
        await keys.TabAsync();
        await keys.AssertFocusAsync($"{Dialog} .fl-toast__action");
        await keys.AssertFocusNameAsync("Undo");
        await keys.PressAsync("Enter");
        await Expect(removed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-dialog-model")).ToHaveTextAsync("The team has 4 members.");
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 4 members · Undo ran 1 times");
        // Focus goes back to the control of the dialog that had it, and the dialog is still the modal one.
        await keys.AssertFocusAsync("#toast-dialog-done");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));

        // The close button of a toast comes after its action, and Space presses it.
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#toast-dialog-remove");
        await keys.PressAsync("Space");
        await Expect(removed).ToBeVisibleAsync();
        await keys.TabAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync($"{Dialog} .fl-toast__action");
        await keys.TabAsync();
        await keys.AssertFocusAsync($"{Dialog} .fl-toast__close");
        await keys.AssertFocusNameAsync("Close");
        await keys.PressAsync("Space");
        await Expect(removed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 3 members · Undo ran 1 times");
        await keys.AssertFocusAsync("#toast-dialog-done");

        // With a toast in the dialog Tab still never reaches the page behind it.
        await keys.ShiftTabAsync();
        await keys.PressAsync("Enter");
        await Expect(removed).ToBeVisibleAsync();
        await Overlay.AssertTabStaysInsideAsync(page, Dialog, presses: 8);

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(DialogOpen);
        await AssertRegionInAsync(page, Home);
        await Expect(removed).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task WhenTheDialogClosesItsToastsGoBackToThePageAndStillWork(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        ILocator dialog = page.Locator(Dialog);
        ILocator removed = Toast(page, "Member removed");

        // .NET closes the dialog in the render that raises a toast: both toasts are drawn in the page.
        await page.Locator(DialogOpen).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(page, 1);
        await page.Locator("#toast-dialog-remove").ClickAsync();
        await Expect(removed).ToBeVisibleAsync();
        await page.Locator("#toast-dialog-done").ClickAsync();
        await Expect(Toast(page, "Team saved")).ToBeVisibleAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await AssertRegionInAsync(page, Home);
        await Expect(removed).ToBeVisibleAsync();
        Assert.False(await Overlay.IsInertAsync(removed.Locator(".fl-toast__action")));
        await removed.Locator(".fl-toast__action").ClickAsync();
        await Expect(removed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 4 members · Undo ran 1 times");

        // The reader closes the dialog with Escape while a toast is in it.
        await page.Locator(DialogOpen).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await AssertRegionInAsync(page, Dialog);
        await page.Locator("#toast-dialog-remove").ClickAsync();
        await Expect(removed).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await AssertRegionInAsync(page, Home);
        await Expect(removed).ToBeVisibleAsync();
        await removed.Locator(".fl-toast__action").ClickAsync();
        await Expect(removed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 4 members · Undo ran 2 times");

        // Blazor still finds the region after its moves: a new toast is drawn, in the page and then in the dialog.
        await page.Locator("#toast-stay").ClickAsync();
        await Expect(Toast(page, "The export is ready")).ToBeVisibleAsync();
        await page.Locator(DialogOpen).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await AssertRegionInAsync(page, Dialog);
        await Expect(Toast(page, "The export is ready")).ToBeVisibleAsync();
        await page.Locator("#toast-dialog-remove").ClickAsync();
        await Expect(removed).ToBeVisibleAsync();
        Assert.Equal(["header", "div", "footer", "div"], await dialog.EvaluateAsync<string[]>("el => [...el.children].map(child => child.localName)"));
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ARegionThatLeavesThePageLosesNoToastAndTheirTimeRunsOn(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        ILocator toggle = page.Locator("#toast-region-toggle");

        await page.Locator("#toast-fail").ClickAsync();
        await page.Locator("#toast-stay").ClickAsync();
        await page.Locator("#toast-save").ClickAsync();
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(3);

        await toggle.ClickAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(page.Locator($"{Region}, {Home}")).ToHaveCountAsync(0);
        // Raised with no region on the page, and longer than the five seconds of the saved one. Its action keeps it.
        await page.Locator("#toast-delete").ClickAsync();
        await page.WaitForTimeoutAsync(6000);

        await toggle.ClickAsync();
        await AssertRegionInAsync(page, Home);
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(3);
        Assert.Equal(["The changes were not saved"], await TitlesAsync(page, "assertive"));
        Assert.Equal(["The export is ready", "Project deleted"], await TitlesAsync(page, "polite"));
        await Toast(page, "The export is ready").Locator(".fl-toast__close").ClickAsync();
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(2);
    }

    // Two circuits of one server process. In WebAssembly two pages are two runtimes whatever the lifetime of the service,
    // so that mode would prove nothing here.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TwoCircuitsHaveToastsOfTheirOwn(RenderMode mode)
    {
        await using GalleryPage first = await gallery.OpenAsync(mode, "toast");
        await using GalleryPage second = await gallery.OpenAsync(mode, "toast");
        IPage one = await ReadyAsync(first, mode);
        IPage two = await ReadyAsync(second, mode);

        await one.Locator("#toast-fail").ClickAsync();
        await one.Locator("#toast-stay").ClickAsync();
        await Expect(one.Locator(".fl-toast")).ToHaveCountAsync(2);
        await two.Locator("#toast-delete").ClickAsync();
        await Expect(Toast(two, "Project deleted")).ToBeVisibleAsync();
        await Overlay.SettledAsync(two);

        await Expect(two.Locator(".fl-toast")).ToHaveCountAsync(1);
        await Expect(one.Locator(".fl-toast")).ToHaveCountAsync(2);
        await Expect(Toast(one, "Project deleted")).ToHaveCountAsync(0);
        await Toast(two, "Project deleted").Locator(".fl-toast__action").ClickAsync();
        await Expect(two.Locator("#toast-model")).ToContainTextAsync("Undo ran 1 times");
        await Expect(one.Locator("#toast-model")).ToContainTextAsync("Undo ran 0 times");
        await Expect(one.Locator(".fl-toast")).ToHaveCountAsync(2);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task PositionPutsTheRegionInItsCornerAndTheNewestToastNearestToIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample, mode);
        await page.Locator("#toast-fail").ClickAsync();
        await page.Locator("#toast-stay").ClickAsync();
        ILocator error = Toast(page, "The changes were not saved");
        ILocator export = Toast(page, "The export is ready");
        await Expect(export).ToBeVisibleAsync();
        int width = await page.EvaluateAsync<int>("document.documentElement.clientWidth");
        int height = await page.EvaluateAsync<int>("document.documentElement.clientHeight");

        var box = await BoxAsync(page.Locator(Region));
        Assert.Equal(320, box.Width, 0.5);
        Assert.Equal(width - 16, box.X + box.Width, 0.5);
        Assert.Equal(height - 16, box.Y + box.Height, 0.5);
        // The error lies beyond the other toast, which is the one at the corner; 8 pixels lie between them.
        var above = await BoxAsync(error);
        var below = await BoxAsync(export);
        Assert.Equal(8, below.Y - (above.Y + above.Height), 0.5);
        Assert.Equal(box.Y + box.Height, below.Y + below.Height, 0.5);

        await page.Locator("#toast-position-topstart").ClickAsync();
        await Expect(page.Locator(Region)).ToHaveClassAsync("fl-toast-region fl-toast-region--top fl-toast-region--start");
        box = await BoxAsync(page.Locator(Region));
        Assert.Equal(16, box.X, 0.5);
        Assert.Equal(16, box.Y, 0.5);
        above = await BoxAsync(export);
        below = await BoxAsync(error);
        Assert.Equal(16, above.Y, 0.5);
        Assert.Equal(8, below.Y - (above.Y + above.Height), 0.5);

        // With no error the list of errors takes no room: the one toast lies at the corner.
        await error.Locator(".fl-toast__close").ClickAsync();
        await Expect(error).ToBeHiddenAsync();
        Assert.Equal(16, (await BoxAsync(export)).Y, 0.5);
        await page.Locator("#toast-position-bottomstart").ClickAsync();
        await Expect(page.Locator(Region)).ToHaveClassAsync("fl-toast-region fl-toast-region--start");
        box = await BoxAsync(export);
        Assert.Equal(16, box.X, 0.5);
        Assert.Equal(height - 16, box.Y + box.Height, 0.5);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InAnInteractiveModeTheFormRaisesAToastAndThePageShowsNoAlert(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);

        await page.Locator("#toast-static-save").ClickAsync();

        await Expect(Toast(page, "Project saved")).ToBeVisibleAsync();
        await Expect(page.Locator("#toast-static-alert")).ToHaveCountAsync(0);
    }

    // With no circuit a toast cannot be the feedback: the page that comes back after the post says it in an alert.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoCircuitTheResultIsAnAlertInThePageThatComesBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        await Expect(page.Locator($"{Region}, {Home}, .fl-toast")).ToHaveCountAsync(0);
        await Expect(page.Locator("#toast-save")).ToBeDisabledAsync();
        await Expect(page.Locator("#toast-static-alert")).ToHaveCountAsync(0);

        await page.Locator("#toast-static-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        ILocator alert = page.Locator("#toast-static-alert");
        await Expect(alert).ToBeVisibleAsync();
        await Expect(alert).ToHaveRoleAsync(AriaRole.Status);
        await Expect(alert).ToHaveClassAsync("fl-alert fl-alert--success");
        await Expect(alert).ToHaveTextAsync("Project saved.");
        await Expect(page.Locator($"{Region}, .fl-toast")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheAlertOfTheReturnPageNeedsNoScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/toast").AbsoluteUri))?.Ok);

        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#toast-static-save").ClickAsync(),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);

        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        await Expect(page.Locator("#toast-static-alert")).ToHaveTextAsync("Project saved.");
        await Expect(page.Locator("#toast-static-alert")).ToHaveRoleAsync(AriaRole.Status);
    }

    // A trimmed WebAssembly publish with no server behind it: the service, the timer of a toast and the place of the
    // region under a dialog. It needs the published site (CONTRIBUTING.md).
    [Fact(Explicit = true)]
    public async Task PublishedStandaloneRaisesAToastEndsItsTimeAndRunsUndoUnderADialog()
    {
        string address = Environment.GetEnvironmentVariable("FLUENTCMS_PUBLISHED_URL")
            ?? throw new InvalidOperationException("Set FLUENTCMS_PUBLISHED_URL to the served standalone wwwroot.");
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        await page.GotoAsync(address);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Toast", Exact = true }).ClickAsync();
        await AssertRegionInAsync(page, Home);

        await page.Locator("#toast-fail").ClickAsync();
        await page.Locator("#toast-short").ClickAsync();
        await Expect(Toast(page, "Draft saved")).ToBeVisibleAsync();
        await Expect(Toast(page, "Draft saved")).ToBeHiddenAsync(new() { Timeout = 8000 });
        await Expect(Toast(page, "The changes were not saved")).ToBeVisibleAsync();

        await page.Locator(DialogOpen).ClickAsync();
        await Expect(page.Locator(Dialog)).ToBeVisibleAsync();
        await HeardAsync(page, 1);
        await AssertRegionInAsync(page, Dialog);
        await page.Locator("#toast-dialog-remove").ClickAsync();
        ILocator removed = Toast(page, "Member removed");
        await Expect(removed).ToBeVisibleAsync();
        await removed.Locator(".fl-toast__action").ClickAsync();
        await Expect(removed).ToBeHiddenAsync();
        await Expect(page.Locator("#toast-team-model")).ToHaveTextAsync("The team has 4 members · Undo ran 1 times");
        await Expect(page.Locator(Dialog)).ToBeVisibleAsync();
    }

    // The rules of the script on a page with no Blazor: which dialog holds the region, and what happens when the dialog
    // or the place of the region leaves the page.
    [Fact]
    public async Task OnAPlainPageTheRegionFollowsTheTopmostModalDialogAndSurvivesItsRemoval()
    {
        const string html = """
            <!doctype html><meta charset="utf-8"><title>Plain</title>
            <link rel="stylesheet" href="_content/FluentCMS.Components/fluentcms-components.css">
            <script type="module" src="_content/FluentCMS.Components/FluentCMS.Components.lib.module.js"></script>
            <main>
              <button id="open-first" command="show-modal" commandfor="first">First</button>
              <dialog id="first" class="fl-dialog"><button id="open-second" command="show-modal" commandfor="second">Second</button></dialog>
              <dialog id="second"><button id="in-second">Inside</button></dialog>
              <dialog id="quiet"><button>Not modal</button></dialog>
              <button id="before">Before</button>
              <dialog id="model" class="fl-dialog" data-fl-overlay-open="0:0"><button id="in-model">Inside</button></dialog>
              <div class="fl-toast-region-home" id="home"><div class="fl-toast-region" id="region" role="region" aria-label="Notifications" popover="manual"><div class="fl-toast"><button id="undo" type="button">Undo</button></div></div></div>
            </main>
            """;
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        Uri url = new(gallery.BaseAddress, "static/plain-toasts.html");
        await page.RouteAsync(url.AbsoluteUri, route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Headers = new Dictionary<string, string> { ["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self'" },
            Body = html,
        }));
        await page.GotoAsync(url.AbsoluteUri);
        ILocator undo = page.Locator("#undo");
        Task InAsync(string parent) => page.WaitForFunctionAsync(
            "parent => { const region = document.getElementById('region'); return region?.parentElement?.id === parent && region.matches(':popover-open'); }", parent);

        // The script shows the region where it stands.
        await InAsync("home");
        Assert.False(await Overlay.IsInertAsync(undo));

        // A dialog that is open and not modal makes nothing inert, so the region stays.
        await page.EvaluateAsync("() => document.getElementById('quiet').show()");
        await Overlay.SettledAsync(page);
        await InAsync("home");
        await page.EvaluateAsync("() => document.getElementById('quiet').close()");

        // A dialog of the library, and over it a plain dialog of the host: the region is in the one on top.
        await page.Locator("#open-first").ClickAsync();
        await InAsync("first");
        Assert.False(await Overlay.IsInertAsync(undo));
        await page.Locator("#open-second").ClickAsync();
        await InAsync("second");
        Assert.False(await Overlay.IsInertAsync(undo));
        Assert.True(await Overlay.IsInertUnderAnotherModalAsync(page.Locator("#open-second")));
        await page.Keyboard.PressAsync("Escape");
        await InAsync("first");
        Assert.False(await Overlay.IsInertAsync(undo));

        // The open dialog is taken out of the page with the region in it: the region goes back to its place.
        await page.EvaluateAsync("() => document.getElementById('first').remove()");
        await InAsync("home");
        Assert.False(await Overlay.IsInertAsync(undo));
        await undo.ClickAsync();

        // The action of a toast opens a dialog in the render that takes the toast away. Focus goes back to the control
        // that had it before the toast, and that control is then the opener: it has focus again when the dialog closes.
        await page.Locator("#before").FocusAsync();
        await undo.FocusAsync();
        await page.EvaluateAsync("() => { document.querySelector('.fl-toast').remove(); document.getElementById('model').setAttribute('data-fl-overlay-open', '1:0'); }");
        await Expect(page.Locator("#model")).ToBeVisibleAsync();
        await InAsync("model");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("#model")).ToBeHiddenAsync();
        await page.Keys().AssertFocusAsync("#before");
        await InAsync("home");

        // The place of the region leaves the page while the region is away in a dialog: the region leaves too.
        await page.EvaluateAsync("() => document.getElementById('second').showModal()");
        await InAsync("second");
        await page.EvaluateAsync("() => document.getElementById('home').remove()");
        await Expect(page.Locator("#region")).ToHaveCountAsync(0);
        Assert.True(await Overlay.IsModalAsync(page.Locator("#second")));
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
