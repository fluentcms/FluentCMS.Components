using System.Globalization;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

public sealed class DashboardTests(GalleryFixture gallery)
{
    private const string Path = "dashboard";

    [Theory]
    [ModeData]
    public async Task ScreenShowsTheSampleAndEachFigureOpensTheListItCounts(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await ScreenChecks.AssertFrameAsync(page, mode, "Good morning, Elena", "Home");

        await Expect(page.Locator("#dashboard-tiles .fl-stat-tile__value")).ToHaveTextAsync(
            [$"{ScreenChecks.Drafts}", $"{ScreenChecks.Scheduled}", "100", $"{ScreenChecks.Untranslated}"]);
        await Expect(page.Locator("#dashboard-drafts > tbody > tr > th")).ToContainTextAsync(
            ["What's new in the spring release", "Release notes 1.0", "A field guide to structured rich text"]);
        await Expect(page.Locator("#card-activity .fl-timeline__item")).ToHaveCountAsync(6);
        await Expect(page.Locator("#card-scheduled .fl-timeline__item")).ToHaveCountAsync(ScreenChecks.Scheduled);
        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "Articles", Exact = true })).ToHaveAttributeAsync("aria-valuetext", "128");
        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "AI assist, daily token budget" })).ToHaveAccessibleDescriptionAsync("Resets at midnight UTC");
        await Expect(page.Locator("#card-system dt")).ToHaveCountAsync(6);

        // A figure and the list behind it are counted from the same sample.
        var tiles = await page.Locator("#dashboard-tiles a.fl-stat-tile").EvaluateAllAsync<string[][]>(
            "tiles => tiles.map(tile => [tile.id, tile.href, tile.querySelector('.fl-stat-tile__value').textContent.trim()])");
        Assert.Equal(["tile-drafts", "tile-scheduled", "tile-published", "tile-translation"], tiles.Select(tile => tile[0]));

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#tile-drafts");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(tiles[0][1]);
        await ScreenChecks.AssertFrameAsync(page, mode, "Articles", "Articles");
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Drafts);
        await Expect(page.Locator("#list-views [aria-current=page]")).ToContainTextAsync("My drafts");

        foreach (string[] tile in tiles)
        {
            Assert.True((await page.GotoAsync(tile[1]))?.Ok);
            int count = int.Parse(tile[2], CultureInfo.InvariantCulture);
            await Expect(page.Range()).ToHaveTextAsync($"1 to {Math.Min(count, 10)} of {count}");
        }
    }

    [Theory]
    [ModeData]
    public async Task FrameKeepsTheAppearanceThroughItsLinksItsSearchAndItsRail(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Theme = "dark", Direction = "rtl" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Skip to content");
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#screen-main");

        await page.Locator("#screen-rail").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?theme=dark&dir=rtl&rail=1"));
        await Expect(page.Locator("#screen")).ToContainClassAsync("fl-app-shell--collapsed");
        await Expect(page.Locator("#screen-rail")).ToHaveAccessibleNameAsync("Expand sidebar");

        // The search is a native form: Enter in the field asks the page of results for the term, and the frame stays as it was.
        await page.Locator("#screen-search-input").FocusAsync();
        await keys.TypeAsync("spring");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "search?theme=dark&dir=rtl&rail=1&q=spring"));
        await Expect(page.Locator("#search-summary")).ToHaveTextAsync("1 result for “spring”");
        await Expect(page.Locator("#search-articles .gallery-results a")).ToHaveTextAsync(["What's new in the spring release"]);
        await Expect(page.Locator("#screen-search-input")).ToHaveValueAsync("spring");
        await Expect(page.Locator("#search-input")).ToHaveValueAsync("spring");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(page.Locator("#screen")).ToContainClassAsync("fl-app-shell--collapsed");

        await page.Locator("#screen-rail").ClickAsync();
        await Expect(page.Locator("#screen")).Not.ToContainClassAsync("fl-app-shell--collapsed");
        ILocator navigation = page.GetByRole(AriaRole.Navigation, new() { Name = "Main", Exact = true });
        await navigation.Locator("summary", new() { HasText = "Settings" }).ClickAsync();
        await navigation.GetByRole(AriaRole.Link, new() { Name = "Site settings" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "settings?theme=dark&dir=rtl"));
        await ScreenChecks.AssertFrameAsync(page, mode, "Site settings", "Site settings");
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb" }).GetByRole(AriaRole.Link, new() { Name = "Home" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?theme=dark&dir=rtl"));
        await ScreenChecks.AssertFrameAsync(page, mode, "Good morning, Elena", "Home");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task FrameWorksWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(Address(mode, "dashboard?theme=dark")))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));

        await page.Locator("#screen-rail").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?theme=dark&rail=1"));
        await Expect(page.Locator("#screen")).ToContainClassAsync("fl-app-shell--collapsed");

        await page.Locator("#screen-search-input").FillAsync("spring");
        await page.Locator("#screen-search-input").PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "search?theme=dark&rail=1&q=spring"));
        await Expect(page.Locator("#search-articles .gallery-results a")).ToHaveCountAsync(1);

        await page.Locator("#screen-nav .fl-navigation__link", new() { HasText = "Home" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?theme=dark&rail=1"));
        await page.Locator("#tile-scheduled").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&rail=1&view=scheduled"));
        await Expect(page.Rows()).ToHaveCountAsync(ScreenChecks.Scheduled);

        // The drawer of a narrow window opens through its invoker command, with no script.
        await page.SetViewportSizeAsync(320, 700);
        await page.GetByRole(AriaRole.Button, new() { Name = "Open navigation" }).ClickAsync();
        await page.Locator("#screen-drawer").GetByRole(AriaRole.Link, new() { Name = "Home" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?theme=dark&rail=1"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Good morning, Elena");
    }

    [Theory]
    [ModeData]
    public Task ScreenPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task At320BothDensitiesKeepTheTargetsTheReflowAndTheDrawer(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new()
            {
                Width = 320, Height = 800, Theme = "dark", Direction = "rtl", Density = density,
            });
            IPage page = sample.Page;
            foreach (ForcedColors colors in new[] { ForcedColors.None, ForcedColors.Active })
            {
                await page.EmulateMediaAsync(new() { ForcedColors = colors });
                await Wcag.AssertTargetSizesAsync(page);
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await ScreenChecks.AssertMainDoesNotScrollSidewaysAsync(page);
            }

            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
            await page.GetByRole(AriaRole.Button, new() { Name = "Open navigation" }).ClickAsync();
            ILocator articles = page.Locator("#screen-drawer").GetByRole(AriaRole.Link, new() { Name = "Articles" });
            await Expect(articles).ToBeVisibleAsync();
            await Wcag.AssertTargetSizesAsync(page);
            await Accessibility.AssertNoViolationsAsync(page);
            await articles.ClickAsync();
            await ScreenChecks.AssertFrameAsync(page, mode, "Articles", "Articles");
            await Expect(page.Locator("#screen-drawer")).Not.ToHaveAttributeAsync("open", "");
        }
    }

    [Theory]
    [ModeData]
    public async Task ShortWindowNeverObscuresFocus(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 1280, Height = 400, ReducedMotion = true });
        await ScreenChecks.AssertFocusIsNeverObscuredAsync(sample.Page);
    }

    private string Address(RenderMode mode, string rest) => new Uri(gallery.BaseAddress, $"{mode.Segment()}/{rest}").AbsoluteUri;
}
