using FluentCMS.Components.Browser.Data;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// A browser with interest invokers shows and hides a tooltip by itself (the native path); in any other the script of
// the library does (the fallback path). The same tests run on both, and name what only one of them promises.
public sealed class TooltipTests(GalleryFixture gallery, ITestOutputHelper output)
{
    private const string Edit = "#tooltip-edit";
    private const string Bold = "#tooltip-bold";
    private const string Link = "#tooltip-link";
    private const string Open = ".fl-tooltip:popover-open";
    // Longer than the delay before a tooltip shows or hides, on either path.
    private const int PastTheDelay = 1100;
    // The script shows and hides on a timer, and a timer runs late in a page that is one of many open at once.
    private static readonly LocatorAssertionsToBeVisibleOptions Shown = new() { Timeout = 15_000 };
    private static readonly LocatorAssertionsToBeHiddenOptions Gone = new() { Timeout = 15_000 };

    // The button of the popover gets aria-expanded from the script once its listeners are added. In static mode
    // nothing else says that the script is there.
    private static async Task<IPage> ReadyAsync(GalleryPage sample)
    {
        await Expect(sample.Page.Locator("#tooltip-filter-open")).ToHaveAttributeAsync("aria-expanded", "false");
        return sample.Page;
    }

    private static Task<bool> NativeAsync(IPage page) => page.EvaluateAsync<bool>("() => 'interestForElement' in HTMLButtonElement.prototype");

    private static async Task<ILocator> TipOfAsync(IPage page, string control)
    {
        string id = await page.Locator(control).GetAttributeAsync("interestfor") ?? throw new InvalidOperationException($"{control} names no tooltip.");
        return page.Locator($"[id='{id}']");
    }

    private static Task LeaveAsync(IPage page) => page.Locator("main h1").HoverAsync();

    private static async Task AssertStaysHiddenAsync(IPage page, ILocator tooltip)
    {
        await page.WaitForTimeoutAsync(PastTheDelay);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException($"{locator} has no box.");

    // Escape while a tooltip shows over an open popover or dialog. Where the script shows the tooltip it is a popover
    // of its own on top, and the browser closes that alone: the layer under it stays, with focus where it was, for
    // the next Escape. A browser with interest invokers takes its interest back at the key and, as seen in Chrome 156
    // and 158, closes the layer under the tooltip with the same key. That is the browser's, and the test says which.
    private async Task EscapeFromTooltipAsync(IPage page, ILocator tooltip, ILocator under, string focused)
    {
        bool native = await NativeAsync(page);
        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync(Gone);
        await Overlay.SettledAsync(page);
        bool stays = await Overlay.IsOpenAsync(under);
        output.WriteLine($"{RunSettings.Browser}, {(native ? "native" : "fallback")} path: Escape hid the tooltip and {(stays ? "left" : "closed")} the layer under it.");
        if (!native)
        {
            Assert.True(stays, "Escape closed the layer under the tooltip together with the tooltip.");
        }

        if (stays)
        {
            await page.Keys().AssertFocusAsync(focused);
            await page.Keyboard.PressAsync("Escape");
        }
    }

    [Theory]
    [ModeData]
    public async Task ThePointerShowsTheTooltipAndLeavingHidesItButNotWhileThePointerIsOnTheTooltip(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        output.WriteLine($"{RunSettings.Browser}: the {(await NativeAsync(page) ? "native" : "fallback")} path.");
        ILocator tooltip = await TipOfAsync(page, Bold);

        await Expect(tooltip).ToBeHiddenAsync(Gone);
        await page.Locator(Bold).HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(tooltip).ToHaveTextAsync("BoldCtrl+B");
        await Expect(page.Locator(Open)).ToHaveCountAsync(1);

        // From the control onto the tooltip: it stays, so that a magnified view can reach it.
        LocatorBoundingBoxResult box = await BoxAsync(tooltip);
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2, new() { Steps = 4 });
        await page.WaitForTimeoutAsync(PastTheDelay);
        await Expect(tooltip).ToBeVisibleAsync(Shown);

        await LeaveAsync(page);
        await Expect(tooltip).ToBeHiddenAsync(Gone);

        // The next control: one tooltip at a time.
        await page.Locator(Edit).HoverAsync();
        await Expect(await TipOfAsync(page, Edit)).ToBeVisibleAsync(Shown);
        await page.Locator(Bold).HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(await TipOfAsync(page, Edit)).ToBeHiddenAsync(Gone);
        await Expect(page.Locator(Open)).ToHaveCountAsync(1);
        await LeaveAsync(page);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
    }

