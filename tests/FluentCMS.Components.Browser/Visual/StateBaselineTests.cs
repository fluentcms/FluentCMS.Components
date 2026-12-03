using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Visual;

// What a page shows only after it is used: an open dialog, drawer, menu, popover or list, a tooltip,
// the toasts and the summary of a refused form. Each is opened the way a person opens it, on the specimen of its gallery page. The
// states a pointer or a key gives a control (hover, focus, pressed) are in the state tables of the
// pages, which the gallery forces and the captures of the demos hold.
public sealed class StateBaselineTests(GalleryFixture gallery)
{
    // With an anchor the capture is the control and its overlay together, so that it also holds where
    // the overlay opens. Without one it is the overlay alone, since a modal one has the whole page behind it.
    // Expands names a button whose aria-expanded the script of the library keeps: "false" once the script
    // listens, which nothing else says where no code runs, and "true" once it has heard the overlay open.
    private sealed record State(string Route, string Name, RenderMode Mode, Func<IPage, Task> Open, string Overlay, string? Anchor = null, string? Expands = null, string? Listens = null, bool Backdrop = false);

    private static readonly State[] States =
    [
        new("dialog", "open", RenderMode.Static, Press("#dialog-invite-open"), "#dialog-invite"),
        new("dialog", "open-alert", RenderMode.Static, Press("#dialog-delete-open"), "#dialog-delete"),
        new("drawer", "open", RenderMode.Static, Press("#drawer-edit-open"), "#drawer-edit"),
        new("menu", "open", RenderMode.Static, Press("#menu-actions-open"), "#menu-actions", "#menu-actions-open", Expands: "#menu-actions-open"),
        new("menu", "open-checked", RenderMode.Static, Press("#menu-view-open"), "#menu-view", "#menu-view-open", Expands: "#menu-view-open"),
        new("split-button", "open", RenderMode.Static, Press("#split-save__toggle"), "#split-save__menu", "#split-save", Expands: "#split-save__toggle"),
        new("popover", "open", RenderMode.Static, Press("#popover-filter-open"), "#popover-filter", "#popover-filter-open", Expands: "#popover-filter-open"),
        // A tooltip shows for focus that a key moved, so Tab goes to its button from the one before it.
        new("tooltip", "shown", RenderMode.Static, async page =>
        {
            await page.Locator("#tooltip-edit").FocusAsync();
            await page.Keyboard.PressAsync("Tab");
        }, ".fl-tooltip:popover-open", "#tooltip-bold", Listens: "#tooltip-filter-open"),
        // The list and the toasts need code: without it the combobox is a native select and no toast is raised.
        new("combobox", "open", RenderMode.Server, Press("#combo-assignee"), ".fl-combobox:has(#combo-assignee) .fl-combobox__popover", ".fl-combobox:has(#combo-assignee)"),
        // A text with matches: the first match is active and the option that adds the text ends the list.
        new("combobox", "open-new", RenderMode.Server, async page =>
        {
            await page.Locator("#combo-labels").ClickAsync();
            await page.Keyboard.TypeAsync("Cust");
            await Expect(page.Locator(".fl-combobox:has(#combo-labels) [role=option]:first-child[data-fl-active]")).ToHaveCountAsync(1);
            await Expect(page.Locator(".fl-combobox:has(#combo-labels) [role=listbox] > .fl-combobox__option--new:last-child")).ToHaveCountAsync(1);
        }, ".fl-combobox:has(#combo-labels) .fl-combobox__popover", ".fl-combobox:has(#combo-labels)"),
        new("toast", "shown", RenderMode.Server, Press("#toast-all"), "#toast-region", Backdrop: true),
        new("command-palette", "open", RenderMode.Server, Press("#palette-open"), "#palette"),
        // The summary is drawn by the page that answers the refused post.
        new("problem-summary", "refused", RenderMode.Static, Press("#invite-send"), "#invite-problems"),
    ];

