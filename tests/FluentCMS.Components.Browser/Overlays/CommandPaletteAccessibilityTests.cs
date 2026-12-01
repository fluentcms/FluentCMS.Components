using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

// The palette has two forms: the search form of static rendering, and the list of an interactive mode, whose markup
// CommandPalettePrerenderTests proves to be the prerendered one. So its look is checked in static and in server.
public sealed class CommandPaletteAccessibilityTests(GalleryFixture gallery)
{
    private static readonly GalleryOptions[] Looks =
    [
        new() { ReducedMotion = true },
        new() { ReducedMotion = true, Theme = "dark", Density = "compact", Direction = "rtl" },
    ];

    private static async Task<IPage> OpenPaletteAsync(GalleryPage sample, RenderMode mode, string opener = "#palette-open", string dialog = "#palette")
    {
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        await page.Locator(opener).ClickAsync();
        await Expect(page.Locator(dialog)).ToBeVisibleAsync();
        await Expect(page.Locator(dialog)).ToHaveCSSAsync("opacity", "1");
        if (mode.IsInteractive())
        {
            await Expect(page.Locator(dialog)).ToHaveAttributeAsync("data-fl-overlay-open", "1:1");
            await Expect(page.Locator($"{dialog} [role=option][aria-selected=true]")).ToHaveCountAsync(1);
        }
        return page;
    }

    [Theory]
    [ModeData(Pages = ["command-palette", "search"])]
    public Task GalleryPassesAxe(RenderMode mode, string page) => Accessibility.AssertNoViolationsAsync(gallery, mode, page);