    [Theory]
    [ModeData]
    public async Task KeyboardFocusShowsTheTooltipAndBlurAndEscapeHideIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator edit = await TipOfAsync(page, Edit);
        ILocator bold = await TipOfAsync(page, Bold);

        await TabStart.BeforeAsync(page, Edit);
        await keys.TabAsync();
        await keys.AssertFocusAsync(Edit);
        await Expect(edit).ToBeVisibleAsync(Shown);

        await keys.TabAsync();
        await keys.AssertFocusAsync(Bold);
        await Expect(bold).ToBeVisibleAsync(Shown);
        await Expect(edit).ToBeHiddenAsync(Gone);

        // Escape hides the tooltip and nothing else: focus stays, and the tooltip does not come back by itself.
        await keys.PressAsync("Escape");
        await Expect(bold).ToBeHiddenAsync(Gone);
        await keys.AssertFocusAsync(Bold);
        await AssertStaysHiddenAsync(page, bold);

        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync(Edit);
        await Expect(edit).ToBeVisibleAsync(Shown);
        if (!await NativeAsync(page))
        {
            // The control is used from the keyboard: the script hides its tooltip, and focus that stays does not bring it back.
            await keys.PressAsync("Enter");
            await Expect(edit).ToBeHiddenAsync(Gone);
            await keys.AssertFocusAsync(Edit);
            await AssertStaysHiddenAsync(page, edit);
        }

