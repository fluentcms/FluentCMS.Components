using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using System.Web;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Foundations;

// The tile grid of the patterns page: a CSS pattern on native checkboxes, radios and buttons.
public sealed class TileGridPatternTests(GalleryFixture gallery)
{
    private const string Path = "patterns";
    private const string Files = "#tile-grid ul[aria-label='Files']";
    private const string Layouts = "#tile-grid ul[aria-label='Layout']";
    private const string Result = "#tile-grid-result";

    private static ILocator Tile(IPage page, string list, int index) => page.Locator($"{list} > .fl-tile-grid__tile").Nth(index);

    private static async Task PressCentreAsync(IPage page, ILocator target)
    {
        await target.ScrollIntoViewIfNeededAsync();
        LocatorBoundingBoxResult box = await target.BoundingBoxAsync() ?? throw new InvalidOperationException($"No box for {target}.");
        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
    }

    // A press on the border, at the middle of its left or of its bottom edge, at whole pixels inside the border.
    private static async Task PressBorderAsync(IPage page, ILocator tile, bool left)
    {
        await tile.ScrollIntoViewIfNeededAsync();
        LocatorBoundingBoxResult box = await tile.BoundingBoxAsync() ?? throw new InvalidOperationException($"No box for {tile}.");
        (float x, float y) = left
            ? (MathF.Ceiling(box.X), box.Y + box.Height / 2)
            : (box.X + box.Width / 2, MathF.Floor(box.Y + box.Height - 0.01f));
        await page.Mouse.ClickAsync(x, y);
    }

    [Theory]
    [ModeData]
    public async Task ThePictureActsAsTheTileWhileTheCheckStaysItsOwnTarget(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        string address = page.Url;

        // The check lies over the action, which covers the tile: a press on it ticks the box and opens nothing.
        ILocator forest = Tile(page, Files, 1).Locator(".fl-tile-grid__check input");
        await Expect(forest).Not.ToBeCheckedAsync();
        await forest.ScrollIntoViewIfNeededAsync();
        Assert.True(await forest.EvaluateAsync<bool>("""
            el => { const r = el.getBoundingClientRect(); return document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2) === el && r.width >= 24 && r.height >= 24; }
            """));
        await PressCentreAsync(page, forest);
        await Expect(forest).ToBeCheckedAsync();
        Assert.Equal(address, page.Url);

        // A tile that chooses: a press on its picture checks its radio.
        ILocator grid = page.Locator("#tile-grid-layout-grid");
        await PressCentreAsync(page, Tile(page, Layouts, 1).Locator(".fl-tile-grid__media"));
        await Expect(grid).ToBeCheckedAsync();
        await Expect(page.Locator("#tile-grid-layout-sidebar")).Not.ToBeCheckedAsync();
        Assert.Equal(address, page.Url);

        // A tile that opens: a press on its picture is a press on its button, which sends the form.
        await PressCentreAsync(page, Tile(page, Files, 0).Locator(".fl-tile-grid__media"));
        await Expect(page.Locator(Result)).ToHaveTextAsync(
            "Opened: harbour-at-dawn.jpg. Chosen: harbour-at-dawn.jpg, forest-path.jpg, city-at-night.png. Layout: Grid.");
        await Expect(page.Locator("#tile-grid-layout-grid")).ToBeCheckedAsync();
        await Expect(Tile(page, Files, 1).Locator(".fl-tile-grid__check input")).ToBeCheckedAsync();
    }

    [Theory]
    [ModeData]
    public async Task TheRadioOfATileThatChoosesAndTheBorderOfATileAreHitWhereTheyArePainted(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        string address = page.Url;

        // The radio lies over the label, which covers the tile: a press on it chooses the tile.
        ILocator article = page.Locator("#tile-grid-layout-article");
        await article.ScrollIntoViewIfNeededAsync();
        Assert.True(await article.EvaluateAsync<bool>("""
            el => { const r = el.getBoundingClientRect(); return document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2) === el; }
            """));
        await PressCentreAsync(page, article);
        await Expect(article).ToBeCheckedAsync();
        Assert.Equal(address, page.Url);

        // The border of a tile is the action's too, on its left, its right and its bottom edge.
        const string edges = """
            tile => {
              const r = tile.getBoundingClientRect(), action = tile.querySelector('.fl-tile-grid__action');
              const points = [[r.left + 0.5, r.top + r.height / 2], [r.right - 0.5, r.top + r.height / 2], [r.left + r.width / 2, r.bottom - 0.5]];
              return points.filter(([x, y]) => document.elementFromPoint(x, y) !== action).map(([x, y]) => `${x}, ${y}`);
            }
            """;
        foreach ((string list, int index) in new[] { (Layouts, 1), (Files, 0) })
        {
            ILocator tile = Tile(page, list, index);
            await tile.ScrollIntoViewIfNeededAsync();
            string[] missed = await tile.EvaluateAsync<string[]>(edges);
            Assert.True(missed.Length == 0, $"{list}, tile {index}: the action is not hit at {string.Join("; ", missed)}.");
        }

        await PressBorderAsync(page, Tile(page, Layouts, 1), left: true);
        await Expect(page.Locator("#tile-grid-layout-grid")).ToBeCheckedAsync();
        Assert.Equal(address, page.Url);

        await PressBorderAsync(page, Tile(page, Files, 0), left: false);
        await Expect(page.Locator(Result)).ToHaveTextAsync("Opened: harbour-at-dawn.jpg. Chosen: harbour-at-dawn.jpg, city-at-night.png. Layout: Grid.");
    }