    // A closed dialog is not in the accessibility tree, so the palette is scanned while it is open: with its results,
    // with nothing that matches, and as the search form. Targets are measured in both densities.
    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task TheOpenPalettePassesAxeAndKeepsItsTargetsLargeEnough(RenderMode mode)
    {
        foreach (GalleryOptions options in Looks)
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", options);
            IPage page = await OpenPaletteAsync(sample, mode);
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
            if (mode.IsInteractive())
            {
                await page.Keyboard.TypeAsync("zzzz");
                await Expect(page.Locator("#palette").GetByRole(AriaRole.Status)).ToContainTextAsync("Nothing matches");
                await Accessibility.AssertNoViolationsAsync(page);
            }
        }
    }

    // The meta of an option that the pointer is on, or presses, stays legible on the hover and pressed backgrounds of the
    // dialog (#178). The option chosen is not the selected one, whose meta takes the colour of its text.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AHoveredOrPressedOptionKeepsItsMetaLegible(RenderMode mode)
    {
        foreach (string theme in new[] { "light", "dark" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { ReducedMotion = true, Theme = theme });
            IPage page = await OpenPaletteAsync(sample, mode);
            string id = await page.Locator("#palette [role=option][aria-selected=false]:not([aria-disabled=true]):has(.fl-command-palette__meta)").First.GetAttributeAsync("id")
                ?? throw new InvalidOperationException("The option has no id.");
            ILocator option = page.Locator($"[id='{id}']");
            await option.HoverAsync();
            await Expect(option).ToHaveAttributeAsync("aria-selected", "false");
            Assert.True(await option.EvaluateAsync<bool>("el => el.matches(':hover')"), "The option is not hovered.");
            await Accessibility.AssertNoViolationsAsync(page);

            await page.Mouse.DownAsync();
            Assert.True(await option.EvaluateAsync<bool>("el => el.matches(':active')"), "The option is not pressed.");
            await Accessibility.AssertNoViolationsAsync(page);
            await page.Keyboard.PressAsync("Escape");
            await page.Mouse.UpAsync();
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheSearchingStatePassesAxe(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { ReducedMotion = true, Theme = "dark" });
        IPage page = await OpenPaletteAsync(sample, mode, "#palette-find-open", "#palette-find");
        // One letter is answered after a second and a half, which is the time of the scan.
        await page.Keyboard.TypeAsync("w");
        await Expect(page.Locator("#palette-find").GetByRole(AriaRole.Status)).ToContainTextAsync("Searching…");
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheSearchPageWithResultsAndWithNonePassesAxe(RenderMode mode)
    {
        foreach (string query in new[] { "webhooks", "settings", "zzzz" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "search");
            IPage page = sample.Page;
            await page.Locator("#search-input").FillAsync(query);
            await page.Locator("#search-submit").ClickAsync();
            await Expect(page.Locator("#search-summary")).ToContainTextAsync($"“{query}”");
            await Accessibility.AssertNoViolationsAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task RightToLeftMirrorsARowAndKeepsTheKeysInTheirOrder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { Direction = "rtl", ReducedMotion = true });
        IPage page = await OpenPaletteAsync(sample, mode);
        ILocator row = page.Locator("#palette [role=option]").First;
        var icon = await BoxAsync(row.Locator(".fl-icon").First);
        var text = await BoxAsync(row.Locator(".fl-command-palette__text"));
        var keys = row.Locator(".fl-command-palette__shortcut > kbd");
        var first = await BoxAsync(keys.First);
        var second = await BoxAsync(keys.Last);
        Assert.True(icon.X > text.X, "The icon is not at the inline start of the row.");
        Assert.True(first.X + first.Width < text.X + 1, "The keys are not at the inline end of the row.");
        // G then B is pressed in that order, whatever the reading direction.
        Assert.True(first.X < second.X, "The keys were mirrored.");
        var search = await BoxAsync(page.Locator("#palette .fl-command-palette__search > .fl-icon"));
        var escape = await BoxAsync(page.Locator("#palette .fl-command-palette__search > kbd"));
        Assert.True(escape.X < search.X, "The search box was not mirrored.");
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ForcedColoursKeepTheBorderOfThePaletteAndMarkTheActiveAndTheDisabledResult(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
        await OpenPaletteAsync(sample, mode);
        ILocator dialog = page.Locator("#palette");
        await Expect(dialog).ToHaveCSSAsync("border-top-style", "solid");
        Assert.NotEqual("0px", await dialog.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));

        const string colours = "el => { const style = getComputedStyle(el); return [style.borderTopColor, style.color]; }";
        string[] active = await dialog.Locator("[role=option][aria-selected=true]").EvaluateAsync<string[]>(colours);
        string[] other = await dialog.Locator("[role=option][aria-selected=false]:not([aria-disabled])").First.EvaluateAsync<string[]>(colours);
        string[] disabled = await dialog.Locator("[role=option][aria-disabled=true]").EvaluateAsync<string[]>(colours);
        // The active result is told by a border in the highlight colour, since its background is not drawn.
        Assert.NotEqual(other[0], active[0]);
        Assert.NotEqual(other[1], disabled[1]);
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server)]
    public async Task ThePageAndTheOpenPaletteReflowAtThreeHundredTwentyPixels(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { Width = 320, Height = 640, ReducedMotion = true });
        IPage page = sample.Page;
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await Wcag.AssertTargetSizesAsync(page);
        await OpenPaletteAsync(sample, mode);
        await Wcag.AssertNoHorizontalScrollAsync(page);
        await Wcag.AssertTargetSizesAsync(page);

        ILocator dialog = page.Locator("#palette");
        var box = await BoxAsync(dialog);
        Assert.Equal(16, box.X, 1.0);
        Assert.Equal(288, box.Width, 1.0);
        Assert.True(box.Y >= 15 && box.Y + box.Height <= 625, $"The palette spans {box.Y} to {box.Y + box.Height} of 640 pixels.");
        if (mode.IsInteractive())
        {
            // The list scrolls inside the palette; the search box and the keys at the foot stay in view.
            ILocator list = dialog.GetByRole(AriaRole.Listbox);
            Assert.True(await list.EvaluateAsync<bool>("el => el.scrollHeight > el.clientHeight"), "The list fits and nothing scrolls.");
            Assert.False(await list.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), "The list scrolls sideways.");
            var footer = await BoxAsync(dialog.Locator(".fl-command-palette__footer"));
            Assert.True(footer.Y + footer.Height <= box.Y + box.Height + 0.5, "The footer left the palette.");
            await page.Keyboard.PressAsync("ArrowUp");
            ILocator last = dialog.Locator("[role=option][aria-selected=true]");
            var row = await BoxAsync(last);
            var view = await BoxAsync(list);
            Assert.True(row.Y >= view.Y && row.Y + row.Height <= view.Y + view.Height + 0.5, "The active result is not scrolled into view.");
            Assert.True(row.X >= box.X && row.X + row.Width <= box.X + box.Width, "A result reaches past the palette.");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static, RenderMode.Server, RenderMode.Wasm)]
    public async Task ReducedMotionHoldsWhileThePaletteOpensAndCloses(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator dialog = page.Locator("#palette");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await page.Keyboard.PressAsync("Control+k");
            await Expect(dialog).ToBeVisibleAsync();
            await Expect(dialog).ToHaveCSSAsync("opacity", "1");
            if (mode.IsInteractive())
            {
                // The active result changes its colours and nothing moves. A text that filters the list makes the
                // palette shorter at once, which is a new layout and not a movement, and is left out here.
                await page.Keyboard.PressAsync("ArrowDown");
                await Expect(dialog.Locator("[role=option]").Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
            }
            await page.Keyboard.PressAsync("Escape");
            await Expect(dialog).ToBeHiddenAsync();
        });
    }

    // The positive control of the test above: without the preference the palette does fade.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutThePreferenceTheOpeningIsATransition(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "command-palette");
        ILocator dialog = sample.Page.Locator("#palette");
        Assert.NotEqual(0, await dialog.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
        await sample.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
        Assert.Equal(0, await dialog.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).transitionDuration)"));
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element has no box.");
}
