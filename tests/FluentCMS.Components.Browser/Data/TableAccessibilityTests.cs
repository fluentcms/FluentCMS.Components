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
        const string inside = """
            el => {
                const box = el.getBoundingClientRect();
                return [...el.querySelectorAll('[role=alert], [role=alert] .fl-empty-state__title, [role=alert] button')].every(part => {
                    const rect = part.getBoundingClientRect();
                    return rect.width > 0 && rect.left >= box.left - 0.5 && rect.right <= box.right + 0.5;
                });
            }
            """;
        Assert.True(await region.EvaluateAsync<bool>(inside));
        // The message stays while the header is scrolled sideways.
        await region.EvaluateAsync("el => { el.scrollLeft = (getComputedStyle(el).direction === 'rtl' ? -1 : 1) * (el.scrollWidth - el.clientWidth); }");
        Assert.True(await region.EvaluateAsync<bool>(inside));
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
}