    [Theory]
    [ModeData]
    public async Task TabReachesTheCheckThenTheActionAndRingsTheTile(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await page.Locator("#timeline a").Last.FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Select harbour-at-dawn.jpg");
        // The ring of the action is drawn around the tile, outside its border.
        await keys.TabToAndAssertPaintChangeAsync("#tile-grid-open-harbour", -4, Tile(page, Files, 0));
        await keys.AssertFocusNameAsync("harbour-at-dawn.jpg");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Select forest-path.jpg");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tile-grid-open-forest");

        // The radios of one group are one stop, and the arrow keys move the choice; no key moves between tiles.
        await page.Locator("#tile-grid-open-prices").FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tile-grid-layout-sidebar");
        await keys.PressAsync("ArrowRight");
        await keys.AssertFocusAsync("#tile-grid-layout-grid");
        await Expect(page.Locator("#tile-grid-layout-grid")).ToBeCheckedAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#tile-grid-send");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheChoiceIsSentWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}?dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);

        await page.Locator("label[for='tile-grid-layout-article']").ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select forest-path.jpg" }).CheckAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Select city-at-night.png" }).UncheckAsync();
        Task<IRequest> submission = page.WaitForRequestAsync(request => request.IsNavigationRequest && request.Url.Contains("layout=", StringComparison.Ordinal));
        await page.Locator("#tile-grid-send").ClickAsync();
        var query = HttpUtility.ParseQueryString(new Uri((await submission).Url).Query);
        Assert.Equal("article", query["layout"]);
        Assert.Equal("harbour-at-dawn.jpg,forest-path.jpg", query["file"]);
        Assert.Null(query["open"]);
        await Expect(page.Locator(Result)).ToHaveTextAsync("Chosen: harbour-at-dawn.jpg, forest-path.jpg. Layout: Article.");

        await page.Locator("#tile-grid-open-report").ClickAsync();
        await Expect(page.Locator(Result)).ToHaveTextAsync("Opened: annual-report-2026-final.pdf. Chosen: harbour-at-dawn.jpg, forest-path.jpg. Layout: Article.");
        await Expect(page.Locator("#tile-grid-layout-article")).ToBeCheckedAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task At320TheGridIsOneColumnAndThePageDoesNotScrollSideways(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = density, Width = 320 });
            IPage page = sample.Page;
            string[] columns = await page.Locator("#tile-grid ul.fl-tile-grid:not([inert])").EvaluateAllAsync<string[]>("""
                lists => lists.flatMap(list => {
                  const width = list.getBoundingClientRect().width;
                  const tiles = [...list.children].map(tile => tile.getBoundingClientRect());
                  return tiles.every(tile => Math.abs(tile.left - tiles[0].left) < 0.5 && Math.abs(tile.width - width) < 0.5)
                    ? [] : [`${list.getAttribute('aria-label')}: ${tiles.map(tile => `${tile.left}+${tile.width}`).join(', ')} in ${width}`];
                })
                """);
            Assert.True(columns.Length == 0, $"{density}: {string.Join("; ", columns)}");
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
        }
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task InForcedColorsAChosenTileHasAnotherBorder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));

        foreach ((string list, int chosen, int other) in new[] { (Files, 0, 1), (Layouts, 0, 1) })
        {
            await Expect(Tile(page, list, chosen).Locator("input")).ToBeCheckedAsync();
            await Expect(Tile(page, list, other).Locator("input")).Not.ToBeCheckedAsync();
            string chosenBorder = await Tile(page, list, chosen).EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor");
            string otherBorder = await Tile(page, list, other).EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor");
            Assert.NotEqual(otherBorder, chosenBorder);
        }
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task RightToLeftPutsTheCheckInTheOtherCorner(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Direction = direction });
            ILocator tile = Tile(sample.Page, Files, 0);
            float[] edges = await tile.EvaluateAsync<float[]>("""
                tile => {
                  const t = tile.getBoundingClientRect(), c = tile.querySelector('.fl-tile-grid__check').getBoundingClientRect();
                  return [c.left - t.left, t.right - c.right, c.top - t.top];
                }
                """);
            (float start, float end) = direction == "ltr" ? (edges[0], edges[1]) : (edges[1], edges[0]);
            Assert.True(start > 0 && start < 24 && end > start && edges[2] > 0 && edges[2] < 24,
                $"{direction}: the check is {edges[0]} px from the left, {edges[1]} px from the right and {edges[2]} px from the top of its tile.");
        }
    }
}
