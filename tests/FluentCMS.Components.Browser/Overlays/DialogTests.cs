using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// FlDialog on its gallery page. The rules it shares with the other overlays are proved in OverlayTests; these are the
// dialog's own: its name, its sizes, its first focus, and what closes it without answering a confirmation.
public sealed class DialogTests(GalleryFixture gallery)
{
    private const string Delete = "#dialog-delete";
    private const string DeleteOpen = "#dialog-delete-open";
    private const string Site = "#dialog-site-delete";
    private const string SiteOpen = "#dialog-site-open";
    private const string SiteName = "#dialog-site-name";
    private const string Publish = "#dialog-publish";
    private const string PublishModel = "#dialog-publish-model";
    private const string Key = "#dialog-key";
    private const string KeyOpen = "#dialog-key-open";
    private const string KeyDone = "#dialog-key-done";

    // Where a press gives a button no focus, the script gives focus back, so a test waits for it. The gallery also puts
    // focus on the heading after its first interactive render.
    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample.Page;
    }

    // The browser reports a toggle a task later, and a dialog that is closed again before then was never reported
    // open. A person is slower than a task, so a test waits until .NET has heard the opening before it closes.
    private static Task HeardAsync(ILocator dialog, RenderMode mode, int toggle) =>
        mode.IsInteractive() ? Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", $"1:{toggle}") : Task.CompletedTask;

    private static async Task PressOnAsync(IPage page, string selector, string key = "Enter")
    {
        await page.Locator(selector).FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    [Theory]
    [ModeData]
    public async Task TheKeyboardOpensEachSizeAsANamedModalOnItsFirstControlAndEscapeGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();

        foreach ((string name, string title, string first, int width) in new[]
        {
            ("rename", "Rename project", "#dialog-rename-name", 480),
            ("invite", "Invite a member", "#dialog-invite-email", 640),
            ("files", "Choose files", "#dialog-files-search", 800),
        })
        {
            string opener = $"#dialog-{name}-open";
            ILocator dialog = page.Locator($"#dialog-{name}");
            await PressOnAsync(page, opener, name == "invite" ? "Space" : "Enter");
            await Expect(dialog).ToBeVisibleAsync();
            Assert.True(await Overlay.IsModalAsync(dialog));
            await Expect(dialog).ToHaveRoleAsync(AriaRole.Dialog);
            await Expect(dialog).ToHaveAccessibleNameAsync(title);
            await Expect(dialog.Locator($"h2#dialog-{name}-title")).ToHaveTextAsync(title);
            await Expect(dialog.Locator(".fl-dialog__close")).ToHaveAccessibleNameAsync("Close");
            await keys.AssertFocusAsync(first);
            Assert.True(await Overlay.IsInertAsync(page.Locator(opener)), "The page behind the modal dialog takes focus.");
            await Overlay.AssertTabStaysInsideAsync(page, $"#dialog-{name}");
            var box = await dialog.BoundingBoxAsync() ?? throw new InvalidOperationException("The dialog has no box.");
            Assert.Equal(width, box.Width, 1.0);

            await keys.PressAsync("Escape");
            await Expect(dialog).ToBeHiddenAsync();
            Assert.False(await Overlay.IsModalAsync(dialog));
            await keys.AssertFocusAsync(opener);
            Assert.False(await Overlay.IsInertAsync(page.Locator(opener)), "The page stayed inert after the dialog closed.");
        }
    }

    [Theory]
    [ModeData]
    public async Task AnOrdinaryDialogClosesFromItsButtonsTheBackdropAndItsFormAndGivesFocusBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#dialog-invite");
        const string opener = "#dialog-invite-open";

        // A press each time: in WebKit it gives the button no focus, and the script names the opener.
        await page.Locator(opener).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.Locator(".fl-dialog__close").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(opener);

        await page.Locator(opener).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        // On the backdrop, outside the dialog.
        await page.Mouse.ClickAsync(4, 4);
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(opener);

        await page.Locator(opener).ClickAsync();
        await PressOnAsync(page, "#dialog-invite-cancel");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(opener);

        // The form of the body is sent with Enter in a field: the browser first holds back an address that is none.
        await page.Locator(opener).ClickAsync();
        await keys.AssertFocusAsync("#dialog-invite-email");
        await keys.TypeAsync("ada");
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        await keys.TypeAsync("@example.com");
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(opener);
    }

    [Theory]
    [ModeData(Page = "dialog", Check = PageCheck.Look)]
    public async Task ADescriptionAboveContentLooksAsADescriptionAlone(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        const string look = "el => { const s = getComputedStyle(el); return [s.marginBlockStart, s.marginBlockEnd, s.color]; }";

        ILocator alone = page.Locator("#dialog-delete-description");
        ILocator withContent = page.Locator("#dialog-site-delete-description");
        await Expect(page.Locator(Site)).ToHaveAttributeAsync("aria-describedby", "dialog-site-delete-description");
        Assert.Equal(1, await page.Locator($"{Site} .fl-stack > #dialog-site-delete-description + *").CountAsync());

        string[] expected = await alone.EvaluateAsync<string[]>(look);
        Assert.Equal("0px", expected[0]);
        Assert.Equal("0px", expected[1]);
        Assert.Equal(expected, await withContent.EvaluateAsync<string[]>(look));
        Assert.NotEqual(await page.Locator("#dialog-site-delete-title").EvaluateAsync<string>("el => getComputedStyle(el).color"), expected[2]);
    }

    [Theory]
    [ModeData]
    public async Task AConfirmationIsAnAlertDialogThatOpensOnCancelAndOnlyItsOwnButtonAnswers(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Delete);
        ILocator model = page.Locator("#dialog-delete-model");

        await PressOnAsync(page, DeleteOpen);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(dialog).ToHaveRoleAsync(AriaRole.Alertdialog);
        await Expect(dialog).ToHaveAccessibleNameAsync("Delete this project?");
        await Expect(dialog).ToHaveAccessibleDescriptionAsync("Quarterly report and its 24 files are deleted for every member. This cannot be undone.");
        await keys.AssertFocusAsync("#dialog-delete-cancel");
        Assert.True(await Overlay.IsInertAsync(page.Locator(DeleteOpen)));
        await Overlay.AssertTabStaysInsideAsync(page, Delete);
        await HeardAsync(dialog, mode, 1);

        // A press on the backdrop neither closes an alert dialog nor answers it.
        await page.Mouse.ClickAsync(4, 4);
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));

        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(DeleteOpen);

        await page.Locator(DeleteOpen).ClickAsync();
        await keys.AssertFocusAsync("#dialog-delete-cancel");
        await HeardAsync(dialog, mode, 3);
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(DeleteOpen);

        await page.Locator(DeleteOpen).ClickAsync();
        await HeardAsync(dialog, mode, 5);
        await dialog.Locator(".fl-dialog__close").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(DeleteOpen);
        await Expect(page.Locator("#dialog-project-gone")).ToHaveCountAsync(0);
        if (mode.IsInteractive())
        {
            await Expect(model).ToHaveTextAsync("Project kept · Closed without an answer: 3");
        }

        // The explicit answer: Tab from Cancel to the button of the action, and Enter.
        await PressOnAsync(page, DeleteOpen);
        await keys.AssertFocusAsync("#dialog-delete-cancel");
        await HeardAsync(dialog, mode, 7);
        await keys.TabAsync();
        await keys.AssertFocusAsync("#dialog-delete-confirm");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#dialog-project-gone")).ToBeVisibleAsync();
        await Expect(page.Locator(DeleteOpen)).ToHaveCountAsync(0);
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(dialog));
        Assert.False(await Overlay.IsInertAsync(page.Locator("#dialog-rename-open")));
        if (mode.IsInteractive())
        {
            // The opener left the page in the render that closed the dialog: focus goes to the place around it.
            await keys.AssertFocusAsync("#dialog-project");
            // A close that .NET made is no dismissal; a report of one would come a task after the close.
            await Overlay.SettledAsync(page);
            await Expect(model).ToHaveTextAsync("Project deleted · Closed without an answer: 3");
            await page.Locator("#dialog-project-restore").ClickAsync();
        }
        else
        {
            await Expect(model).ToHaveTextAsync("Project deleted · Closed without an answer: 0");
            await page.GetByRole(AriaRole.Group, new() { Name = "Sample project" }).GetByRole(AriaRole.Link).ClickAsync();
        }

        await Expect(page.Locator(DeleteOpen)).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData]
    public async Task ATypedConfirmationOpensOnItsFieldAndAnIncorrectNameCannotConfirm(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Site);
        ILocator model = page.Locator("#dialog-site-model");
        ILocator name = page.Locator(SiteName);

        await PressOnAsync(page, SiteOpen);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveRoleAsync(AriaRole.Alertdialog);
        await keys.AssertFocusAsync(SiteName);
        await HeardAsync(dialog, mode, 1);

        // The browser holds the form back: with nothing typed, and with a name that is not the name.
        await keys.PressAsync("Enter");
        await page.Locator("#dialog-site-confirm").ClickAsync();
        await name.FocusAsync();
        await keys.TypeAsync("Northwind");
        await keys.PressAsync("Enter");
        await page.Locator("#dialog-site-confirm").ClickAsync();
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await name.EvaluateAsync<bool>("el => el.matches(':invalid')"));
        await Expect(model).ToHaveTextAsync("Site kept");
        await Expect(page.Locator(SiteOpen)).ToHaveCountAsync(1);

        // A page that was changed to send the form all the same: the host checks the name again.
        await page.Locator("#dialog-site-form").EvaluateAsync("form => { form.noValidate = true; form.requestSubmit(); }");
        await Expect(model).ToHaveTextAsync("Site kept: the name did not match");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(SiteOpen)).ToBeVisibleAsync();
        await Expect(page.Locator("#dialog-site-gone")).ToHaveCountAsync(0);

        await PressOnAsync(page, SiteOpen);
        await keys.AssertFocusAsync(SiteName);
        // The browser reports an opening a task after it, and keys typed at once can hold that report back until after
        // the confirm. .NET would then hear the opening last, and its model would leave the dialog open (record 0006).
        await HeardAsync(dialog, mode, 2);
        await Expect(name).ToHaveValueAsync("");
        await keys.TypeAsync("Northwind Journal");
        Assert.True(await name.EvaluateAsync<bool>("el => el.matches(':valid')"));
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#dialog-site-gone")).ToBeVisibleAsync();
        await Expect(model).ToHaveTextAsync("Site deleted");
        await Expect(page.Locator(SiteOpen)).ToHaveCountAsync(0);
        await Expect(dialog).ToBeHiddenAsync();
        if (mode.IsInteractive())
        {
            await keys.AssertFocusAsync("#dialog-site");
        }
    }

    // Escape, the backdrop and the header dismiss nothing: no toggle at all, so no close and show again, and focus
    // stays in the dialog. The named button closes it once and gives focus back.
    [Theory]
    [ModeData]
    public async Task ADialogThatRequiresAnActionClosesOnlyByItsNamedButton(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Key);
        ILocator model = page.Locator("#dialog-key-model");

        await PressOnAsync(page, KeyOpen);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(dialog).ToHaveRoleAsync(AriaRole.Dialog);
        await Expect(dialog).ToHaveAccessibleNameAsync("Copy your new API key");
        await Expect(dialog).ToHaveAttributeAsync("closedby", "none");
        await Expect(dialog.Locator(".fl-dialog__header button, .fl-dialog__header a")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync(KeyDone);
        await keys.AssertFocusNameAsync("Done");
        await HeardAsync(dialog, mode, 1);
        await dialog.EvaluateAsync("el => { window.flKeyToggles = 0; el.addEventListener('toggle', () => window.flKeyToggles++); }");

        await keys.PressAsync("Escape");
        await keys.PressAsync("Escape");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync(KeyDone);

        // The backdrop puts focus on the dialog itself, never on the page, and Tab goes on to the button.
        await page.Mouse.ClickAsync(4, 4);
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        Assert.True(await page.EvaluateAsync<bool>("selector => !!document.activeElement?.closest(selector)", Key), "The backdrop took focus out of the dialog.");
        await keys.TabAsync();
        await keys.AssertFocusAsync(KeyDone);

        // The header holds no control: the keyboard goes round the dialog and only ever reaches its button.
        await Overlay.AssertTabStaysInsideAsync(page, Key, 4);
        await keys.ShiftTabAsync();
        await keys.PressAsync("Escape");
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.flKeyToggles"));
        if (mode.IsInteractive())
        {
            await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
            await Expect(model).ToHaveTextAsync("Closed by Done: 0");
        }

        await page.Locator(KeyDone).FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(dialog));
        await keys.AssertFocusAsync(KeyOpen);
        await Overlay.SettledAsync(page);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flKeyToggles"));
        if (mode.IsInteractive())
        {
            await Expect(model).ToHaveTextAsync("Closed by Done: 1");
            await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "0:2");
        }

        // By the pointer: the backdrop again, then the button.
        await page.Locator(KeyOpen).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(dialog, mode, 3);
        await page.Mouse.ClickAsync(4, 4);
        await Overlay.SettledAsync(page);
        await Expect(dialog).ToBeVisibleAsync();
        await page.Locator(KeyDone).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(KeyOpen);
        if (mode.IsInteractive())
        {
            await Expect(model).ToHaveTextAsync("Closed by Done: 2");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptADialogThatRequiresAnActionClosesOnlyByItsNamedButton(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/dialog").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Key);

        await PressOnAsync(page, KeyOpen);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator(KeyDone)).ToBeFocusedAsync();
        await keys.PressAsync("Escape");
        await page.Mouse.ClickAsync(4, 4);
        // A dialog that closed would still fade for a moment, so the wait comes before the question.
        await page.WaitForTimeoutAsync(400);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await dialog.EvaluateAsync<bool>("el => el.matches(':modal')"));

        await keys.TabAsync();
        await Expect(page.Locator(KeyDone)).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(KeyOpen)).ToBeFocusedAsync();
    }

    // A browser with no closedby closes a dialog on Escape, the default of its cancel event (#258). Chromium has
    // closedby, so the test takes it away before the script loads and sends the cancel itself: the script refuses it for
    // the dialog that requires an action and for no other, and a keydown handler of the page still hears Escape.
    [Theory]
    [ModeData]
    public async Task WithNoClosedbyTheScriptRefusesTheCancelOfADialogThatRequiresAnAction(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync();
        await context.AddInitScriptAsync("delete HTMLDialogElement.prototype.closedBy;");
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/dialog").AbsoluteUri))?.Ok);
        await GalleryFixture.WaitUntilReadyAsync(page, mode);
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        Assert.False(await page.EvaluateAsync<bool>("() => 'closedBy' in HTMLDialogElement.prototype"));
        const string refused = "el => !el.dispatchEvent(new Event('cancel', { cancelable: true }))";
        ILocator dialog = page.Locator(Key);

        await PressOnAsync(page, KeyOpen);
        await Expect(dialog).ToBeVisibleAsync();
        await HeardAsync(dialog, mode, 1);
        await dialog.EvaluateAsync("el => { window.flEscapes = 0; el.addEventListener('keydown', e => e.key === 'Escape' && window.flEscapes++); }");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flEscapes"));
        Assert.True(await dialog.EvaluateAsync<bool>(refused), "The cancel of a dialog that requires an action kept its default.");
        await Expect(dialog).ToBeVisibleAsync();
        await page.Locator(KeyDone).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();

        ILocator rename = page.Locator("#dialog-rename");
        await PressOnAsync(page, "#dialog-rename-open");
        await Expect(rename).ToBeVisibleAsync();
        Assert.False(await rename.EvaluateAsync<bool>(refused), "The cancel of an ordinary dialog was refused.");
    }

    // Cancel and Escape are heard by .NET as a close, and the field starts empty the next time.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ClosingATypedConfirmationWithoutAnAnswerClearsWhatWasTyped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Site);
        ILocator name = page.Locator(SiteName);

        await PressOnAsync(page, SiteOpen);
        await keys.AssertFocusAsync(SiteName);
        // Focus is on the field before the browser reports the opening, and the keys can hold that report back until
        // after Escape: the page would then report no toggle at all.
        await HeardAsync(dialog, mode, 1);
        await keys.TypeAsync("Northwind Journal");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync(SiteOpen);
        await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "0:2");
        await Expect(page.Locator("#dialog-site-model")).ToHaveTextAsync("Site kept");
        await Expect(page.Locator(SiteOpen)).ToBeVisibleAsync();

        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(name).ToHaveValueAsync("");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DotNetOpensAndClosesTheDialogAndHearsOnlyWhatThePageDid(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Publish);
        ILocator model = page.Locator(PublishModel);

        await page.Locator("#dialog-publish-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        Assert.True(await Overlay.IsInertAsync(page.Locator("#dialog-publish-native")));
        await Expect(model).ToHaveTextAsync("Dialog open · Changes heard: 0 · Closed by the page: 0 · Saved: 0");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(model).ToHaveTextAsync("Dialog closed · Changes heard: 1 · Closed by the page: 1 · Saved: 0");
        await keys.AssertFocusAsync("#dialog-publish-open");

        await page.Locator("#dialog-publish-native").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(model).ToHaveTextAsync("Dialog open · Changes heard: 2 · Closed by the page: 1 · Saved: 0");
        await page.Locator("#dialog-publish-save").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsModalAsync(dialog));
        await Overlay.SettledAsync(page);
        await Expect(model).ToHaveTextAsync("Dialog closed · Changes heard: 2 · Closed by the page: 1 · Saved: 1");
        await keys.AssertFocusAsync("#dialog-publish-native");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostThatKeepsItsValueShowsTheDialogAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Publish);
        ILocator model = page.Locator(PublishModel);
        ILocator keep = page.Locator("#dialog-publish-keep");

        await page.Locator("#dialog-publish-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await keep.CheckAsync();
        await keys.PressAsync("Escape");
        await Expect(model).ToContainTextAsync("Dialog open · Changes heard: 1");
        await Expect(dialog).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#dialog-publish').matches(':modal')");

        await keep.UncheckAsync();
        await page.Locator("#dialog-publish-cancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(model).ToContainTextAsync("Dialog closed · Changes heard: 2");
        await keys.AssertFocusAsync("#dialog-publish-open");
    }

    // No page of the gallery renders a dialog open, so the response of the server is changed on its way.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AnOpenStateThatTheServerRendersIsCarriedOutWhenThePageLoads(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/dialog");
        bool changed = false;
        await page.RouteAsync(address.AbsoluteUri, async route =>
        {
            IAPIResponse response = await route.FetchAsync();
            // What the component renders for Open in static mode; a closed dialog carries no state there.
            string body = Regex.Replace(await response.TextAsync(), """<dialog(?![^>]*data-fl-overlay-open)([^>]*id="dialog-publish"[^>]*)>""", tag =>
            {
                changed = true;
                return $"<dialog{tag.Groups[1].Value} data-fl-overlay-open=\"1:0\">";
            });
            await route.FulfillAsync(new() { Response = response, Body = body });
        });
        await page.GotoAsync(address.AbsoluteUri);
        Assert.True(changed, "The response of the server held no dialog to change.");
        ILocator dialog = page.Locator(Publish);

        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        Assert.True(await Overlay.IsInertAsync(page.Locator("#dialog-publish-native")));
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        Assert.False(await Overlay.IsInertAsync(page.Locator("#dialog-publish-native")));
    }

    // A trimmed WebAssembly publish with no server behind it. It needs the published site (CONTRIBUTING.md).
    [Fact(Explicit = true)]
    public async Task PublishedStandaloneConfirmsOnlyWithTheTypedNameAndHearsTheDialog()
    {
        string address = Environment.GetEnvironmentVariable("FLUENTCMS_PUBLISHED_URL")
            ?? throw new InvalidOperationException("Set FLUENTCMS_PUBLISHED_URL to the served standalone wwwroot.");
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        await page.GotoAsync(address);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Dialog", Exact = true }).ClickAsync();
        KeyboardDriver keys = page.Keys();
        ILocator publish = page.Locator(Publish);
        ILocator model = page.Locator(PublishModel);

        await page.Locator("#dialog-publish-open").ClickAsync();
        await Expect(publish).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(publish));
        await keys.PressAsync("Escape");
        await Expect(model).ToHaveTextAsync("Dialog closed · Changes heard: 1 · Closed by the page: 1 · Saved: 0");

        await PressOnAsync(page, SiteOpen);
        await keys.AssertFocusAsync(SiteName);
        await keys.TypeAsync("Northwind");
        await keys.PressAsync("Enter");
        await Overlay.SettledAsync(page);
        await Expect(page.Locator(Site)).ToBeVisibleAsync();
        await Expect(page.Locator("#dialog-site-model")).ToHaveTextAsync("Site kept");
        await keys.TypeAsync(" Journal");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#dialog-site-gone")).ToBeVisibleAsync();
        await Expect(page.Locator("#dialog-site-model")).ToHaveTextAsync("Site deleted");
        await keys.AssertFocusAsync("#dialog-site");
    }

    // The path with no circuit and no script at all: the commands, the modality, the first focus and the form are native.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptTheDialogOpensHoldsFocusClosesAndConfirmsByNativeCommandsAlone(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/dialog").AbsoluteUri))?.Ok);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Delete);
        ILocator invite = page.Locator("#dialog-invite");

        await PressOnAsync(page, "#dialog-invite-open");
        await Expect(invite).ToBeVisibleAsync();
        Assert.True(await invite.EvaluateAsync<bool>("el => el.matches(':modal')"));
        await Expect(page.Locator("#dialog-invite-email")).ToBeFocusedAsync();
        await page.Mouse.ClickAsync(4, 4);
        await Expect(invite).ToBeHiddenAsync();

        await PressOnAsync(page, DeleteOpen);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await dialog.EvaluateAsync<bool>("el => el.matches(':modal')"));
        await Expect(page.Locator("#dialog-delete-cancel")).ToBeFocusedAsync();
        await page.Mouse.ClickAsync(4, 4);
        // A dialog that closed would still fade for a moment, so the wait comes before the question.
        await page.WaitForTimeoutAsync(400);
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await dialog.EvaluateAsync<bool>("el => el.matches(':modal')"));
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(DeleteOpen)).ToBeFocusedAsync();

        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(DeleteOpen)).ToBeFocusedAsync();

        // A name that is not the name is held back by the browser, with no script to help it.
        await PressOnAsync(page, SiteOpen);
        await Expect(page.Locator(SiteName)).ToBeFocusedAsync();
        await keys.TypeAsync("Northwind");
        await keys.PressAsync("Enter");
        await page.Locator("#dialog-site-confirm").ClickAsync();
        await Expect(page.Locator(Site)).ToBeVisibleAsync();
        await Expect(page.Locator("#dialog-site-gone")).ToHaveCountAsync(0);
        // By the keyboard: a press may only take away the message that the browser shows at the field.
        await PressOnAsync(page, "#dialog-site-cancel");
        await Expect(page.Locator(Site)).ToBeHiddenAsync();

        await PressOnAsync(page, DeleteOpen);
        await keys.TabAsync();
        await Expect(page.Locator("#dialog-delete-confirm")).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#dialog-project-gone")).ToBeVisibleAsync();
        await Expect(page.Locator(DeleteOpen)).ToHaveCountAsync(0);
    }
}
