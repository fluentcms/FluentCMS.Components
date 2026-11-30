using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The rules that the dialog, the drawer, the menu and the popover share, on the specimens of the Overlays page.
public sealed class OverlayTests(GalleryFixture gallery)
{
    private const string Dialog = "#overlay-dialog";
    private const string Invite = "#overlay-invite";
    private const string InviteAgain = "#overlay-invite-again";
    private const string Rename = "#overlay-rename";
    private const string Popover = "#overlay-popover";
    private const string Notes = "#overlay-notes";
    private const string Model = "#overlay-controlled-model";

    // The script gives a popover button its aria-expanded after it has added its listeners, so the attribute says
    // that a press will be heard. In static mode nothing else waits for the script.
    private static Task ReadyAsync(IPage page) => Expect(page.Locator(Rename)).ToHaveAttributeAsync("aria-expanded", "false");

    private static async Task<IPage> OpenAsync(GalleryPage sample)
    {
        await ReadyAsync(sample.Page);
        return sample.Page;
    }

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    [Theory]
    [ModeData]
    public async Task TheKeyboardOpensTheDialogAsAModalThatHoldsFocusAndEscapeGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);

        await PressOnAsync(page, Invite);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync("#overlay-dialog-email");
        Assert.True(await Overlay.IsInertAsync(page.Locator(Notes)), "The page behind the modal dialog takes focus.");
        await Overlay.AssertTabStaysInsideAsync(page, Dialog);

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync(Invite);
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)), "The page stayed inert after the dialog closed.");

        await PressOnAsync(page, InviteAgain, "Space");
        await Expect(dialog).ToBeVisibleAsync();
        await PressOnAsync(page, "#overlay-dialog-cancel");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(InviteAgain);
    }

    // A press gives a button no focus in WebKit, so there the browser has no opener to go back to.
    [Theory]
    [ModeData]
    public async Task AfterAPointerOpeningEveryWayToCloseGivesFocusToTheButtonThatOpened(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);

        await page.Locator(InviteAgain).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(InviteAgain);

        await page.Locator(Invite).ClickAsync();
        await dialog.Locator(".fl-dialog__close").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Invite);

        await page.Locator(InviteAgain).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        // On the backdrop, outside the dialog.
        await page.Mouse.ClickAsync(4, 4);
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(InviteAgain);

        await page.Locator(Invite).ClickAsync();
        await page.Locator("#overlay-dialog-cancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Invite);
    }

    [Theory]
    [ModeData]
    public async Task APopoverInsideTheDialogClosesFirstAndGivesFocusBackInsideTheDialog(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        ILocator roles = page.Locator("#overlay-roles");
        ILocator rolesButton = page.Locator("#overlay-roles-open");

        await page.Locator(Invite).ClickAsync();
        await rolesButton.ClickAsync();
        await Expect(roles).ToBeVisibleAsync();
        await Expect(rolesButton).ToHaveAttributeAsync("aria-expanded", "true");
        Assert.False(await Overlay.IsModalAsync(roles));

        await keys.PressAsync("Escape");
        await Expect(roles).ToBeHiddenAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(rolesButton).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync("#overlay-roles-open");

        await keys.PressAsync("Enter");
        await Expect(roles).ToBeVisibleAsync();
        await PressOnAsync(page, "#overlay-roles-close");
        await Expect(roles).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#overlay-roles-open");

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Invite);
    }

    [Theory]
    [ModeData]
    public async Task APopoverIsNotModalAndGivesFocusBackUnlessThePressChoseAnotherControl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Popover);
        ILocator button = page.Locator(Rename);

        await button.ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        Assert.False(await Overlay.IsModalAsync(popover));
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)), "The page beside an open popover is inert.");
        await Expect(popover).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Rename);

        // A press on another control closes the popover, and that control keeps focus.
        await PressOnAsync(page, Rename);
        await keys.AssertFocusAsync("#overlay-popover-name");
        await page.Locator(Notes).ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync(Notes);

        // A press on no control leaves focus on the page, and the opener takes it.
        await button.ClickAsync();
        await keys.AssertFocusAsync("#overlay-popover-name");
        await page.Locator("#popover > h2").ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Rename);

        await PressOnAsync(page, Rename);
        await PressOnAsync(page, "#overlay-popover-cancel");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Rename);
    }

    // The dialog closes the popover that holds its opener, so that opener is hidden when the dialog closes.
    [Theory]
    [ModeData]
    public async Task ADialogOpenedFromAPopoverGivesFocusToTheButtonOfThePopover(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator actions = page.Locator("#overlay-actions");
        ILocator actionsButton = page.Locator("#overlay-actions-open");
        ILocator archive = page.Locator("#overlay-archive");

        await actionsButton.ClickAsync();
        await page.Locator("#overlay-archive-open").ClickAsync();
        await Expect(archive).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(archive));
        await Expect(actions).ToBeHiddenAsync();
        await Expect(actionsButton).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.AssertFocusAsync("#overlay-archive-cancel");
        await keys.PressAsync("Escape");
        await Expect(archive).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#overlay-actions-open");

        await keys.PressAsync("Enter");
        await Expect(actions).ToBeVisibleAsync();
        await PressOnAsync(page, "#overlay-archive-open");
        await Expect(archive).ToBeVisibleAsync();
        await keys.PressAsync("Enter");
        await Expect(archive).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#overlay-actions-open");
    }

    // In an interactive mode .NET removes the opener and closes the dialog in one render. A static page has no .NET
    // to change it, so there the test takes the opener out and closes the dialog with the keyboard.
    [Theory]
    [ModeData]
    public async Task WhenTheOpenerLeavesThePageWhileTheDialogIsOpenFocusGoesToThePlaceAroundIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#overlay-discard");

        await PressOnAsync(page, "#overlay-discard-open");
        await Expect(dialog).ToBeVisibleAsync();
        await keys.AssertFocusAsync("#overlay-discard-cancel");
        if (mode.IsInteractive())
        {
            // .NET has heard that the page opened the dialog, so its render that closes it is the newer word.
            await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
            await page.Locator("#overlay-discard-confirm").ClickAsync();
            await Expect(page.Locator("#overlay-draft-gone")).ToBeVisibleAsync();
        }
        else
        {
            await page.Locator("#overlay-discard-open").EvaluateAsync("el => el.remove()");
            await keys.PressAsync("Escape");
        }

        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#overlay-discard-open")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync("#overlay-draft");
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)));

        if (mode.IsInteractive())
        {
            // The new opener is another element, opened by a press this time.
            await page.Locator("#overlay-draft-restore").ClickAsync();
            await page.Locator("#overlay-discard-open").ClickAsync();
            await Expect(dialog).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await Expect(dialog).ToBeHiddenAsync();
            await keys.AssertFocusAsync("#overlay-discard-open");
        }
    }

    [Theory]
    [ModeData]
    public async Task WhenAnOpenDialogLeavesThePageFocusGoesBackToItsOpenerAndThePageIsUsable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#overlay-notice");

        // A press, so that in WebKit the browser never gave the opener focus.
        await page.Locator("#overlay-notice-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        if (mode.IsInteractive())
        {
            await page.Locator("#overlay-notice-remove").ClickAsync();
        }
        else
        {
            await dialog.EvaluateAsync("el => el.remove()");
        }

        await Expect(dialog).ToHaveCountAsync(0);
        await keys.AssertFocusAsync("#overlay-notice-open");
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)));

        if (mode.IsInteractive())
        {
            await page.Locator("#overlay-notice-restore").ClickAsync();
            await PressOnAsync(page, "#overlay-notice-open");
            await Expect(dialog).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await keys.AssertFocusAsync("#overlay-notice-open");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WhenAnOpenPopoverLeavesThePageFocusGoesBackToItsOpenerUnlessItIsOnAnotherControl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator(Popover);
        string markup = await popover.EvaluateAsync<string>("el => el.outerHTML");

        await PressOnAsync(page, Rename);
        await keys.AssertFocusAsync("#overlay-popover-name");
        await popover.EvaluateAsync("el => el.remove()");
        await keys.AssertFocusAsync(Rename);
        await Expect(page.Locator(Rename)).ToHaveAttributeAsync("aria-expanded", "false");

        await page.Locator(Rename).EvaluateAsync("(el, markup) => el.insertAdjacentHTML('afterend', markup)", markup);
        await page.Locator(Rename).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        // Focus moves with no press, which would have closed the popover.
        await page.Locator(Notes).FocusAsync();
        await Expect(popover).ToBeVisibleAsync();
        await popover.EvaluateAsync("el => el.remove()");
        await Expect(page.Locator(Rename)).ToHaveAttributeAsync("aria-expanded", "false");
        await Overlay.SettledAsync(page);
        await keys.AssertFocusAsync(Notes);
    }

    [Theory]
    [ModeData]
    public async Task ThePageReportsEachToggleOfAnOverlayWithAStateOnceWithItsNumber(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        await page.EvaluateAsync("""
            () => {
              window.overlayToggles = [];
              document.addEventListener('floverlaytoggle', e => window.overlayToggles.push(`${e.target.id} ${e.detail.sequence} ${e.detail.open}`));
            }
            """);

        // The browser reports a toggle a task later, and an overlay that is closed again before then was never
        // reported open. So each step waits for its report, as a person is slower than a task.
        async Task ReportedAsync(int count)
        {
            try
            {
                await page.WaitForFunctionAsync("count => window.overlayToggles.length >= count", count, new() { Timeout = 5000 });
            }
            catch (TimeoutException)
            {
                Assert.Fail($"Toggle {count} was not reported. Reported: {string.Join(", ", await page.EvaluateAsync<string[]>("window.overlayToggles"))}");
            }
        }

        await PressOnAsync(page, "#overlay-controlled-native");
        await Expect(page.Locator("#overlay-controlled")).ToBeVisibleAsync();
        await ReportedAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("#overlay-controlled")).ToBeHiddenAsync();
        await ReportedAsync(2);
        await PressOnAsync(page, "#overlay-tip-invoker");
        await Expect(page.Locator("#overlay-tip")).ToBeVisibleAsync();
        await ReportedAsync(3);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("#overlay-tip")).ToBeHiddenAsync();
        await ReportedAsync(4);
        // An overlay with no state attribute reports nothing.
        await PressOnAsync(page, Invite);
        await Expect(page.Locator(Dialog)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator(Dialog)).ToBeHiddenAsync();
        await page.Keys().AssertFocusAsync(Invite);
        await Overlay.SettledAsync(page);

        Assert.Equal(
            ["overlay-controlled 1 true", "overlay-controlled 2 false", "overlay-tip 1 true", "overlay-tip 2 false"],
            await page.EvaluateAsync<string[]>("window.overlayToggles"));
        if (mode.IsInteractive())
        {
            await Expect(page.Locator(Model)).ToHaveTextAsync("Dialog closed · Toggles heard: 2 · Tip closed · Toggles heard: 2");
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DotNetOpensAndClosesTheDialogAndHearsOnlyWhatThePageDid(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#overlay-controlled");
        ILocator model = page.Locator(Model);

        // A press: in WebKit the button that asked .NET has no focus, and is the opener all the same.
        await page.Locator("#overlay-controlled-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        Assert.True(await Overlay.IsInertAsync(page.Locator(Notes)));
        await Expect(model).ToContainTextAsync("Dialog open · Toggles heard: 0");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(model).ToContainTextAsync("Dialog closed · Toggles heard: 1");
        await keys.AssertFocusAsync("#overlay-controlled-open");

        await page.Locator("#overlay-controlled-native").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(model).ToContainTextAsync("Dialog open · Toggles heard: 2");
        await page.Locator("#overlay-controlled-save").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(dialog));
        await Expect(model).ToContainTextAsync("Dialog closed · Toggles heard: 2");
        await keys.AssertFocusAsync("#overlay-controlled-native");

        await PressOnAsync(page, "#overlay-controlled-open");
        await Expect(dialog).ToBeVisibleAsync();
        await PressOnAsync(page, "#overlay-controlled-save");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(model).ToContainTextAsync("Dialog closed · Toggles heard: 2");
        await keys.AssertFocusAsync("#overlay-controlled-open");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AModelThatRefusesToCloseShowsTheDialogAgainAndARenderLeavesItOpen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#overlay-controlled");
        ILocator model = page.Locator(Model);
        ILocator keep = page.Locator("#overlay-controlled-keep");

        await page.Locator("#overlay-controlled-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.EvaluateAsync("el => { window.retainedDialog = el; }");
        // The checkbox renders the page while the dialog is open.
        await keep.CheckAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));

        await keys.PressAsync("Escape");
        await Expect(model).ToContainTextAsync("Dialog open · Toggles heard: 1");
        await Expect(dialog).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#overlay-controlled').matches(':modal')");
        Assert.True(await dialog.EvaluateAsync<bool>("el => el === window.retainedDialog"));

        await keep.UncheckAsync();
        await page.Locator("#overlay-controlled-cancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(model).ToContainTextAsync("Dialog closed · Toggles heard: 2");
        // The opener of the first opening, although the model showed the dialog a second time.
        await keys.AssertFocusAsync("#overlay-controlled-open");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DotNetOpensThePopoverAgainstItsButtonAndItIsNotModal(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator tip = page.Locator("#overlay-tip");
        ILocator invoker = page.Locator("#overlay-tip-invoker");
        ILocator model = page.Locator(Model);

        await page.Locator("#overlay-tip-open").ClickAsync();
        await Expect(tip).ToBeVisibleAsync();
        Assert.False(await Overlay.IsModalAsync(tip));
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)));
        await Expect(invoker).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(model).ToContainTextAsync("Tip open · Toggles heard: 0");
        // Under its button, as after a press on the button: the script named the button when it showed the popover.
        var button = await invoker.BoundingBoxAsync() ?? throw new InvalidOperationException("The invoker has no box.");
        var panel = await tip.BoundingBoxAsync() ?? throw new InvalidOperationException("The popover has no box.");
        Assert.InRange(panel.Y - (button.Y + button.Height), 0, 16);
        Assert.InRange(panel.X - button.X, -1, 1);

        await keys.PressAsync("Escape");
        await Expect(tip).ToBeHiddenAsync();
        await Expect(invoker).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(model).ToContainTextAsync("Tip closed · Toggles heard: 1");
        await keys.AssertFocusAsync("#overlay-tip-open");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AfterAnEnhancedNavigationToThePageTheOverlaysGiveFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tokens");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await WatchEnhancedLoadAsync(page);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Overlays" }).ClickAsync();
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        await ReadyAsync(page);

        await page.Locator(InviteAgain).ClickAsync();
        await Expect(page.Locator(Dialog)).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(page.Locator(Dialog)));
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync(InviteAgain);

        await page.Locator(Rename).ClickAsync();
        await Expect(page.Locator(Rename)).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync(Rename);
    }

    // An enhanced navigation writes the server's attributes over the dialog it keeps, and the open attribute is the
    // browser's. Without it the dialog is out of sight and still modal, so the page cannot be used.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AnEnhancedNavigationWhileADialogIsOpenClosesItAndLeavesThePageUsable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        await WatchEnhancedLoadAsync(page);

        await PressOnAsync(page, Invite);
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.EvaluateAsync("el => { window.retainedDialog = el; }");
        // A click made by script reaches the link behind the modal dialog.
        await page.GetByRole(AriaRole.Group, new() { Name = "Density" }).GetByRole(AriaRole.Link, new() { Name = "Compact" }).EvaluateAsync("el => el.click()");
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");

        Assert.True(await dialog.EvaluateAsync<bool>("el => el === window.retainedDialog"));
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsOpenAsync(dialog));
        Assert.False(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync(Invite);
        await page.Locator(Notes).ClickAsync();
        await keys.AssertFocusAsync(Notes);

        await PressOnAsync(page, Invite);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
    }

    // The server's response is changed on its way, since no page of the gallery renders an overlay open.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AfterAnEnhancedNavigationAnOverlayWithAStateFollowsTheMarkupOfTheServer(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "overlays");
        IPage page = await OpenAsync(sample);
        ILocator tip = page.Locator("#overlay-tip");
        ILocator dialog = page.Locator("#overlay-controlled");
        ILocator density = page.GetByRole(AriaRole.Group, new() { Name = "Density" });
        await WatchEnhancedLoadAsync(page);

        // The server says closed, and the page had opened the popover.
        await PressOnAsync(page, "#overlay-tip-invoker");
        await Expect(tip).ToBeVisibleAsync();
        await density.GetByRole(AriaRole.Link, new() { Name = "Compact" }).EvaluateAsync("el => el.click()");
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
        await Expect(tip).ToBeHiddenAsync();
        await Expect(page.Locator("#overlay-tip-invoker")).ToHaveAttributeAsync("aria-expanded", "false");

        // The server says open.
        bool changed = false;
        await page.RouteAsync(new Regex(@"/overlays(\?.*)?$"), async route =>
        {
            IAPIResponse response = await route.FetchAsync();
            string body = Regex.Replace(await response.TextAsync(), """<dialog[^>]*id="overlay-controlled"[^>]*>""", tag =>
            {
                changed = true;
                return tag.Value.Replace("data-fl-overlay-open=\"0:0\"", "data-fl-overlay-open=\"1:0\"");
            });
            await route.FulfillAsync(new() { Response = response, Body = body });
        });
        await page.EvaluateAsync("() => { window.sawEnhancedLoad = false; }");
        await density.GetByRole(AriaRole.Link, new() { Name = "Comfortable" }).EvaluateAsync("el => el.click()");
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        Assert.True(changed, "The response of the server held no dialog to change.");
        await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:0");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsInertAsync(page.Locator(Notes)));
    }

    // What the browser does alone: everything but the opener after a press in WebKit, the removal cases, the state
    // of aria-expanded and the state of .NET.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheOverlaysOpenCloseAndGiveFocusBackAfterAKeyboardOpening(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/overlays").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        ILocator popover = page.Locator(Popover);

        await PressOnAsync(page, Invite);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync("#overlay-dialog-email");
        await Overlay.AssertTabStaysInsideAsync(page, Dialog);
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Invite);

        await page.Locator(InviteAgain).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await page.Mouse.ClickAsync(4, 4);
        await Expect(dialog).ToBeHiddenAsync();

        await PressOnAsync(page, Rename);
        await Expect(popover).ToBeVisibleAsync();
        Assert.False(await Overlay.IsModalAsync(popover));
        Assert.Null(await page.Locator(Rename).GetAttributeAsync("aria-expanded"));
        await keys.PressAsync("Escape");
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Rename);

        await page.Locator(Rename).ClickAsync();
        await Expect(popover).ToBeVisibleAsync();
        await page.Locator(Notes).ClickAsync();
        await Expect(popover).ToBeHiddenAsync();
        await keys.AssertFocusAsync(Notes);
    }

    // The initializer on a page with no Blazor: a state that plain script writes is carried out and reported.
    [Fact]
    public async Task OnAPlainPageTheModuleCarriesOutAStateAndGivesFocusBack()
    {
        const string html = """
            <!doctype html><meta charset="utf-8"><title>Plain</title>
            <script type="module" src="_content/FluentCMS.Components/FluentCMS.Components.lib.module.js"></script>
            <main>
              <div id="place" tabindex="-1"><button id="opener" command="show-modal" commandfor="plain">Open</button></div>
              <button id="other">Other</button>
              <dialog id="plain" class="fl-drawer" data-fl-overlay-open="0:0"><button id="inside">Inside</button></dialog>
              <button id="tip-button" popovertarget="tip">Tip</button>
              <div id="tip" class="fl-menu" popover data-fl-overlay-open="0:0"><button id="item">Item</button></div>
            </main>
            """;
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        Uri url = new(gallery.BaseAddress, "static/plain-overlays.html");
        await page.RouteAsync(url.AbsoluteUri, route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Headers = new Dictionary<string, string> { ["Content-Security-Policy"] = "default-src 'none'; script-src 'self'" },
            Body = html,
        }));
        await page.GotoAsync(url.AbsoluteUri);
        Assert.False(await page.EvaluateAsync<bool>("() => 'Blazor' in window"));
        // The script names the state of a popover button once it listens.
        await Expect(page.Locator("#tip-button")).ToHaveAttributeAsync("aria-expanded", "false");
        await page.EvaluateAsync("""
            () => {
              window.toggles = [];
              document.addEventListener('floverlaytoggle', e => window.toggles.push(`${e.target.id} ${e.detail.sequence} ${e.detail.open}`));
            }
            """);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#plain");
        ILocator tip = page.Locator("#tip");

        await page.Locator("#other").FocusAsync();
        await dialog.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '1:0')");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync("#inside");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#other");
        await page.WaitForFunctionAsync("() => window.toggles.length === 1");

        // The model answers the first toggle and still says open.
        await dialog.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '1:1')");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '0:1')");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#other");

        // An answer to an older toggle does not undo a newer one of the page.
        await PressOnAsync(page, "#opener");
        await Expect(dialog).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => window.toggles.length === 2");
        await dialog.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '0:1')");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        await page.Locator("#opener").EvaluateAsync("el => el.remove()");
        await dialog.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '0:2')");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#place");

        await tip.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '1:0')");
        await Expect(tip).ToBeVisibleAsync();
        Assert.False(await Overlay.IsModalAsync(tip));
        await Expect(page.Locator("#tip-button")).ToHaveAttributeAsync("aria-expanded", "true");
        await tip.EvaluateAsync("el => el.setAttribute('data-fl-overlay-open', '0:0')");
        await Expect(tip).ToBeHiddenAsync();
        await Expect(page.Locator("#tip-button")).ToHaveAttributeAsync("aria-expanded", "false");
        Assert.Equal(["plain 1 false", "plain 2 true"], await page.EvaluateAsync<string[]>("window.toggles"));
    }

    // The listener is added after the one of the package, so it runs after the package has seen the navigation.
    private static async Task WatchEnhancedLoadAsync(IPage page)
    {
        await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        await page.EvaluateAsync("() => Blazor.addEventListener('enhancedload', () => window.sawEnhancedLoad = true)");
    }
}
