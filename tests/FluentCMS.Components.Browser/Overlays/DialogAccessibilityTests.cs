using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The markup of a dialog is the same in every mode (DialogPrerenderTests), so its look is checked in static alone.
public sealed class DialogAccessibilityTests(GalleryFixture gallery)
{
    private static readonly (string Opener, string Dialog)[] Dialogs =
    [
        ("#dialog-rename-open", "#dialog-rename"),
        ("#dialog-invite-open", "#dialog-invite"),
        ("#dialog-files-open", "#dialog-files"),
        ("#dialog-delete-open", "#dialog-delete"),
        ("#dialog-site-open", "#dialog-site-delete"),
        ("#dialog-publish-native", "#dialog-publish"),
        ("#dialog-terms-open", "#dialog-terms"),
    ];

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "dialog");

    // A closed dialog is not in the accessibility tree, so each is scanned while it is open: in light and comfortable,
    // and in dark, compact and right to left. Targets are measured in both densities.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EachOpenDialogPassesAxeAndKeepsItsTargetsLargeEnough(RenderMode mode)
    {
        foreach ((string opener, string selector) in Dialogs)
        {
            foreach (GalleryOptions options in new[] { new GalleryOptions { ReducedMotion = true }, new GalleryOptions { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" } })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", options);
                IPage page = sample.Page;
                await page.Locator(opener).ClickAsync();
                await Expect(page.Locator(selector)).ToBeVisibleAsync();
                await Accessibility.AssertNoViolationsAsync(page);
                await Wcag.AssertTargetSizesAsync(page);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task RightToLeftMirrorsTheHeaderAndTheFooter(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { Direction = "rtl", ReducedMotion = true });
        IPage page = sample.Page;
        await page.Locator("#dialog-delete-open").ClickAsync();
        ILocator dialog = page.Locator("#dialog-delete");
        await Expect(dialog).ToBeVisibleAsync();
        var title = await BoxAsync(dialog.Locator(".fl-dialog__title"));
        var close = await BoxAsync(dialog.Locator(".fl-dialog__close"));
        var cancel = await BoxAsync(page.Locator("#dialog-delete-cancel"));
        var confirm = await BoxAsync(page.Locator("#dialog-delete-confirm"));
        Assert.True(close.X < title.X, "The close button is not at the inline end of the header.");
        Assert.True(confirm.X < cancel.X, "The action is not the last button of the footer.");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ForcedColoursKeepTheBorderOfTheDialogAndTheFocusOfItsButtons(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        await page.Locator("#dialog-delete-open").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        ILocator dialog = page.Locator("#dialog-delete");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await dialog.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        // Opened from the keyboard, so the first control shows its focus.
        ILocator cancel = page.Locator("#dialog-delete-cancel");
        await Expect(cancel).ToBeFocusedAsync();
        Assert.NotEqual("none", await cancel.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
        await page.Keyboard.PressAsync("Shift+Tab");
        ILocator close = dialog.Locator(".fl-dialog__close");
        await Expect(close).ToBeFocusedAsync();
        Assert.NotEqual("none", await close.EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle"));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ThePageAndEveryOpenDialogReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { Width = 320, Height = 640, ReducedMotion = true });
        IPage page = sample.Page;
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
        foreach ((string opener, string selector) in Dialogs)
        {
            ILocator dialog = page.Locator(selector);
            await page.Locator(opener).ClickAsync();
            await Expect(dialog).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            // Every size keeps its gutter of 16 pixels to the edges of the view.
            var box = await BoxAsync(dialog);
            Assert.Equal(16, box.X, 1.0);
            Assert.Equal(288, box.Width, 1.0);
            Assert.True(box.Y >= 15 && box.Y + box.Height <= 625, $"{selector} spans {box.Y} to {box.Y + box.Height} of 640 pixels.");
            await dialog.Locator(".fl-dialog__close").ClickAsync();
            await Expect(dialog).ToBeHiddenAsync();
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task LongContentScrollsInTheBodyWhileTheHeaderAndTheWrappedFooterStayAtThreeHundredTwentyPixels(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { Width = 320, Height = 640, ReducedMotion = true });
        IPage page = sample.Page;
        ILocator dialog = page.Locator("#dialog-terms");
        ILocator body = dialog.Locator(".fl-dialog__body");
        ILocator header = dialog.Locator(".fl-dialog__header");
        ILocator footer = dialog.Locator(".fl-dialog__footer");
        await page.Locator("#dialog-terms-open").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#dialog-terms-later")).ToBeFocusedAsync();

        var box = await BoxAsync(dialog);
        var top = await BoxAsync(header);
        var bottom = await BoxAsync(footer);
        Assert.True(await body.EvaluateAsync<bool>("el => el.scrollHeight > el.clientHeight"), "The long text fits and nothing scrolls.");
        Assert.False(await body.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), "The body scrolls sideways.");
        Assert.True(top.Y >= box.Y && bottom.Y + bottom.Height <= box.Y + box.Height + 0.5, "The header or the footer left the dialog.");
        // The long title wraps in the header, and the three buttons wrap in the footer; none is cut off.
        Assert.True(top.Height > 60, $"The title did not wrap: the header is {top.Height} pixels high.");
        Assert.True(bottom.Height > 60, $"The footer did not wrap: it is {bottom.Height} pixels high.");
        foreach (ILocator control in await dialog.Locator("button").AllAsync())
        {
            var button = await BoxAsync(control);
            Assert.True(button.X >= box.X && button.X + button.Width <= box.X + box.Width + 0.5, "A button reaches past the dialog.");
            Assert.True(button.Y >= box.Y && button.Y + button.Height <= box.Y + box.Height + 0.5, "A button is outside the dialog.");
        }

        // The last line is reached by scrolling the body, and neither the header, the footer nor the page moves.
        double pageScroll = await page.EvaluateAsync<double>("scrollY");
        ILocator last = body.Locator("p").Last;
        await last.ScrollIntoViewIfNeededAsync();
        var line = await BoxAsync(last);
        var view = await BoxAsync(body);
        Assert.True(line.Y >= view.Y && line.Y + line.Height <= view.Y + view.Height + 0.5, "The last paragraph is not in view after scrolling.");
        Assert.Equal(top.Y, (await BoxAsync(header)).Y, 0.5);
        Assert.Equal(bottom.Y, (await BoxAsync(footer)).Y, 0.5);
        Assert.Equal(pageScroll, await page.EvaluateAsync<double>("scrollY"));
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileADialogOpensAndCloses(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        ILocator dialog = page.Locator("#dialog-invite");
        await page.Locator("#dialog-invite-open").ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Locator("#dialog-invite-open").ClickAsync();
            await Expect(dialog).ToBeVisibleAsync();
            await Expect(dialog).ToHaveCSSAsync("opacity", "1");
            await page.Keyboard.PressAsync("Escape");
            await Expect(dialog).ToBeHiddenAsync();
        });
    }

    // The positive control of the test above: without the preference the dialog does fade and rise.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutThePreferenceTheOpeningIsATransition(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dialog");
        ILocator dialog = sample.Page.Locator("#dialog-invite");
        Assert.NotEqual(0, await dialog.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
        await sample.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
        Assert.Equal(0, await dialog.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
