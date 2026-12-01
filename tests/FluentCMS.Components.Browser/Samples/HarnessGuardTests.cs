using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Samples;

public sealed class HarnessGuardTests(GalleryFixture gallery)
{
    // The fragment keeps the options appended by OpenAsync out of the server request.
    private const string LightLtrPage = "tokens?theme=light&dir=ltr#fixed-appearance";

    [Theory]
    [ModeData]
    public async Task OpenRejectsAMissingRoute(RenderMode mode)
    {
        const string path = "missing-harness-test-page";
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using GalleryPage page = await gallery.OpenAsync(mode, path);
        });

        Assert.Contains($"/{mode.Segment()}/{path}", error.Message);
        Assert.Contains("HTTP 404", error.Message);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScanRejectsALightDocumentForTheDarkRun(RenderMode mode)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Accessibility.AssertNoViolationsAsync(gallery, mode, LightLtrPage));

        Assert.Contains("theme: expected 'dark', got 'light'", error.Message);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task OpenRejectsALeftToRightDocumentWhenRightToLeftWasRequested(RenderMode mode)
    {
        var options = new GalleryOptions { Theme = "light", Direction = "rtl" };
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using GalleryPage page = await gallery.OpenAsync(mode, LightLtrPage, options);
        });

        Assert.Contains("direction: expected 'rtl', got 'ltr'", error.Message);
    }

    // The options extend a query that the path brings, so the editor opens the article asked for, in the density asked for.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task OpenExtendsTheQueryOfThePath(RenderMode mode)
    {
        await using GalleryPage page = await gallery.OpenAsync(mode, "content-list/entry?id=whats-new-spring-release", new GalleryOptions { Density = "compact" });

        Assert.EndsWith("?id=whats-new-spring-release&density=compact", page.Page.Url);
        Assert.Equal("What's new in the spring release", await page.Page.Locator("main h1").InnerTextAsync());
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task OpenRejectsAPageInAnotherDensity(RenderMode mode)
    {
        // The fragment keeps the density of the options out of the request, so the page comes in the comfortable one.
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using GalleryPage page = await gallery.OpenAsync(mode, "tokens#fixed-appearance", new GalleryOptions { Density = "compact" });
        });

        Assert.Contains("density: expected 'compact', got 'comfortable'", error.Message);
    }

    // The router's focus on the heading is held back here, as a slow circuit or runtime holds it, so the page says it is
    // interactive well before the heading takes focus. Ready must not come before the heading has it (#193).
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ReadyWaitsForTheRouterToFocusTheHeading(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync();
        await context.AddInitScriptAsync("""
            (() => {
              const focus = HTMLElement.prototype.focus;
              HTMLElement.prototype.focus = function (...options) {
                if (this.localName !== 'h1') return focus.apply(this, options);
                setTimeout(() => focus.apply(this, options), 1000);
              };
            })();
            """);
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/field").AbsoluteUri))?.Ok);

        await GalleryFixture.WaitUntilReadyAsync(page, mode);

        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.querySelector('main h1')"), "Ready came before the heading had focus.");
    }

    [Theory]
    [InlineData(",")]
    [InlineData(" , , ")]
    [InlineData("")]
    [InlineData(" \t")]
    public void ConfiguredListMustSelectAtLeastOneMode(string value)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => RunSettings.ParseModes(value));

        Assert.Contains(RunSettings.ModesVariable, error.Message);
        Assert.Contains("at least one mode", error.Message);
    }

    [Fact]
    public void AnUnsetListRunsAllModesAndAValidListKeepsItsSelection()
    {
        Assert.Equal(Enum.GetValues<RenderMode>(), RunSettings.ParseModes(null));
        Assert.Equal([RenderMode.Wasm, RenderMode.Static], RunSettings.ParseModes(" wasm, STATIC, "));
    }
}