        await keys.ShiftTabAsync();
        await Expect(edit).ToBeHiddenAsync(Gone);
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
    }

    // The script has one timer. A control that is used while the tooltip of another waits to hide must not stop that wait.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task UsingOneControlFromTheKeyboardDoesNotKeepTheTooltipOfAnotherOpen(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator edit = await TipOfAsync(page, Edit);
        ILocator bold = await TipOfAsync(page, Bold);

        // Focus on one control, with its own tooltip dismissed.
        await TabStart.BeforeAsync(page, Edit);
        await keys.TabAsync();
        await Expect(edit).ToBeVisibleAsync(Shown);
        await keys.PressAsync("Escape");
        await Expect(edit).ToBeHiddenAsync(Gone);
        // The pointer shows the tooltip of another, leaves it, and the focused control is used before that tooltip has gone.
        await page.Locator(Bold).HoverAsync();
        await Expect(bold).ToBeVisibleAsync(Shown);
        await LeaveAsync(page);
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync(Edit);
        await Expect(bold).ToBeHiddenAsync(Gone);
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData]
    public async Task TheControlKeepsItsNameAndItsDescriptionWhetherTheTooltipShowsOrNot(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        const string text = "Copy a link to this project that every member of the workspace can open";

        async Task AssertNamedAsync()
        {
            await Expect(page.Locator(Link)).ToHaveAccessibleNameAsync("Copy link");
            await Expect(page.Locator(Link)).ToHaveAccessibleDescriptionAsync(text);
            // A tooltip that repeats the name is no description, so the name is said once.
            await Expect(page.Locator(Edit)).ToHaveAccessibleNameAsync("Edit");
            await Expect(page.Locator(Edit)).ToHaveAccessibleDescriptionAsync("");
            await Expect(page.Locator(Bold)).ToHaveAccessibleNameAsync("Bold");
            await Expect(page.Locator(Bold)).ToHaveAttributeAsync("aria-keyshortcuts", "Control+B");
            await Expect(page.Locator("#tooltip-publish")).ToHaveAccessibleNameAsync("Publish");
            if (AxTree.Available)
            {
                // What the browser itself tells assistive technology.
                Assert.Equal(text, await DescriptionAsync(page, "Copy link"));
                Assert.Equal("", await DescriptionAsync(page, "Edit"));
                Assert.Equal("", await DescriptionAsync(page, "Bold"));
                Assert.Equal("The page is public at once Ctrl+Enter", await DescriptionAsync(page, "Publish"));
            }
        }

        string describedBy = await page.Locator(Link).GetAttributeAsync("aria-describedby") ?? "";
        Assert.Equal(await page.Locator(Link).GetAttributeAsync("interestfor"), describedBy);
        await AssertNamedAsync();

        await page.Locator(Link).HoverAsync();
        ILocator tooltip = await TipOfAsync(page, Link);
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(tooltip).ToHaveTextAsync(text);
        await Expect(tooltip).ToHaveAttributeAsync("role", "tooltip");
        await AssertNamedAsync();
        // The script writes no attribute on the control: the relationship is the one .NET rendered.
        Assert.Equal(describedBy, await page.Locator(Link).GetAttributeAsync("aria-describedby"));
        Assert.Null(await page.Locator(Link).GetAttributeAsync("aria-expanded"));
        await LeaveAsync(page);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
        await AssertNamedAsync();
    }

    [Theory]
    [ModeData]
    public async Task ATooltipLiesOverAnOpenPopoverAndEscapeHidesIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator popover = page.Locator("#tooltip-filter");
        ILocator opener = page.Locator("#tooltip-filter-open");
        ILocator openerTip = await TipOfAsync(page, "#tooltip-filter-open");
        ILocator helpTip = await TipOfAsync(page, "#tooltip-filter-help");

        // The button of the popover has a tooltip, which goes when the popover opens and stays away while the pointer rests.
        await opener.HoverAsync();
        await Expect(openerTip).ToBeVisibleAsync(Shown);
        await opener.ClickAsync();
        await Expect(popover).ToBeVisibleAsync(Shown);
        await Expect(openerTip).ToBeHiddenAsync(Gone);
        await Expect(opener).ToHaveAttributeAsync("aria-expanded", "true");
        await AssertStaysHiddenAsync(page, openerTip);
        await keys.AssertFocusAsync("#tooltip-filter-mine");

        // Enter and leave with the pointer while the popover is open.
        await page.Locator("#tooltip-filter-help").HoverAsync();
        await Expect(helpTip).ToBeVisibleAsync(Shown);
        Assert.True(await Overlay.IsOpenAsync(popover));
        // Onto a control that the tooltip does not lie over: the pointer on the tooltip itself would keep it.
        await page.Locator("#tooltip-filter-done").HoverAsync();
        await Expect(helpTip).ToBeHiddenAsync(Gone);
        Assert.True(await Overlay.IsOpenAsync(popover));

        // Focus from the keyboard, then Escape: the tooltip goes first.
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tooltip-filter-help");
        await Expect(helpTip).ToBeVisibleAsync(Shown);
        Assert.True(await Overlay.IsOpenAsync(popover));
        await EscapeFromTooltipAsync(page, helpTip, popover, "#tooltip-filter-help");
        await Expect(popover).ToBeHiddenAsync(Gone);
        await keys.AssertFocusAsync("#tooltip-filter-open");
        await Expect(helpTip).ToBeHiddenAsync(Gone);
    }

    [Theory]
    [ModeData]
    public async Task ATooltipLiesOverAModalDialogAndEscapeHidesIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.Locator("#tooltip-dialog");
        ILocator close = page.Locator("#tooltip-dialog-close");
        ILocator tooltip = await TipOfAsync(page, "#tooltip-dialog-close");

        await page.Locator("#tooltip-dialog-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync(Shown);
        await keys.AssertFocusAsync("#tooltip-dialog-stay");
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#tooltip-dialog-close");
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(tooltip).ToHaveTextAsync("CloseEsc");
        Assert.True(await Overlay.IsModalAsync(dialog));
        // Below the button, as asked.
        LocatorBoundingBoxResult button = await BoxAsync(close);
        LocatorBoundingBoxResult box = await BoxAsync(tooltip);
        Assert.InRange(box.Y - (button.Y + button.Height), 0, 12);

        await EscapeFromTooltipAsync(page, tooltip, dialog, "#tooltip-dialog-close");
        await Expect(dialog).ToBeHiddenAsync(Gone);
        await keys.AssertFocusAsync("#tooltip-dialog-open");

        // With the pointer: the button closes the dialog, and its tooltip does not outlive it.
        await page.Locator("#tooltip-dialog-open").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync(Shown);
        await close.HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await close.ClickAsync();
        await Expect(dialog).ToBeHiddenAsync(Gone);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
        // Closed, and not only out of sight inside the closed dialog: it must not show when the dialog next opens.
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
        await LeaveAsync(page);
        await page.Locator("#tooltip-dialog-open").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync(Shown);
        await keys.AssertFocusAsync("#tooltip-dialog-stay");
        await AssertStaysHiddenAsync(page, tooltip);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATooltipFollowsAControlThatChangesAndIsHiddenWhenTheScriptSeesTheControlUsed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        bool native = await NativeAsync(page);
        ILocator star = page.Locator("#tooltip-star");
        ILocator tooltip = page.Locator("#tooltip-star-text");

        await star.HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(tooltip).ToHaveTextAsync("Add a star");
        await star.ClickAsync();
        await Expect(star).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(star).ToHaveAccessibleNameAsync("Remove the star");
        await Expect(tooltip).ToHaveTextAsync("Remove the star");
        await Expect(star).ToHaveAttributeAsync("interestfor", "tooltip-star-text");
        if (!native)
        {
            // What a browser with interest invokers does on a press is its own. The script hides the tooltip, and
            // the pointer that rests on the control does not bring it back.
            await Expect(tooltip).ToBeHiddenAsync(Gone);
            await AssertStaysHiddenAsync(page, tooltip);
        }

        await LeaveAsync(page);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
        await star.HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await Expect(tooltip).ToHaveTextAsync("Remove the star");
        await LeaveAsync(page);
        await Expect(tooltip).ToBeHiddenAsync(Gone);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AControlThatDotNetRemovesTakesItsTooltipAlong(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator tooltip = await TipOfAsync(page, "#tooltip-discard");

        await TabStart.BeforeAsync(page, "#tooltip-discard");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tooltip-discard");
        await Expect(tooltip).ToBeVisibleAsync(Shown);
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#tooltip-restore")).ToBeVisibleAsync(Shown);
        await Expect(page.Locator("#tooltip-discard")).ToHaveCountAsync(0);
        await Expect(tooltip).ToHaveCountAsync(0);
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);

        // The control that comes back is another element with a tooltip of its own.
        await page.Locator("#tooltip-restore").ClickAsync();
        await page.Locator("#tooltip-discard").HoverAsync();
        await Expect(await TipOfAsync(page, "#tooltip-discard")).ToBeVisibleAsync(Shown);
    }

    // The tooltip is not inside its control, so a control that leaves the page alone would leave it showing.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ATooltipIsHiddenWhenItsControlLeavesThePageOrIsDisabled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        ILocator link = await TipOfAsync(page, Link);
        ILocator edit = await TipOfAsync(page, Edit);

        await page.Locator(Link).HoverAsync();
        await Expect(link).ToBeVisibleAsync(Shown);
        await page.Locator(Link).EvaluateAsync("el => el.remove()");
        await Expect(link).ToBeHiddenAsync(Gone);

        await TabStart.BeforeAsync(page, Edit);
        await keys.TabAsync();
        await Expect(edit).ToBeVisibleAsync(Shown);
        // A control that is disabled while its tooltip shows: the script hides it. A browser with interest invokers
        // keeps its own counsel until focus leaves.
        if (!await NativeAsync(page))
        {
            await page.Locator(Edit).EvaluateAsync("el => { el.disabled = true; }");
            await Expect(edit).ToBeHiddenAsync(Gone);
            await Expect(page.Locator(Open)).ToHaveCountAsync(0);
            // And it shows none while it is disabled, although it still names its tooltip.
            await LeaveAsync(page);
            await page.Locator(Edit).HoverAsync(new() { Force = true });
            await AssertStaysHiddenAsync(page, edit);

            // A control that stops naming its tooltip loses it.
            ILocator bold = await TipOfAsync(page, Bold);
            await page.Locator(Bold).HoverAsync();
            await Expect(bold).ToBeVisibleAsync(Shown);
            await page.Locator(Bold).EvaluateAsync("el => el.removeAttribute('interestfor')");
            await Expect(bold).ToBeHiddenAsync(Gone);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ADisabledButtonShowsNoTooltipAndKeepsItsDescription(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        ILocator undo = page.Locator("#tooltip-undo");

        await Expect(undo).ToBeDisabledAsync();
        Assert.Null(await undo.GetAttributeAsync("interestfor"));
        await Expect(undo).ToHaveAccessibleDescriptionAsync("Nothing to undo");
        await undo.HoverAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(PastTheDelay);
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
    }

    // Above the control and centred on it by default; below; and at the inline start and end, which follow the direction.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachPlacementPutsTheTooltipOnItsSideInBothDirections(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { Direction = direction, ReducedMotion = true });
            IPage page = await ReadyAsync(sample);
            foreach (string placement in new[] { "above", "below", "start", "end" })
            {
                ILocator control = page.Locator($"#tooltip-{placement}");
                ILocator tooltip = await TipOfAsync(page, $"#tooltip-{placement}");
                await control.HoverAsync();
                await Expect(tooltip).ToBeVisibleAsync(Shown);
                LocatorBoundingBoxResult button = await BoxAsync(control);
                LocatorBoundingBoxResult box = await BoxAsync(tooltip);
                float gapAbove = button.Y - (box.Y + box.Height);
                float gapBelow = box.Y - (button.Y + button.Height);
                float gapLeft = button.X - (box.X + box.Width);
                float gapRight = box.X - (button.X + button.Width);
                float centres = Math.Abs(box.X + box.Width / 2 - (button.X + button.Width / 2));
                float middles = Math.Abs(box.Y + box.Height / 2 - (button.Y + button.Height / 2));
                bool startIsLeft = direction == "ltr";
                (float gap, float across) = placement switch
                {
                    "above" => (gapAbove, centres),
                    "below" => (gapBelow, centres),
                    "start" => (startIsLeft ? gapLeft : gapRight, middles),
                    _ => (startIsLeft ? gapRight : gapLeft, middles),
                };
                Assert.True(gap is >= 0 and <= 12 && across <= 2, $"{placement} in {direction}: the tooltip lies {gap} px from its control and {across} px off its middle.");
                await LeaveAsync(page);
                await Expect(tooltip).ToBeHiddenAsync(Gone);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ATooltipWithNoRoomOnItsSideGoesToTheOtherSideAndStaysInView(RenderMode mode)
    {
        // No room above: the control is at the top edge of the view.
        await using (GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true }))
        {
            IPage page = await ReadyAsync(sample);
            ILocator control = page.Locator("#tooltip-above");
            ILocator tooltip = await TipOfAsync(page, "#tooltip-above");
            await control.EvaluateAsync("el => scrollBy(0, el.getBoundingClientRect().top - 4)");
            // The pointer goes there by its coordinates: a hover on the locator may scroll the control away from the edge.
            LocatorBoundingBoxResult button = await BoxAsync(control);
            Assert.InRange(button.Y, 0, 8);
            await page.Mouse.MoveAsync(button.X + button.Width / 2, button.Y + button.Height / 2, new() { Steps = 3 });
            await Expect(tooltip).ToBeVisibleAsync(Shown);
            LocatorBoundingBoxResult box = await BoxAsync(tooltip);
            Assert.InRange(box.Y - (button.Y + button.Height), 0, 12);
        }

        // No room at the inline start of the first control, nor at the inline end of the last, in a narrow window.
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { Direction = direction, ReducedMotion = true, Width = 320, Height = 640 });
            IPage page = await ReadyAsync(sample);
            foreach ((string id, bool asksStart) in new[] { ("#tooltip-edge-start", true), ("#tooltip-edge-end", false) })
            {
                ILocator control = page.Locator(id);
                ILocator tooltip = await TipOfAsync(page, id);
                await control.ScrollIntoViewIfNeededAsync();
                await control.HoverAsync();
                await Expect(tooltip).ToBeVisibleAsync(Shown);
                LocatorBoundingBoxResult button = await BoxAsync(control);
                LocatorBoundingBoxResult box = await BoxAsync(tooltip);
                Assert.True(box.X >= 0 && box.X + box.Width <= 320, $"{id} in {direction}: the tooltip spans {box.X} to {box.X + box.Width} of 320 pixels.");
                // The side that was asked for is the one at the edge of the window, so the tooltip is on the other.
                bool askedLeft = asksStart == (direction == "ltr");
                float gap = askedLeft ? box.X - (button.X + button.Width) : button.X - (box.X + box.Width);
                Assert.True(gap is >= 0 and <= 12, $"{id} in {direction}: the tooltip did not go to the other side of its control ({gap} px).");
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await LeaveAsync(page);
                await Expect(tooltip).ToBeHiddenAsync(Gone);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AnEnhancedNavigationLeavesNoTooltipBehindAndTheTooltipsWorkAfterIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tooltip", new GalleryOptions { ReducedMotion = true });
        IPage page = await ReadyAsync(sample);
        KeyboardDriver keys = page.Keys();
        await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        await page.EvaluateAsync("() => Blazor.addEventListener('enhancedload', () => window.sawEnhancedLoad = true)");

        await TabStart.BeforeAsync(page, Edit);
        await keys.TabAsync();
        await Expect(await TipOfAsync(page, Edit)).ToBeVisibleAsync(Shown);
        await page.GetByRole(AriaRole.Group, new() { Name = "Density" }).GetByRole(AriaRole.Link, new() { Name = "Compact" }).EvaluateAsync("el => el.click()");
        await page.WaitForFunctionAsync("() => window.sawEnhancedLoad");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);

        await ReadyAsync(sample);
        await LeaveAsync(page);
        await page.Locator(Bold).HoverAsync();
        await Expect(await TipOfAsync(page, Bold)).ToBeVisibleAsync(Shown);
        await LeaveAsync(page);
        await Expect(await TipOfAsync(page, Bold)).ToBeHiddenAsync(Gone);
    }

    // With no script a browser without interest invokers shows no tooltip. That is all that is lost: the control has
    // its name and its description, which are in the markup.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptOnlyTheVisualTooltipCanBeMissingAndTheControlKeepsItsName(RenderMode mode)
    {
        bool native;
        await using (GalleryPage probe = await gallery.OpenBlankAsync(""))
        {
            native = await NativeAsync(probe.Page);
        }

        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/tooltip").AbsoluteUri))?.Ok);
        ILocator link = page.Locator(Link);
        string id = await link.GetAttributeAsync("interestfor") ?? "";
        ILocator tooltip = page.Locator($"[id='{id}']");

        await Expect(link).ToHaveAccessibleNameAsync("Copy link");
        await Expect(link).ToHaveAccessibleDescriptionAsync("Copy a link to this project that every member of the workspace can open");
        await Expect(link).ToHaveAttributeAsync("aria-describedby", id);
        await Expect(page.Locator(Edit)).ToHaveAccessibleNameAsync("Edit");
        await Expect(page.Locator(Bold)).ToHaveAccessibleNameAsync("Bold");
        await Expect(page.Locator(Bold)).ToHaveAttributeAsync("aria-keyshortcuts", "Control+B");

        await link.HoverAsync();
        await link.FocusAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Tab");
        if (native)
        {
            await Expect(tooltip).ToBeVisibleAsync(Shown);
        }
        else
        {
            await page.WaitForTimeoutAsync(PastTheDelay);
            await Expect(tooltip).ToBeHiddenAsync(Gone);
        }

        output.WriteLine($"{RunSettings.Browser} with no script: the tooltip {(native ? "shows (interest invokers)" : "does not show")}; the name and the description hold.");
        await Expect(link).ToHaveAccessibleNameAsync("Copy link");
        await Expect(link).ToHaveAccessibleDescriptionAsync("Copy a link to this project that every member of the workspace can open");
    }

    // A touch points at nothing. The script shows no tooltip for it; what a browser with interest invokers does on a
    // long press is its own, and real touch devices are on the list of checks by hand.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ATapShowsNoTooltipOnTheFallbackPath(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { HasTouch = true, ViewportSize = new() { Width = 390, Height = 800 } });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/tooltip").AbsoluteUri))?.Ok);
        await Expect(page.Locator("#tooltip-filter-open")).ToHaveAttributeAsync("aria-expanded", "false");
        if (await NativeAsync(page))
        {
            return;
        }

        await page.Locator(Edit).TapAsync();
        await page.WaitForTimeoutAsync(PastTheDelay);
        await Expect(page.Locator(Open)).ToHaveCountAsync(0);
        await Expect(page.Locator(Edit)).ToHaveAccessibleNameAsync("Edit");
    }

    private static async Task<string> DescriptionAsync(IPage page, string name)
    {
        ICDPSession session = await page.Context.NewCDPSessionAsync(page);
        try
        {
            await session.SendAsync("Accessibility.enable");
            System.Text.Json.JsonElement? result = await session.SendAsync("Accessibility.getFullAXTree");
            foreach (System.Text.Json.JsonElement node in result!.Value.GetProperty("nodes").EnumerateArray())
            {
                if (node.TryGetProperty("role", out var role) && role.GetProperty("value").GetString() == "button"
                    && node.TryGetProperty("name", out var named) && named.GetProperty("value").GetString() == name)
                {
                    return node.TryGetProperty("description", out var description) ? description.GetProperty("value").GetString() ?? "" : "";
                }
            }

            throw new InvalidOperationException($"The accessibility tree has no button named '{name}'.");
        }
        finally
        {
            await session.DetachAsync();
        }
    }
}
