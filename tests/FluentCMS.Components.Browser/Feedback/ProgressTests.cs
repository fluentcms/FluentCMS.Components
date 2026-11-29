using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class ProgressTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task DeterminateBarsHoldTheirValueAndBoundsAndZeroIsStillAValue(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "progress");
        IPage page = sample.Page;

        foreach ((string id, double value, string name) in new[] { ("progress-zero", 0.0, "Not started"), ("progress-quarter", 25, "A quarter"), ("progress-done", 100, "Done") })
        {
            ILocator bar = page.Locator("#" + id);
            await Expect(bar).ToHaveAccessibleNameAsync(name);
            Assert.Equal(value, await bar.EvaluateAsync<double>("el => el.value"));
            Assert.Equal(100, await bar.EvaluateAsync<double>("el => el.max"));
            Assert.Equal(value / 100, await bar.EvaluateAsync<double>("el => el.position"));
            Assert.False(await bar.EvaluateAsync<bool>("el => el.matches(':indeterminate')"));
        }

        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "Not started", Exact = true })).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData]
    public async Task WithNoValueTheBarIsIndeterminateAndHasNoValueToRead(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "progress");
        IPage page = sample.Page;
        ILocator bar = page.Locator("#progress-working");

        await Expect(bar).ToHaveAccessibleNameAsync("Working");
        Assert.True(await bar.EvaluateAsync<bool>("el => el.matches(':indeterminate') && el.position === -1 && !el.hasAttribute('value')"));
        await Expect(bar).ToHaveAttributeAsync("max", "100");
        await Expect(page.Locator("#progress-export")).ToHaveAccessibleNameAsync("Preparing the export");
        Assert.True(await page.Locator("#progress-export").EvaluateAsync<bool>("el => el.matches(':indeterminate')"));
    }

    [Theory]
    [ModeData]
    public async Task LabelsFiguresAndValueTextAreAssociatedWithoutColourAlone(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "progress");
        IPage page = sample.Page;

        await Expect(page.Locator("#progress-import")).ToHaveAccessibleNameAsync("Importing invoices");
        await Expect(page.Locator("#progress-storage")).ToHaveAccessibleNameAsync("Storage");
        await Expect(page.Locator("#progress-storage")).ToHaveAttributeAsync("aria-valuetext", "17.2 of 20 GB");
        await Expect(page.Locator("#progress-storage")).ToHaveTextAsync("17.2 of 20 GB");
        await Expect(page.Locator("#progress-storage + .fl-field__meta")).ToHaveTextAsync("17.2 of 20 GB");

        ILocator row = page.Locator(".fl-cluster:has(> #progress-budget)");
        await Expect(row.Locator("> span")).ToHaveTextAsync("40%");
        await Expect(row.Locator("> span")).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(page.Locator(".fl-cluster:has(> #progress-upload) > span")).ToHaveTextAsync("Done");
        await Expect(page.Locator(".fl-cluster:has(> #progress-row-working) > span")).ToHaveTextAsync("Loading");
        string tree = await page.Locator("#row").AriaSnapshotAsync();
        // The figure is the value of the bar once; the visible copy beside it is not a second node of the tree.
        Assert.Equal(1, tree.Split("40%").Length - 1);
        Assert.DoesNotContain("text: 40%", tree);
        Assert.Contains("progressbar \"Budget spent\"", tree);
        Assert.Equal(0, await page.Locator("main progress:not([aria-label]):not([id])").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task TheBarMovesUpToCompletionWhereTheModeIsInteractive(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "progress");
        IPage page = sample.Page;
        ILocator bar = page.Locator("#progress-live");
        Assert.Equal(0, await bar.EvaluateAsync<double>("el => el.value"));

        if (!mode.IsInteractive())
        {
            await Expect(page.Locator("#progress-advance")).ToBeDisabledAsync();
            await Expect(page.Locator("#progress-reset")).ToBeDisabledAsync();
            return;
        }

        KeyboardDriver keys = page.Keys();
        await page.Locator("#progress-advance").FocusAsync();
        for (int step = 1; step <= 4; step++)
        {
            await keys.PressAsync("Enter");
            await page.WaitForFunctionAsync("expected => document.querySelector('#progress-live').value === expected", step * 25);
        }

        await Expect(page.Locator("#progress-advance")).ToBeDisabledAsync();
        await Expect(bar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("fl-progress--success"));
        await Expect(page.Locator(".fl-cluster:has(> #progress-live) > span")).ToHaveTextAsync("100%");
        Assert.Equal(1.0, await bar.EvaluateAsync<double>("el => el.position"));
        await page.Locator("#progress-reset").ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#progress-live').value === 0");
        await Expect(bar).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex("fl-progress--success"));
    }

    [Theory]
    [ModeData]
    public async Task UnderReducedMotionTheIndeterminateBarStandsStillAndOtherwiseTravels(RenderMode mode)
    {
        await using GalleryPage moving = await gallery.OpenAsync(mode, "progress");
        Assert.Equal("fl-progress-travel", await moving.Page.Locator("#progress-working").EvaluateAsync<string>("el => getComputedStyle(el).animationName"));

        await using GalleryPage still = await gallery.OpenAsync(mode, "progress", new GalleryOptions { ReducedMotion = true });
        Assert.Equal("none", await still.Page.Locator("#progress-working").EvaluateAsync<string>("el => getComputedStyle(el).animationName"));
        Assert.Contains("repeating-linear-gradient", await still.Page.Locator("#progress-working").EvaluateAsync<string>("el => getComputedStyle(el).backgroundImage"));
    }
}
