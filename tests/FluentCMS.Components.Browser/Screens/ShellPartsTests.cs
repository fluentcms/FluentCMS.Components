using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// The parts of a page that the shell of the library gives the screens: the page and its measure, the bands, the bar at
// the foot of a narrow shell, the columns, and the header that folds below 80rem.
public sealed class ShellPartsTests(GalleryFixture gallery)
{
    private const string Editor = "content-list/entry";

    private sealed record Box(double Left, double Right, double Top, double Bottom)
    {
        public double Width => Right - Left;
    }

    private static async Task<Box> BoxAsync(IPage page, string selector)
    {
        double[] box = await page.EvaluateAsync<double[]>(
            "s => { const r = document.querySelector(s).getBoundingClientRect(); return [r.left, r.right, r.top, r.bottom]; }", selector);
        return new Box(box[0], box[1], box[2], box[3]);
    }

    // The padding box of the main region, without its scrollbar.
    private static async Task<Box> RegionAsync(IPage page)
    {
        double[] box = await page.EvaluateAsync<double[]>("""
            () => { const main = document.querySelector('.fl-app-shell__main'), r = main.getBoundingClientRect();
                    return [r.left + main.clientLeft, r.left + main.clientLeft + main.clientWidth, r.top, r.top + main.clientHeight]; }
            """);
        return new Box(box[0], box[1], box[2], box[3]);
    }

    private static async Task ScrollToEndAsync(IPage page) =>
        await page.EvaluateAsync("() => { const main = document.querySelector('.fl-app-shell__main'); main.scrollTop = main.scrollHeight; }");

