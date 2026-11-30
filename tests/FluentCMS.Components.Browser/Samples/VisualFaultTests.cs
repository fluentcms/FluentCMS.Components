using FluentCMS.Components.Browser.Harness;
using FluentCMS.Components.Browser.Visual;
using Xunit.Sdk;

namespace FluentCMS.Components.Browser.Samples;

// The comparison of the visual baselines must fail on a changed picture and pass an unchanged one.
// The pages and the baselines here are the test's own, in a folder that is deleted again, so these
// run in every run, with or without FLUENTCMS_VISUAL, and need no committed baseline.
public sealed class VisualFaultTests(GalleryFixture gallery) : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("fluentcms-visual-");

    public void Dispose() => _folder.Delete(recursive: true);

    private string Baselines => Path.Combine(_folder.FullName, "baselines");

    private string Output => Path.Combine(_folder.FullName, "output");

    private Snapshots Comparing() => new(gallery, new Snapshots.Folders(Baselines, Output, Updates: false));

    private Snapshots Updating() => new(gallery, new Snapshots.Folders(Baselines, Output, Updates: true));

    // A box with a rule along its top and, on request, a black square of some pixels inside it.
    private async Task<byte[]> ShootAsync(string ink, int width = 200, int mark = 0)
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"<!doctype html><body style='margin:0;background:#ffffff'><div id='box' style='width:{width}px;height:60px;border-top:4px solid {ink}'>"
            + $"<div style='width:{mark}px;height:{mark}px;margin:20px;background:#000000'></div></div>");
        return await page.Page.Locator("#box").ScreenshotAsync(VisualPage.OfElement);
    }

    private async Task TakeBaselineAsync(string name, byte[] png)
    {
        await using Snapshots snapshots = Updating();
        await snapshots.CheckAsync(name, png);
        snapshots.AssertAll();
    }

    [Fact]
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
    }

    [Fact]
    public async Task TheSameCaptureAndADifferenceWithinTheTolerancePass()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/box", await ShootAsync("#1d4ed8"));
        await snapshots.CheckAsync("sample/box", await ShootAsync($"#1d4e{0xd8 + VisualRun.ChannelTolerance:x2}"));
        snapshots.AssertAll();

        Assert.False(Directory.Exists(Path.Combine(Output, "failed")));
    }

    [Fact]
    public async Task AFewPixelsPassAndAPatchFails()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        await using Snapshots few = Comparing();
        await few.CheckAsync("sample/box", await ShootAsync("#1d4ed8", mark: 5));
        few.AssertAll();

        await using Snapshots patch = Comparing();
        await patch.CheckAsync("sample/box", await ShootAsync("#1d4ed8", mark: 6));
        XunitException failure = Assert.ThrowsAny<XunitException>(patch.AssertAll);

        Assert.True(5 * 5 <= VisualRun.AllowedPixels && 6 * 6 > VisualRun.AllowedPixels);
        Assert.Contains("sample/box: 36 pixels differ, the furthest by 255 of 255", failure.Message);
    }

    [Fact]
    public async Task ACaptureOfAnotherSizeFails()
    {
        await TakeBaselineAsync("sample/box", await ShootAsync("#1d4ed8"));

        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/box", await ShootAsync("#1d4ed8", width: 210));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("in 210 by 64, where the baseline is 200 by 64", failure.Message);
    }

    // A box under a strip whose height ends in a fraction of a pixel, as a demo is under lines of text.
    private async Task<byte[]> ShootUnderAsync(string strip, bool snap)
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"<!doctype html><body style='margin:0;background:#ffffff'><main><div style='height:{strip}'></div>"
            + "<div id='box' style='width:200px;padding:7.3px;border:1px solid #1d4ed8;border-radius:50%'><div style='height:20.6px;background:#111111'></div></div></main>");
        if (snap)
        {
            await VisualPage.SnapAsync(page.Page.Locator("#box"));
        }

        return await page.Page.Locator("#box").ScreenshotAsync(VisualPage.OfElement);
    }

    [Fact]
    public async Task ACaptureDoesNotChangeWithAFractionOfAPixelAboveIt()
    {
        byte[] whole = await ShootUnderAsync("40px", snap: true);

        // Without the snap the same box is drawn differently, which is the fault the snap is there for.
        byte[] loose = await ShootUnderAsync("40.5px", snap: false);
        Assert.False(whole.SequenceEqual(loose));
        foreach (string strip in new[] { "40.25px", "40.5px", "40.75px", "41px" })
        {
            byte[] snapped = await ShootUnderAsync(strip, snap: true);
            Assert.True(whole.SequenceEqual(snapped), $"The capture under {strip} differs.");
        }
    }

    [Fact]
    public async Task ACaptureWithNoBaselineFails()
    {
        await using Snapshots snapshots = Comparing();
        await snapshots.CheckAsync("sample/new", await ShootAsync("#1d4ed8"));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("sample/new: no baseline.", failure.Message);
    }

    [Fact]
    public async Task ACaptureOfOneFlatColourDoesNotBecomeABaseline()
    {
        await using Snapshots snapshots = Updating();
        await snapshots.CheckAsync("sample/empty", await ShootAsync("#ffffff"));
        XunitException failure = Assert.ThrowsAny<XunitException>(snapshots.AssertAll);

        Assert.Contains("sample/empty: the capture is one flat colour", failure.Message);
        Assert.False(File.Exists(Path.Combine(Baselines, "sample", "empty.png")));
    }
}