    public static IEnumerable<ITheoryDataRow> Rows() =>
        from state in States
        from appearance in Appearance.All
        select new TheoryDataRow(state.Route, state.Name, appearance.Name) { Skip = VisualDataAttribute.SkipFor(state.Mode) };

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task OpenStateMatchesItsBaseline(string path, string name, string look)
    {
        State state = States.Single(state => state.Route == path && state.Name == name);
        VisualRoute route = VisualInventory.Route(path);
        Appearance appearance = Appearance.Named(look);
        await using Snapshots snapshots = new(gallery);
        await using GalleryPage sample = await VisualPage.OpenAsync(gallery, route, state.Mode, appearance);
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        if ((state.Expands ?? state.Listens) is { } button)
        {
            await Expect(page.Locator(button)).ToHaveAttributeAsync("aria-expanded", "false");
        }

        if (state.Anchor is not null)
        {
            await VisualPage.SnapAsync(page.Locator(state.Anchor));
        }

        await state.Open(page);
        ILocator overlay = page.Locator(state.Overlay);
        await Expect(overlay).ToBeVisibleAsync(new() { Timeout = 15_000 });
        if (state.Expands is not null)
        {
            await Expect(page.Locator(state.Expands)).ToHaveAttributeAsync("aria-expanded", "true");
        }

        // In forced colours the browser draws a hovered or focused button with a Highlight border, and does not draw
        // it again when only the hover or the focus leaves: the control keeps the border of the first frame after the
        // overlay opened. That frame is drawn while the pointer still rests on the control, as the baselines hold it.
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        // The pointer rests on the control that was pressed, and an overlay may open under it. When the
        // browser then moves the hover is a matter of timing, so the pointer goes to the corner of the window,
        // and where the control is in the capture, the capture waits until the browser has taken the hover off it.
        await page.Mouse.MoveAsync(0, 0);
        if (state.Anchor is not null)
        {
            await page.WaitForFunctionAsync("anchor => !document.querySelector(anchor).matches(':hover, :has(:hover)')", state.Anchor);
        }
        if (state.Backdrop)
        {
            // The toasts lie over the page with gaps between them. The backdrop of their layer is painted, so
            // that the capture holds the toasts and not the page that shows through.
            await overlay.EvaluateAsync("""
                region => [...document.styleSheets].find(sheet => sheet.ownerNode?.matches('link[href*="gallery"]'))
                  .insertRule(`#${region.id}::backdrop { background: Canvas; }`)
                """);
        }

        // An overlay opens with focus on a field. Its caret is hidden in a capture, except in forced colours,
        // where the browser gives the caret its colour back: there it is kept from blinking.
        await page.EvaluateAsync("() => document.activeElement?.style.setProperty('caret-animation', 'manual')");
        await VisualPage.SettleAsync(page);

        byte[] capture = state.Anchor is null
            ? await overlay.ScreenshotAsync(VisualPage.OfElement)
            : await TogetherAsync(page, page.Locator(state.Anchor), overlay, appearance);
        await snapshots.CheckAsync(VisualPage.Name(route, $"state-{state.Name}", state.Mode, appearance), capture);
        snapshots.AssertAll();
    }

    private static Func<IPage, Task> Press(string control) => page => page.Locator(control).ClickAsync();

    private static async Task<byte[]> TogetherAsync(IPage page, ILocator anchor, ILocator overlay, Appearance appearance)
    {
        const int Margin = 8;
        LocatorBoundingBoxResult a = await anchor.BoundingBoxAsync() ?? throw new InvalidOperationException($"{anchor} has no box.");
        LocatorBoundingBoxResult o = await overlay.BoundingBoxAsync() ?? throw new InvalidOperationException($"{overlay} has no box.");
        float left = MathF.Max(0, MathF.Floor(MathF.Min(a.X, o.X)) - Margin);
        float top = MathF.Max(0, MathF.Floor(MathF.Min(a.Y, o.Y)) - Margin);
        float right = MathF.Min(appearance.Width, MathF.Ceiling(MathF.Max(a.X + a.Width, o.X + o.Width)) + Margin);
        float bottom = MathF.Min(Appearance.Height, MathF.Ceiling(MathF.Max(a.Y + a.Height, o.Y + o.Height)) + Margin);
        PageScreenshotOptions options = VisualPage.OfWindow;
        options.Clip = new Clip { X = left, Y = top, Width = right - left, Height = bottom - top };
        return await page.ScreenshotAsync(options);
    }
}
