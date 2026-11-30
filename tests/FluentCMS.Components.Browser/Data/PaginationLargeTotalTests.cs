using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// #158: totals, pages and destinations past Int32.MaxValue, and where a page's rows fall.
public sealed class PaginationLargeTotalTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task ALargeNonFinalPageShowsAndAnnouncesItsPositionAndItsLinksKeepTheFilter(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions { Theme = "dark" });
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Audit event pages" });
        ILocator table = page.GetByRole(AriaRole.Table, new() { Name = "Audit events, warning" });

        await AssertPositionAsync(pager, table, "2,147,483,641", "2,147,483,650", "3,000,000,000");
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 214,748,365");
        await Expect(pager.GetByRole(AriaRole.Link, new() { Name = "Page 300,000,000" })).ToBeVisibleAsync();

        await pager.GetByRole(AriaRole.Link, new() { Name = "Next page" }).PressAsync("Enter");
        await AssertPositionAsync(pager, table, "2,147,483,651", "2,147,483,660", "3,000,000,000");
        foreach (string part in new[] { "level=warning", "events-page=214748366", "theme=dark" })
        {
            Assert.Contains(part, page.Url, StringComparison.Ordinal);
        }
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 214,748,366");
        await Expect(pager.GetByRole(AriaRole.Link, new() { Name = "Previous page" }))
            .ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("level=warning&events-page=214748365#pagination-large$"));
    }

    [Theory]
    [ModeData]
    public async Task OneAboveInt32MaxValueReachesItsLastPageAndAStalePageClamps(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?level=error&events-page=999999999999");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Audit event pages" });
        ILocator table = page.GetByRole(AriaRole.Table, new() { Name = "Audit events, error" });

        await AssertPositionAsync(pager, table, "2,147,483,641", "2,147,483,648", "2,147,483,648");
        await Expect(table.Locator("tbody tr")).ToHaveCountAsync(8);
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 214,748,365");
        await Expect(pager.Locator("a[rel=next]")).ToHaveCountAsync(0);
        await Expect(pager.Locator("span[role=link][aria-disabled=true]")).ToHaveAccessibleNameAsync("Next page");

        await pager.GetByRole(AriaRole.Link, new() { Name = "Previous page" }).PressAsync("Enter");
        await AssertPositionAsync(pager, table, "2,147,483,631", "2,147,483,640", "2,147,483,648");
        Assert.Contains("level=error", page.Url, StringComparison.Ordinal);
        Assert.Contains("events-page=214748364", page.Url, StringComparison.Ordinal);
    }

    private static async Task AssertPositionAsync(ILocator pager, ILocator table, string first, string last, string total)
    {
        string range = $"{first} to {last} of {total}";
        ILocator text = pager.Locator(".fl-pagination__range");
        await Expect(text).ToHaveTextAsync(range);
        await Expect(text).ToBeVisibleAsync();
        await Expect(text).ToHaveAttributeAsync("aria-live", "polite");
        await Expect(pager).ToMatchAriaSnapshotAsync($"""
            - navigation "Audit event pages":
              - paragraph: {range}
            """);
        await Expect(table.GetByRole(AriaRole.Rowheader).First).ToHaveTextAsync(first);
        await Expect(table.GetByRole(AriaRole.Rowheader).Last).ToHaveTextAsync(last);
    }
}
