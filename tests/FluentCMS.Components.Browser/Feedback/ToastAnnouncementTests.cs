using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

// IFlToastService.Announce and the toasts share one pair of live regions (the Announce section of the Toast page).
// These tests count what is inserted into a live region of the page, which is what a screen reader is sent. They do
// not show what one says: that is the manual pass of issue 99, and real Safari is issue 142.
public sealed class ToastAnnouncementTests(GalleryFixture gallery)
{
    private const string Region = ".fl-toast-region";
    private const string Home = ".fl-toast-region-home";
    private const string Dialog = "#announce-dialog";
    private const string Step = "Import half done: 5 of 10 pages";
    private const string Saved = "Page saved";
    private const string Failed = "The page was not published";

    internal sealed class Insertion
    {
        public string Live { get; set; } = "";
        public string Text { get; set; } = "";
    }

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample.Page;
    }

    // Records each node that a render puts into a live region of the page, once: a node whose ancestor came in the
    // same batch is part of that insertion. A region that the script moves is no live region itself, so a move is
    // not counted here; whether a screen reader reads a moved region again is case 6 of decision record 0008.
    internal static async Task RecordAsync(IPage page) => await page.EvaluateAsync("""
        () => {
            window.flInserted = [];
            const live = '[aria-live]:not([aria-live=off]), [role=status], [role=alert], [role=log]';
            new MutationObserver(records => {
                const added = new Set(records.flatMap(record => [...record.addedNodes]));
                for (const node of added) {
                    const element = node.nodeType === 1 ? node : node.parentElement;
                    const region = element?.closest(live);
                    if (!region) continue;
                    let parent = node.parentNode;
                    while (parent && parent !== region && !added.has(parent)) parent = parent.parentNode;
                    if (added.has(parent)) continue;
                    const text = node.textContent.trim();
                    if (text) window.flInserted.push({ live: region.getAttribute('aria-live') ?? region.getAttribute('role'), text });
                }
            }).observe(document.body, { childList: true, subtree: true, characterData: true });
        }
        """);

    internal static async Task<Insertion[]> InsertedAsync(IPage page) =>
        await page.EvaluateAsync<Insertion[]>("() => window.flInserted");

    // Each insertion as its politeness and the title it starts with: a toast also holds its second line.
    private static async Task<string[]> SaidAsync(IPage page) =>
        [.. (await InsertedAsync(page)).Select(insertion => $"{insertion.Live}: {new[] { Saved, Step, Failed }.FirstOrDefault(insertion.Text.StartsWith) ?? insertion.Text}")];

    private static ILocator Toast(IPage page, string title) => page.Locator(".fl-toast", new() { HasText = title });

    private static async Task AssertFocusIdAsync(IPage page, string id) =>
        Assert.Equal(id, await page.EvaluateAsync<string>("() => document.activeElement?.id"));

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ASaveAStepAndAnErrorAreEachInsertedOnceIntoOnePairOfLiveRegions(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);

        // The pair is live, shown and empty before anything is said.
        await Expect(page.Locator($"{Home} > {Region}")).ToHaveCountAsync(1);
        await page.WaitForFunctionAsync("selector => document.querySelector(selector).matches(':popover-open')", Region);
        Assert.Equal(["assertive", "polite"], await page.Locator($"{Region} > .fl-toast-region__list").EvaluateAllAsync<string[]>("lists => lists.map(list => list.getAttribute('aria-live'))"));
        await Expect(page.Locator($"{Region} > .fl-toast-region__list > *")).ToHaveCountAsync(0);
        await RecordAsync(page);

        // The save: the toast is the one owner of its words.
        await page.Locator("#announce-save").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Toast(page, Saved)).ToBeVisibleAsync();
        Assert.Equal([$"polite: {Saved}"], await SaidAsync(page));

        // The step: no toast, one unseen insertion, and the page shows the step in words that are no live region.
        await page.Locator("#announce-progress").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        ILocator announced = page.Locator($"{Region} > [aria-live=polite] > .fl-toast-region__announcement");
        await Expect(announced).ToHaveTextAsync(Step);
        await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(1);
        await Expect(page.Locator("#announce-model")).ToContainTextAsync("5 of 10 pages imported");
        Assert.True(await page.Locator("#announce-model").EvaluateAsync<bool>("el => !el.closest('[aria-live], [role=status], [role=alert]')"));
        await Expect(page.Locator("#announce-inline")).ToHaveCountAsync(0);
        await AssertFocusIdAsync(page, "announce-progress");

        // The error: assertive, once, and it stays with its action.
        await page.Locator("#announce-fail").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Toast(page, Failed)).ToBeVisibleAsync();
        await AssertFocusIdAsync(page, "announce-fail");
        Assert.Equal([$"polite: {Saved}", $"polite: {Step}", $"assertive: {Failed}"], await SaidAsync(page));

        // The announcement and the save leave by their time; the error stays, and nothing is inserted as they go.
        await Expect(announced).ToHaveCountAsync(0, new() { Timeout = 8000 });
        await Expect(Toast(page, Saved)).ToHaveCountAsync(0, new() { Timeout = 8000 });
        await Expect(Toast(page, Failed)).ToBeVisibleAsync();
        Assert.Equal(3, (await SaidAsync(page)).Length);

        // The same words twice are two insertions, and two elements while both are there.
        await page.Locator("#announce-progress").ClickAsync();
        await page.Locator("#announce-progress").ClickAsync();
        await Expect(announced).ToHaveCountAsync(2);
        Assert.Equal(3, (await SaidAsync(page)).Count(said => said == $"polite: {Step}"));

        // The error is still recoverable from the keyboard.
        KeyboardDriver keys = page.Keys();
        await page.Locator("#announce-fail").FocusAsync();
        await keys.TabToAsync(".fl-toast--danger .fl-toast__actions > button");
        await keys.AssertFocusNameAsync("Try again");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#announce-model")).ToContainTextAsync("Try again ran 1 times");
        // Using the action is what takes the error away (decision record 0008), and its leaving inserts nothing.
        await Expect(Toast(page, Failed)).ToHaveCountAsync(0);
        Assert.Equal(5, (await SaidAsync(page)).Length);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task UnderAModalDialogTheAnnouncementsAreInTheDialogAndNothingOldIsInsertedAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator(Dialog);
        await RecordAsync(page);

        await page.Locator("#announce-dialog-open").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(await Overlay.IsModalAsync(dialog));
        await Expect(dialog).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
        await Expect(page.Locator($"{Dialog} > {Region}")).ToHaveCountAsync(1);
        await page.WaitForFunctionAsync("selector => document.querySelector(selector).matches(':popover-open')", Region);

        // A step: inside the dialog, not inert, and focus stays on the button that asked for it.
        await page.Locator("#announce-dialog-progress").FocusAsync();
        await keys.PressAsync("Enter");
        ILocator announced = page.Locator($"{Dialog} .fl-toast-region__announcement");
        await Expect(announced).ToHaveTextAsync(Step);
        // A paragraph takes no focus, so it is given a tabindex for the moment of the probe: an inert one still takes none.
        await announced.EvaluateAsync("el => { el.tabIndex = -1; }");
        Assert.False(await Overlay.IsInertAsync(announced), "The announcement is inert while the dialog is open.");
        await announced.EvaluateAsync("el => el.removeAttribute('tabindex')");
        Assert.True(await Overlay.IsInertAsync(page.Locator("#announce-progress")));
        await AssertFocusIdAsync(page, "announce-dialog-progress");
        await announced.EvaluateAsync("el => { el.flMark = 'step'; }");

        // An error, reached and used with the keyboard after the last control of the dialog.
        await page.Locator("#announce-dialog-fail").FocusAsync();
        await keys.PressAsync("Enter");
        ILocator failed = Toast(page, Failed);
        await Expect(page.Locator($"{Dialog} .fl-toast--danger")).ToBeVisibleAsync();
        await AssertFocusIdAsync(page, "announce-dialog-fail");
        await keys.TabToAsync($"{Dialog} .fl-toast--danger .fl-toast__actions > button", maxPresses: 4);
        await keys.AssertFocusNameAsync("Try again");
        await keys.PressAsync("Enter");
        await Expect(failed).ToHaveCountAsync(0);
        await Expect(page.Locator("#announce-model")).ToContainTextAsync("Try again ran 1 times");
        Assert.True(await page.EvaluateAsync<bool>("selector => document.querySelector(selector).contains(document.activeElement)", Dialog));
        Assert.True(await Overlay.IsModalAsync(dialog));

        // A render of the region (a save) keeps the element of the step: it is not made, and so not read, again.
        await page.Locator("#announce-dialog-save").ClickAsync();
        await Expect(page.Locator($"{Dialog} .fl-toast", new() { HasText = Saved })).ToBeVisibleAsync();
        Assert.Equal("step", await announced.EvaluateAsync<string>("el => el.flMark"));
        string[] beforeClose = await SaidAsync(page);
        Assert.Equal([$"polite: {Step}", $"assertive: {Failed}", $"polite: {Saved}"], beforeClose);

        // Closing the dialog takes the region home, with the same elements, and inserts nothing into a live region.
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator($"{Home} > {Region}")).ToHaveCountAsync(1);
        Assert.Equal("step", await page.Locator($"{Home} .fl-toast-region__announcement").EvaluateAsync<string>("el => el.flMark"));
        await Overlay.SettledAsync(page);
        Assert.Equal(beforeClose, await SaidAsync(page));
    }

    // With the region off the page, as with no interactivity, Announce says so and the page shows the words itself.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task WithNoRegionTheStepIsShownInThePageInsteadOfAnnounced(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = await ReadyAsync(sample, mode);

        await page.Locator("#toast-region-toggle").ClickAsync();
        await Expect(page.Locator(Region)).ToHaveCountAsync(0);
        await page.Locator("#announce-progress").ClickAsync();

        await Expect(page.Locator("#announce-inline")).ToHaveTextAsync(Step);
        await Expect(page.Locator(".fl-toast-region__announcement")).ToHaveCountAsync(0);

        await page.Locator("#toast-region-toggle").ClickAsync();
        await Expect(page.Locator(Region)).ToHaveCountAsync(1);
        await page.Locator("#announce-progress").ClickAsync();
        await Expect(page.Locator("#announce-inline")).ToHaveCountAsync(0);
        await Expect(page.Locator(".fl-toast-region__announcement")).ToHaveTextAsync(Step);
    }

    // Where nothing runs there is nothing to announce with: no region, and the buttons are disabled. The result of a
    // static page is the alert of the page that comes back (the Static result section).
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AStaticPageHasNoLiveRegionToPretendWith(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "toast");
        IPage page = sample.Page;

        await Expect(page.Locator(Region)).ToHaveCountAsync(0);
        foreach (string id in new[] { "announce-save", "announce-progress", "announce-fail" })
        {
            await Expect(page.Locator($"#{id}")).ToBeDisabledAsync();
        }

        await page.Locator("#toast-static-save").ClickAsync();
        await Expect(page.Locator("#toast-static-alert")).ToContainTextAsync("Project saved.");
        await Expect(page.Locator(".fl-toast-region__announcement, .fl-toast")).ToHaveCountAsync(0);
    }
}
