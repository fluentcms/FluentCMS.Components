using FluentCMS.Components.Browser.Harness;
using FluentCMS.Components.Browser.Visual;
using Microsoft.Playwright;
using Xunit.Sdk;

namespace FluentCMS.Components.Browser.Samples;

// The comparison of the visual baselines must fail on a changed picture and pass an unchanged one.
// The pages and the baselines here are the test's own, in a folder that is deleted again, so these
// run in every Chromium run, with or without FLUENTCMS_VISUAL, and need no committed baseline.
public sealed class VisualFaultTests(GalleryFixture gallery) : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("fluentcms-visual-");

    public void Dispose() => _folder.Delete(recursive: true);

    private string Baselines => Path.Combine(_folder.FullName, "baselines");

    private string Output => Path.Combine(_folder.FullName, "output");

    private Snapshots Comparing() => new(gallery, new Snapshots.Folders(Baselines, Output, Updates: false));

    private Snapshots Updating() => new(gallery, new Snapshots.Folders(Baselines, Output, Updates: true));

    private const string ChromiumOnly = "The comparison is that of the visual baselines, which are Chromium's.";

    public static bool IsChromium => RunSettings.Browser == "chromium";

    // A box with a rule along its top and, on request, a square of some pixels inside it.
    private async Task<byte[]> ShootAsync(string ink, int width = 200, int mark = 0, string markInk = "#d8d8d8")
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"<!doctype html><body style='margin:0;background:#ffffff'><div id='box' style='width:{width}px;height:60px;border-top:4px solid {ink}'>"
            + $"<div style='width:{mark}px;height:{mark}px;margin:20px;background:{markInk}'></div></div>");
        return await page.Page.Locator("#box").ScreenshotAsync(VisualPage.OfElement);
    }

    private async Task TakeBaselineAsync(string name, byte[] png)
    {
        await using Snapshots snapshots = Updating();
        await snapshots.CheckAsync(name, png);
        snapshots.AssertAll();
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task AChangedColourFailsAndLeavesExpectedActualAndDiff()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        // 8 of 255 in one channel: too little to see side by side, and more than the tolerance.
        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/box", await ShootAsync("#1d4ee0"));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("sample/box: 800 pixels differ, the furthest by 8 of 255, in 200 by 64.", failure.Message);
        foreach (string image in new[] { "expected", "actual", "diff" })
        {
            Assert.True(new FileInfo(Path.Combine(Output, "failed", "sample", $"box.{image}.png")).Length > 0, $"The {image} image was not written.");
        }

        Assert.True(File.Exists(Path.Combine(Output, "actual", "sample", "box.png")));
        Assert.True(File.Exists(Path.Combine(Output, "changed", "sample", "box.png")));
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task TheSameCaptureAndADifferenceWithinTheTolerancePass()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/box", await ShootAsync("#1d4ed8"));
        await snapshots.CheckAsync("sample/box", await ShootAsync($"#1d4e{0xd8 + VisualRun.ChannelTolerance:x2}"));
        snapshots.AssertAll();

        Assert.False(Directory.Exists(Path.Combine(Output, "failed")));
        Assert.False(Directory.Exists(Path.Combine(Output, "changed")));
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task AFewPixelsOfAShadePassAndAPatchOrAMarkFails()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        // The square is 39 of 255 from the white under it, as an edge drawn by another processor may be.
        await using Snapshots few = Comparing();
        await few.CheckAsync("sample/box", await ShootAsync("#1d4ed8", mark: 5));
        few.AssertAll();

        await using Snapshots patch = Comparing();
        await patch.CheckAsync("sample/box", await ShootAsync("#1d4ed8", mark: 6));
        XunitException tooMany = Assert.ThrowsAny<XunitException>(patch.AssertAll);

        await using Snapshots mark = Comparing();
        await mark.CheckAsync("sample/box", await ShootAsync("#1d4ed8", mark: 2, markInk: "#000000"));
        XunitException tooFar = Assert.ThrowsAny<XunitException>(mark.AssertAll);

        Assert.True(5 * 5 <= VisualRun.AllowedPixels && 6 * 6 > VisualRun.AllowedPixels && 39 <= VisualRun.AllowedDistance);
        Assert.Contains("sample/box: 36 pixels differ, the furthest by 39 of 255", tooMany.Message);
        Assert.Contains("sample/box: 4 pixels differ, the furthest by 255 of 255", tooFar.Message);
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task ACaptureOfAnotherSizeFails()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/box", await ShootAsync("#1d4ed8", width: 210));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("in 210 by 64, where the baseline is 200 by 64", failure.Message);
    }

    // A box under a strip whose height ends in a fraction of a pixel, as a demo is under lines of text.
    private async Task<byte[]> ShootUnderAsync(string strip, bool snap, bool redraw = false)
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"<!doctype html><body style='margin:0;background:#ffffff'><main><div style='height:{strip}'></div>"
            + "<div id='box' style='width:200px;padding:7.3px;border:1px solid #1d4ed8;border-radius:50%'><div style='height:20.6px;background:#111111'></div></div></main>");
        if (snap)
        {
            await VisualPage.SnapAsync(page.Page.Locator("#box"));
        }

        if (redraw)
        {
            await VisualPage.RedrawAloneAsync(page.Page.Locator("#box"));
        }

        return await page.Page.Locator("#box").ScreenshotAsync(VisualPage.OfElement);
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task ACaptureDoesNotChangeWithAFractionOfAPixelAboveIt()
    {
        string[] fractions = ["40.25px", "40.5px", "40.75px"];
        byte[] whole = await ShootUnderAsync("40px", snap: true);

        // Without the snap the same box is drawn differently, which is the fault the snap is there for.
        byte[] loose = await ShootUnderAsync("40.5px", snap: false);
        Assert.False(whole.SequenceEqual(loose));

        // The snap alone, as the control of a state is captured. It holds a whole pixel above only in the
        // browser of the Playwright package: Chrome and Edge as installed draw with the graphics processor,
        // which draws the curve of a box of the page differently on an odd row than on an even one.
        foreach (string strip in RunSettings.BrowserPath is null ? [.. fractions, "41px"] : fractions)
        {
            byte[] snapped = await ShootUnderAsync(strip, snap: true);
            Assert.True(whole.SequenceEqual(snapped), $"The capture under {strip} differs.");
        }

        // The snap and the redraw, as a demo is captured: in a layer of its own the box is the same on every row.
        byte[] drawn = await ShootUnderAsync("40px", snap: true, redraw: true);
        foreach (string strip in (string[])[.. fractions, "41px"])
        {
            byte[] snapped = await ShootUnderAsync(strip, snap: true, redraw: true);
            Assert.True(drawn.SequenceEqual(snapped), $"The capture under {strip} differs after the redraw.");
        }
    }

    // A box as a demo is, under a strip: with a sticky box in a region that scrolls, which the browser
    // draws as a layer of its own, and an icon. The page is drawn once before the box is moved, as a gallery page is.
    private async Task<byte[]> ShootDemoUnderAsync(string strip, bool redraw)
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"<!doctype html><body style='margin:0;background:#ffffff'><main><div style='height:{strip}'></div>"
            + "<div id='box' style='width:200px;padding:8px;border:1px solid #1d4ed8'>"
            + "<div style='overflow:auto;height:30px;background:#ffffff'><div style='width:400px'><div style='position:sticky;left:0;width:150px;padding-top:3.3px'>"
            + "<div style='height:1px;background:#111111'></div><div style='height:7.4px'></div><div style='height:1px;background:#111111'></div></div></div></div>"
            + "<svg viewBox='0 0 24 24' style='display:block;width:16px;height:16px;fill:none;stroke:#111111;stroke-width:2'><circle cx='12' cy='12' r='10' /></svg>"
            + "</div></main>");
        await page.Page.ScreenshotAsync(VisualPage.OfWindow);
        ILocator box = page.Page.Locator("#box");
        await VisualPage.SnapAsync(box);
        if (redraw)
        {
            await VisualPage.RedrawAloneAsync(box);
        }

        return await box.ScreenshotAsync(VisualPage.OfElement);
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task ACaptureDoesNotChangeWithTheHeightAboveIt()
    {
        // A fraction above: the sticky box would stay as it was drawn before the box was moved.
        string[] fractions = ["40.25px", "40.5px"];
        // Whole pixels above: some of these put the edge of a tile, which is 254 pixels from the last, across the icon.
        string[] rows = ["198px", "204px", "210px", "216px"];

        byte[] drawn = await ShootDemoUnderAsync("40px", redraw: true);
        foreach (string strip in fractions.Concat(rows))
        {
            byte[] capture = await ShootDemoUnderAsync(strip, redraw: true);
            Assert.True(drawn.SequenceEqual(capture), $"The capture under {strip} differs.");
        }

        // Without the redraw both change the capture, which is the fault the redraw is there for. The edge of
        // a tile changes a curve only where the page is drawn without the graphics processor, as the browser
        // of the Playwright package draws it. A browser of your own may draw with it, as Chrome and Edge do,
        // and then no height above changes the icon, so only the fraction is held there.
        byte[] moved = await ShootDemoUnderAsync("40px", redraw: false);
        foreach (string[] strips in RunSettings.BrowserPath is null ? new[] { fractions, rows } : [fractions])
        {
            bool changed = false;
            foreach (string strip in strips)
            {
                byte[] capture = await ShootDemoUnderAsync(strip, redraw: false);
                changed |= !moved.SequenceEqual(capture);
            }

            Assert.True(changed, $"Without the redraw no capture under {string.Join(", ", strips)} differs.");
        }
    }

    // A box with two curves, a text field and a patch over a part of it. Drawn again, the page is first
    // drawn with a patch of another colour, which then takes the colour it has on the fresh page.
    private static async Task<byte[]> ShootPatchAsync(IBrowser browser, bool drawnAgain)
    {
        await using IBrowserContext context = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        IPage page = await context.NewPageAsync();
        await page.SetContentAsync(
            "<!doctype html><body style='margin:0;background:#ffffff'><div id='box' style='position:relative;width:240px;height:120px'>"
            + "<svg viewBox='0 0 24 24' style='position:absolute;left:10.3px;top:9.7px;width:64px;height:64px;fill:none;stroke:#111111;stroke-width:2'><circle cx='12' cy='12' r='10' /></svg>"
            + "<div style='position:absolute;left:100.4px;top:20.6px;width:90.5px;height:70.3px;border:1.5px solid #1d4ed8;border-radius:50%'></div>"
            + $"<div id='patch' style='position:absolute;left:33px;top:27px;width:111px;height:37px;background:{(drawnAgain ? "#aa2244" : "#22aa44")};opacity:.5'></div>"
            + "<input value='abc' style='position:absolute;left:20px;top:84px;width:120px'></div>");
        if (drawnAgain)
        {
            await page.ScreenshotAsync(VisualPage.OfWindow);
            await page.Locator("#patch").EvaluateAsync("patch => { patch.style.background = '#22aa44'; }");
        }

        return await page.Locator("#box").ScreenshotAsync(VisualPage.OfElement);
    }

    // The browsers are the row's own, so it holds the arguments of a visual run in every run.
    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task APageDrawnAgainInAPartGivesTheCaptureOfAFreshPage()
    {
        const string whole = "--disable-partial-raster";
        Assert.Contains(whole, VisualRun.BrowserArguments);

        await using IBrowser browser = await gallery.LaunchAsync(VisualRun.BrowserArguments);
        byte[] fresh = await ShootPatchAsync(browser, drawnAgain: false);
        byte[] again = await ShootPatchAsync(browser, drawnAgain: true);
        Assert.True(fresh.SequenceEqual(again), "The page drawn again in a part is not the capture of the fresh page.");

        // Without the argument the curves beside the patch come out a shade apart, which is the fault it is
        // there for. Chrome and Edge as installed do not show it on this page, so there only the half above is held.
        if (RunSettings.BrowserPath is null)
        {
            await using IBrowser inParts = await gallery.LaunchAsync(VisualRun.BrowserArguments.Where(argument => argument != whole));
            fresh = await ShootPatchAsync(inParts, drawnAgain: false);
            again = await ShootPatchAsync(inParts, drawnAgain: true);
            Assert.False(fresh.SequenceEqual(again), $"Without {whole} the page drawn again in a part is the capture of the fresh page.");
        }
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task APageThatLostAStylesheetIsRefused()
    {
        // The page and its stylesheets are answered here, from one origin, as those of the gallery are.
        await using GalleryPage page = await gallery.OpenBlankAsync("");
        await page.Page.RouteAsync("**/kept.css", route => route.FulfillAsync(new() { ContentType = "text/css", Body = "body { margin: 0 }" }));
        await page.Page.RouteAsync("**/lost.css", route => route.AbortAsync());
        await page.Page.RouteAsync("**/gone.css", route => route.FulfillAsync(new() { Status = 404, ContentType = "text/html", Body = "<!doctype html><title>Not found</title>" }));
        await page.Page.RouteAsync("**/with-*", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = $"<!doctype html><link rel='stylesheet' href='kept.css'><link rel='stylesheet' href='{route.Request.Url.Split("with-")[1]}'><body>Sample",
        }));

        await page.Page.GotoAsync("https://sample.invalid/with-kept.css");
        await VisualPage.AssertStyledAsync(page.Page);

        foreach (string file in new[] { "lost.css", "gone.css" })
        {
            await page.Page.GotoAsync($"https://sample.invalid/with-{file}");
            XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => VisualPage.AssertStyledAsync(page.Page));
            Assert.Contains($"https://sample.invalid/{file} did not load.", failure.Message);
        }

        await page.Page.GotoAsync("https://sample.invalid/with-kept.css");
        await page.Page.EvaluateAsync("() => { document.head.append(Object.assign(document.createElement('link'), { rel: 'stylesheet' })); }");
        XunitException nameless = await Assert.ThrowsAnyAsync<XunitException>(() => VisualPage.AssertStyledAsync(page.Page));
        Assert.Contains("<link rel=\"stylesheet\"> did not load.", nameless.Message);
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task ACaptureWithNoBaselineFails()
    {
        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/new", await ShootAsync("#1d4ed8"));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("sample/new: no baseline.", failure.Message);
    }

    [Fact(Skip = ChromiumOnly, SkipUnless = nameof(IsChromium))]
    public async Task ACaptureOfOneFlatColourDoesNotBecomeABaseline()
    {
        await using Snapshots snapshots = Updating();
        await snapshots.CheckAsync("sample/empty", await ShootAsync("#ffffff"));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("sample/empty: the capture is one flat colour", failure.Message);
        Assert.False(File.Exists(Path.Combine(Baselines, "sample", "empty.png")));
    }
}