    [Theory]
    [ModeData(Check = PageCheck.Look, Pages = [Editor, "settings"])]
    public async Task ThePageKeepsItsMeasureAndTheBandsSpanTheRegionInLineWithIt(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Width = 2400, Height = 900 });
        IPage page = sample.Page;

        // 90rem for a page, 50rem for a form.
        double measure = path == "settings" ? 800 : 1440;
        Box region = await RegionAsync(page);
        Box content = await BoxAsync(page, ".fl-app-shell__main > .fl-app-shell__page");
        Assert.Equal(measure, content.Width, 0.5);
        Assert.Equal((region.Left + region.Right) / 2, (content.Left + content.Right) / 2, 0.5);

        Box band = await BoxAsync(page, ".fl-app-shell__band--sticky");
        Assert.Equal(region.Left, band.Left, 0.5);
        Assert.Equal(region.Right, band.Right, 0.5);
        Assert.Equal(region.Top, band.Top, 0.5);
        Box header = await BoxAsync(page, ".fl-app-shell__band--sticky > .fl-page-header");
        Assert.Equal(content.Left, header.Left, 0.5);
        Assert.Equal(content.Width, header.Width, 0.5);

        // The tabs as a band: their line spans the region, and their list starts where the page starts.
        // On the settings page they sit last in the sticky band, under the header.
        string tabsBand = path == "settings" ? ".fl-app-shell__band--sticky > .fl-tabs" : ".fl-tabs.fl-app-shell__band";
        if (path != "settings")
        {
            Box tabs = await BoxAsync(page, tabsBand);
            Assert.Equal(region.Left, tabs.Left, 0.5);
            Assert.Equal(region.Right, tabs.Right, 0.5);
        }
        double list = await page.EvaluateAsync<double>("""
            sel => { const list = document.querySelector(sel + ' > .fl-tabs__list');
                    return list.getBoundingClientRect().left + parseFloat(getComputedStyle(list).paddingInlineStart); }
            """, tabsBand);
        Assert.Equal(content.Left, list, 0.5);
    }

    [Theory]
    [ModeData(RenderMode.Static, Check = PageCheck.Look, Page = "settings")]
    public async Task TabsInTheStickyBandStayUnderTheHeaderWhenTheRegionScrolls(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings", new() { Width = 1280, Height = 500 });
        IPage page = sample.Page;
        await ScrollToEndAsync(page);
        Box band = await BoxAsync(page, ".fl-app-shell__band--sticky");
        Box tabs = await BoxAsync(page, "#settings-tabs");
        Box region = await RegionAsync(page);
        Assert.Equal(region.Top, band.Top, 1);
        Assert.True(tabs.Bottom <= band.Bottom + 0.5 && tabs.Top >= band.Top);
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = Editor)]
    public async Task TheBandStaysInViewFrom48remAndTheBarHoldsSaveBelow(RenderMode mode)
    {
        await using (GalleryPage wide = await gallery.OpenAsync(mode, Editor, new() { Width = 1280, Height = 600 }))
        {
            IPage page = wide.Page;
            await Expect(page.Locator(".fl-app-shell__bar")).ToBeHiddenAsync();
            await Expect(page.Locator("#entry-save")).ToBeVisibleAsync();
            await ScrollToEndAsync(page);
            Assert.Equal((await RegionAsync(page)).Top, (await BoxAsync(page, ".fl-app-shell__band--sticky")).Top, 0.5);
        }

        await using (GalleryPage narrow = await gallery.OpenAsync(mode, Editor, new() { Width = 320, Height = 600 }))
        {
            IPage page = narrow.Page;
            // The bar repeats Save, so Save leaves the band; the other actions of the band stay.
            await Expect(page.Locator(".fl-app-shell__bar")).ToBeVisibleAsync();
            await Expect(page.Locator("#entry-save")).ToBeHiddenAsync();
            await Expect(page.Locator("#entry-more")).ToBeVisibleAsync();
            Box region = await RegionAsync(page);
            Assert.Equal(region.Bottom, (await BoxAsync(page, ".fl-app-shell__bar")).Bottom, 0.5);
            await ScrollToEndAsync(page);
            Assert.True((await BoxAsync(page, ".fl-app-shell__band--sticky")).Bottom <= region.Top, "The band stayed in view in a narrow shell.");
            Assert.Equal(region.Bottom, (await BoxAsync(page, ".fl-app-shell__bar")).Bottom, 0.5);
        }
    }

    // An action marked as repeated leaves the band only where a bar repeats it. Static alone: the mark and the bar are put
    // in by script, which an interactive render would not know of.
    [Theory]
    [ModeData(RenderMode.Static, Check = PageCheck.Look, Page = "settings")]
    public async Task WithNoBarARepeatedActionStaysInTheBand(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings", new() { Width = 320, Height = 600 });
        IPage page = sample.Page;
        await Expect(page.Locator(".fl-app-shell__bar")).ToHaveCountAsync(0);
        await page.Locator("#settings-save").EvaluateAsync("el => el.classList.add('fl-app-shell__repeated')");
        await Expect(page.Locator("#settings-save")).ToBeVisibleAsync();

        await page.EvaluateAsync(
            "() => { const bar = document.createElement('div'); bar.className = 'fl-app-shell__bar'; document.querySelector('.fl-app-shell__main').append(bar); }");
        await Expect(page.Locator("#settings-save")).ToBeHiddenAsync();
        await Expect(page.Locator("#settings-discard")).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "dashboard")]
    public async Task TheColumnsAreTwoToOneAndOneColumnInANarrowWindow(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard");
        IPage page = sample.Page;
        Box main = await BoxAsync(page, ".fl-columns > .fl-columns__main");
        Box side = await BoxAsync(page, ".fl-columns > .fl-columns__side");
        Assert.Equal(2 * side.Width, main.Width, 2);
        Assert.Equal(main.Top, side.Top, 0.5);
        Assert.True(side.Left > main.Right, "The side column is not after the main column.");

        await page.SetViewportSizeAsync(320, 800);
        main = await BoxAsync(page, ".fl-columns > .fl-columns__main");
        side = await BoxAsync(page, ".fl-columns > .fl-columns__side");
        Assert.Equal(main.Width, side.Width, 0.5);
        Assert.True(side.Top >= main.Bottom, "The side column is not under the main column.");
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "dashboard")]
    public async Task TheHeaderFoldsItsDetailsAndItsSearchBelow80rem(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard");
        IPage page = sample.Page;
        ILocator details = page.Locator(".fl-app-shell__header .fl-app-shell__detail");

        // The shell is 80rem wide.
        await Expect(page.Locator("#screen-search")).ToBeVisibleAsync();
        await Expect(page.Locator(".fl-app-shell__search")).ToBeHiddenAsync();
        Assert.True(await details.CountAsync() > 0);
        foreach (ILocator detail in await details.AllAsync())
        {
            await Expect(detail).ToBeVisibleAsync();
        }

        await page.SetViewportSizeAsync(1279, 800);
        await Expect(page.Locator(".fl-app-shell__center")).ToBeHiddenAsync();
        await Expect(page.Locator(".fl-app-shell__search")).ToBeVisibleAsync();
        foreach (ILocator detail in await details.AllAsync())
        {
            await Expect(detail).ToBeHiddenAsync();
        }
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "app-shell")]
    public async Task WithNoSearchButtonTheSearchStaysAtEveryWidth(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "app-shell", new() { Width = 320, Height = 800 });
        await Expect(sample.Page.Locator("#shell-search-input")).ToBeVisibleAsync();
    }
}
