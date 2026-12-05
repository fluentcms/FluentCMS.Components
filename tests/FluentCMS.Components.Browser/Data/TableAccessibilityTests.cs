using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TableAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "table");

    [Theory]
    [ModeData]
    public async Task FailedReadAndTheRowsAfterTryAgainPassAxe(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions { Theme = "dark" });
        IPage page = sample.Page;
        ILocator table = page.Locator("#table-failed-reviews");
        await Expect(table.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await Accessibility.AssertNoViolationsAsync(page);
        await table.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await Expect(table.Locator("tbody tr[data-fl-table-row]")).ToHaveCountAsync(3);
        await Expect(page.Locator("#table-failed-title")).ToBeFocusedAsync();
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task LongHeaderAndNumericColumnReflowWithinNamedRegion(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Theme = "dark", Direction = "rtl",
            });
            IPage page = sample.Page;
            ILocator region = page.GetByRole(AriaRole.Region, new() { Name = "Reviews", Exact = true });
            ILocator table = region.GetByRole(AriaRole.Table, new() { Name = "Reviews", Exact = true });
            await Expect(table.GetByRole(AriaRole.Columnheader, new() { Name = "État de validation et de conformité" })).ToBeVisibleAsync();
            await Expect(table.Locator("tbody .fl-table__num").First).ToHaveCSSAsync("text-align", "end");
            Assert.True(await region.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth && getComputedStyle(el).overflowX === 'auto'"));
            await Expect(table.Locator("thead input")).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task FailedReadStaysInsideARegionNarrowerThanTheTable(string direction)
    {
        await using GalleryPage sample = await gallery.OpenAsync(RenderMode.Static, "table", new GalleryOptions
        {
            Width = 320, Height = 640, Direction = direction,
        });
        IPage page = sample.Page;
        ILocator region = page.GetByRole(AriaRole.Region, new() { Name = "Archived reviews", Exact = true });
        await region.ScrollIntoViewIfNeededAsync();
        Assert.True(await region.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"));
        await AssertInsideAtBothEndsAsync(region, FailedParts, 3);

        // The alert is the host's element: one with padding and no class, or with a direction of its own, stays inside too.
        string other = direction == "rtl" ? "ltr" : "rtl";
        await region.EvaluateAsync("(el, dir) => { const alert = el.querySelector('[role=alert]'); alert.dir = dir; alert.style.paddingInline = '24px'; }", other);
        await AssertInsideAtBothEndsAsync(region, FailedParts, 3);
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task AnEmptyTableInAFlushCardSpansTheCardAndItsTextStaysInView(string direction)
    {
        await using GalleryPage sample = await gallery.OpenAsync(RenderMode.Static, "table", new GalleryOptions
        {
            Width = 320, Height = 640, Direction = direction,
        });
        IPage page = sample.Page;
        ILocator region = page.GetByRole(AriaRole.Region, new() { Name = "No matching reviews", Exact = true });
        await region.ScrollIntoViewIfNeededAsync();
        Assert.True(await region.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"));
        Assert.True(await region.EvaluateAsync<bool>("""
            el => {
                const body = el.closest('.fl-card__body--flush').getBoundingClientRect();
                const box = el.getBoundingClientRect();
                return Math.abs(box.left - body.left) < 0.5 && Math.abs(box.width - body.width) < 0.5;
            }
            """), "The region does not span the body of the card.");
        await AssertInsideAtBothEndsAsync(region, ".fl-table__empty-text", 1);
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [InlineData(1280)]
    [InlineData(320)]
    public async Task ARegionInAFlexRowKeepsItsWidthAndTheTableItsOwn(int width)
    {
        await using GalleryPage sample = await gallery.OpenAsync(RenderMode.Static, "table", new GalleryOptions { Width = width, Height = 640 });
        IPage page = sample.Page;
        ILocator region = page.GetByRole(AriaRole.Region, new() { Name = "Archived reviews", Exact = true });
        const string widths = "el => [el.getBoundingClientRect().width, el.querySelector('table').getBoundingClientRect().width, el.parentElement.getBoundingClientRect().width]";
        double[] before = await region.EvaluateAsync<double[]>(widths);
        await region.EvaluateAsync("el => { const row = document.createElement('div'); row.style.display = 'flex'; el.before(row); row.append(el); }");
        double[] after = await region.EvaluateAsync<double[]>(widths);

        Assert.Equal(after[2], after[0], 0.5);
        Assert.Equal(before[0], after[0], 0.5);
        Assert.Equal(before[1], after[1], 0.5);
        await AssertInsideAtBothEndsAsync(region, FailedParts, 3);
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task SelectionActionIsStillWithReducedMotionAndFocusVisibleInForcedColours(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        ILocator row = page.Locator("#table-reviews [data-fl-table-row='rv-42']");
        await row.ScrollIntoViewIfNeededAsync();
        KeyboardDriver keys = page.Keys();
        // Beside the table: each page added to the header of the gallery is one more stop on the way from the top.
        // The script makes the row a stop, and the walk from the top used to give it the time.
        await Expect(row).ToHaveAttributeAsync("tabindex", "0");
        await TabStart.BeforeAsync(page, "#table-reviews");
        await keys.TabToAsync("#table-reviews [data-fl-table-row='rv-42']");
        await Expect(row).ToHaveCSSAsync("outline-style", "solid");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Space");
            await Expect(row.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
            await Expect(row).ToBeFocusedAsync();
        });
        await Expect(page.Locator("#table-loading")).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(page.Locator("#table-loading tbody")).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(page.Locator("#table-empty .fl-table__empty")).ToHaveTextAsync("No reviews match this filter. Clear the filter to see all reviews.");
    }

    private const string FailedParts = "[role=alert], [role=alert] .fl-empty-state__title, [role=alert] button";

    // Each part has a box inside the region with the table scrolled to its start and to its end.
    private static async Task AssertInsideAtBothEndsAsync(ILocator region, string parts, int count)
    {
        foreach (bool end in new[] { false, true })
        {
            await region.EvaluateAsync("(el, end) => { el.scrollLeft = end ? (getComputedStyle(el).direction === 'rtl' ? -1 : 1) * (el.scrollWidth - el.clientWidth) : 0; }", end);
            string[] places = await region.EvaluateAsync<string[]>("""
                (el, selector) => {
                    const box = el.getBoundingClientRect();
                    return [...el.querySelectorAll(selector)].map(part => {
                        const rect = part.getBoundingClientRect();
                        return rect.width > 0 && rect.left >= box.left - 0.5 && rect.right <= box.right + 0.5
                            ? '' : `${part.className || part.tagName} at ${rect.left} to ${rect.right}, the region ${box.left} to ${box.right}`;
                    });
                }
                """, parts);
            Assert.Equal(count, places.Length);
            Assert.All(places, place => Assert.True(place.Length == 0, $"Scrolled to the {(end ? "end" : "start")}: {place}."));
        }
    }
}
