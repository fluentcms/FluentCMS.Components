using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlPaginationTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Theory]
    [InlineData(-7, "1,2,3,4,5,…,13", "1", false, true)]
    [InlineData(7, "1,…,6,7,8,…,13", "7", true, true)]
    [InlineData(int.MaxValue, "1,…,9,10,11,12,13", "13", true, false)]
    public void StalePagesClampAndWindowRemainsSevenPlaces(int page, string window, string current, bool prev, bool next)
    {
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.Page, page)
            .Add(c => c.PageHref, Destination).AddUnmatched("id", "reviews"));

        Assert.Equal("Pagination", cut.Find("nav#reviews").GetAttribute("aria-label"));
        Assert.Equal(window, string.Join(',', cut.FindAll(".fl-pagination__page, .fl-pagination__gap").Select(el => el.TextContent.Trim())));
        Assert.Equal(current, Assert.Single(cut.FindAll("[aria-current=page]")).TextContent.Trim());
        Assert.Equal(prev, cut.FindAll("a[rel=prev][href]").Count == 1);
        Assert.Equal(next, cut.FindAll("a[rel=next][href]").Count == 1);
        Assert.Equal(2 - (prev ? 1 : 0) - (next ? 1 : 0), cut.FindAll("span[role=link][aria-disabled=true]:not([href])").Count);
        Assert.All(cut.FindAll(".fl-pagination__gap"), gap =>
        {
            Assert.Empty(gap.Children);
            Assert.Equal("true", gap.GetAttribute("aria-hidden"));
        });
        Assert.Equal(Destination(int.Parse(current, CultureInfo.InvariantCulture)), cut.Find("a[aria-current]").GetAttribute("href"));
    }

    [Fact]
    public void ZeroAndOneAreNotOutOfRangeActionsAndOptionalPartsCanBeHidden()
    {
        int called = 0;
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.Page, int.MaxValue)
            .Add(c => c.PageHref, page => { called++; return Destination(page); }));
        Assert.Empty(cut.FindAll("[aria-current], a[href]"));
        Assert.Equal(0, called);
        Assert.Equal("No items", cut.Find(".fl-pagination__range").TextContent);

        cut.Render(p => p.Add(c => c.TotalItems, 5));
        Assert.Equal("1", cut.Find("[aria-current=page]").TextContent);
        Assert.Equal(2, cut.FindAll("[aria-disabled=true]:not([href])").Count);
        Assert.Equal("1 to 5 of 5", cut.Find(".fl-pagination__range").TextContent);

        cut.Render(p => p.Add(c => c.ShowPages, false).Add(c => c.ShowRange, false));
        Assert.Empty(cut.FindAll(".fl-pagination__range, .fl-pagination__page, select"));
    }

    [Fact]
    public void ThePageCountGoesBesideTheRangeOrAloneInTheSameLiveRegion()
    {
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.Page, 2)
            .Add(c => c.PageHref, Destination).Add(c => c.ShowPageCount, true));

        var range = cut.Find("p.fl-pagination__range[aria-live=polite][aria-atomic=true]");
        Assert.Equal("11 to 20 of 128 Page 2 of 13", range.TextContent);
        Assert.Equal("Page 2 of 13", range.QuerySelector(":scope > span + span.fl-pagination__page-of")!.TextContent);

        cut.Render(p => p.Add(c => c.ShowRange, false));
        Assert.Equal("<span class=\"fl-pagination__page-of\">Page 2 of 13</span>", cut.Find(".fl-pagination__range").InnerHtml);

        cut.Render(p => p.Add(c => c.TotalItems, 0));
        Assert.Equal("", cut.Find(".fl-pagination__range").TextContent);
    }

    [Fact]
    public void WithoutThePageCountTheRangeIsUnchanged()
    {
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.PageHref, Destination));
        Assert.Equal("1 to 10 of 128", cut.Find(".fl-pagination__range").InnerHtml);
        Assert.Empty(cut.FindAll(".fl-pagination__page-of"));
    }

    [Fact]
    public void RangeAndWindowDoNotOverflowAtIntegerLimits()
    {
        _context.Services.AddSingleton<IFlTextProvider, FrenchText>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, int.MaxValue).Add(c => c.Page, int.MaxValue)
            .Add(c => c.PageSize, 1_073_741_824).Add(c => c.PageHref, Destination));

        Assert.Equal("1073741825–2147483647 sur 2147483647", cut.Find(".fl-pagination__range").TextContent);
        Assert.Equal(Destination(2), cut.Find("a[aria-current]").GetAttribute("href"));

        cut.Render(p => p.Add(c => c.PageSize, 1));
        Assert.Equal(Destination(int.MaxValue), cut.Find("a[aria-current]").GetAttribute("href"));
        Assert.Equal("2147483647–2147483647 sur 2147483647", cut.Find(".fl-pagination__range").TextContent);
        Assert.Equal(7, cut.FindAll(".fl-pagination__page, .fl-pagination__gap").Count);
        Assert.Empty(cut.FindAll("a[rel=next]"));
    }

    [Fact]
    public async Task ControlledRequestsDoNotWriteParametersAndKeepANewlyCurrentButtonFocusable()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var pages = new List<long>();
        var sizes = new List<int>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.PageSize, 25)
            .Add(c => c.PageChanged, pages.Add).Add(c => c.PageSizeChanged, sizes.Add).Add(c => c.PageSizes, [10, 50]));
        await cut.Find("button[aria-label='Next page']").ClickAsync(new MouseEventArgs());
        await cut.Find("select").ChangeAsync("50");
        Assert.Equal([2L], pages);
        Assert.Equal([50], sizes);
        Assert.Equal(1, cut.Instance.Page);
        Assert.Equal(25, cut.Instance.PageSize);
        Assert.Equal("25", cut.Find("option[selected]").GetAttribute("value"));
        cut.Render(p => p.Add(c => c.Page, 2));
        Assert.Equal("true", cut.Find("button[aria-current]").GetAttribute("aria-disabled"));
        Assert.False(cut.Find("button[aria-current]").HasAttribute("disabled"));
    }

    [Fact]
    public void LocalizesRangeSizeAndNamesWithoutChangingNativeValues()
    {
        _context.Services.AddSingleton<IFlTextProvider, FrenchText>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.PageHref, Destination)
            .Add(c => c.Page, 2).Add(c => c.PageSize, 25).Add(c => c.PageSizes, [10, 25, 50])
            .Add(c => c.PageSizeForm, "settings").Add(c => c.PageSizeName, "per-page")
            .AddUnmatched("aria-label", "wrong").AddUnmatched("class", "host"));

        Assert.Equal("Pages des avis", cut.Find("nav.fl-pagination.host").GetAttribute("aria-label"));
        Assert.Equal("26–50 sur 128", cut.Find("[aria-live=polite]").TextContent);
        Assert.Equal("Suivante", cut.Find("a[rel=next]").GetAttribute("aria-label"));
        Assert.Equal("?page=3#reviews", cut.Find("a[rel=next]").GetAttribute("href"));
        Assert.Contains("Lignes par page", cut.Find("label").TextContent, StringComparison.Ordinal);
        Assert.Equal("settings", cut.Find("select[name=per-page]").GetAttribute("form"));
        Assert.Equal("25", cut.Find("option[selected]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("form, button[type=submit]"));
    }

    [Theory]
    [InlineData(0, 10, true)]
    [InlineData(10, -1, false)]
    [InlineData(-1, 10, false)]
    public void RejectsConflictingPathsAndInvalidNumericConfiguration(int total, int size, bool both)
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlPagination>(p =>
        {
            p.Add(c => c.TotalItems, total).Add(c => c.PageSize, size).Add(c => c.PageHref, Destination);
            if (both) p.Add(c => c.PageChanged, _ => { });
        }));
    }

    // Page, size, total, then the expected window, range, current destination and the previous and next destinations.
    [Theory]
    [InlineData(1, 10, 1L, "1", "1 to 1 of 1", 1L, null, null)]
    [InlineData(1, 10, 10L, "1", "1 to 10 of 10", 1L, null, null)]
    [InlineData(3, 10, 25L, "1,2,3", "21 to 25 of 25", 3L, 2L, null)]
    [InlineData(99, 10, 25L, "1,2,3", "21 to 25 of 25", 3L, 2L, null)]
    [InlineData(214_748_365L, 10, 2_147_483_646L, "1,…,214,748,361,214,748,362,214,748,363,214,748,364,214,748,365",
        "2,147,483,641 to 2,147,483,646 of 2,147,483,646", 214_748_365L, 214_748_364L, null)]
    [InlineData(2_147_483_647L, 1, 2_147_483_648L, "1,…,2,147,483,644,2,147,483,645,2,147,483,646,2,147,483,647,2,147,483,648",
        "2,147,483,647 to 2,147,483,647 of 2,147,483,648", 2_147_483_647L, 2_147_483_646L, 2_147_483_648L)]
    [InlineData(2_147_483_648L, 1, 2_147_483_648L, "1,…,2,147,483,644,2,147,483,645,2,147,483,646,2,147,483,647,2,147,483,648",
        "2,147,483,648 to 2,147,483,648 of 2,147,483,648", 2_147_483_648L, 2_147_483_647L, null)]
    [InlineData(214_748_365L, 10, 3_000_000_000L, "1,…,214,748,364,214,748,365,214,748,366,…,300,000,000",
        "2,147,483,641 to 2,147,483,650 of 3,000,000,000", 214_748_365L, 214_748_364L, 214_748_366L)]
    [InlineData(long.MaxValue, 1, long.MaxValue, "1,…,9,223,372,036,854,775,803,9,223,372,036,854,775,804,9,223,372,036,854,775,805,9,223,372,036,854,775,806,9,223,372,036,854,775,807",
        "9,223,372,036,854,775,807 to 9,223,372,036,854,775,807 of 9,223,372,036,854,775,807", long.MaxValue, long.MaxValue - 1, null)]
    [InlineData(long.MaxValue, int.MaxValue, long.MaxValue, "1,…,4,294,967,295,4,294,967,296,4,294,967,297,4,294,967,298,4,294,967,299",
        "9,223,372,036,854,775,807 to 9,223,372,036,854,775,807 of 9,223,372,036,854,775,807", 4_294_967_299L, 4_294_967_298L, null)]
    public void SixtyFourBitTotalsNeitherOverflowNorWrap(long page, int size, long total, string window, string range, long current, long? previous, long? next)
    {
        using var culture = new CultureScope("en-US");
        var requested = new List<long>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.Page, page).Add(c => c.PageSize, size).Add(c => c.TotalItems, total)
            .Add(c => c.PageHref, number => { requested.Add(number); return Filtered(number); }));

        Assert.Equal(window, string.Join(',', cut.FindAll(".fl-pagination__page, .fl-pagination__gap").Select(el => el.TextContent.Trim())));
        Assert.Equal(range, cut.Find(".fl-pagination__range").TextContent);
        Assert.Equal("polite", cut.Find(".fl-pagination__range").GetAttribute("aria-live"));
        Assert.Equal(Filtered(current), cut.Find("a[aria-current=page]").GetAttribute("href"));
        Assert.Equal("Page " + current.ToString("N0", CultureInfo.InvariantCulture), cut.Find("a[aria-current=page]").GetAttribute("aria-label"));
        Assert.Equal(previous is long before ? Filtered(before) : null, cut.FindAll("a[rel=prev]").SingleOrDefault()?.GetAttribute("href"));
        Assert.Equal(next is long after ? Filtered(after) : null, cut.FindAll("a[rel=next]").SingleOrDefault()?.GetAttribute("href"));
        Assert.All(requested, number => Assert.InRange(number, 1, (total - 1) / size + 1));
        // Seven places and two steps at most, whatever the total: nothing is made per page or per row.
        Assert.InRange(requested.Count, 1, 9);
    }

    [Fact]
    public async Task InPlaceRequestsCarryPagesPastInt32MaxValue()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var pages = new List<long>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 3_000_000_000L).Add(c => c.PageSize, 1)
            .Add(c => c.Page, int.MaxValue).Add(c => c.PageChanged, pages.Add));

        await cut.Find("button[aria-label='Next page']").ClickAsync(new MouseEventArgs());
        await cut.Find("button[aria-label='Page 3,000,000,000']").ClickAsync(new MouseEventArgs());
        await cut.Find("button[aria-label='Previous page']").ClickAsync(new MouseEventArgs());
        Assert.Equal([2_147_483_648L, 3_000_000_000L, 2_147_483_646L], pages);
        Assert.Equal(int.MaxValue, cut.Instance.Page);
    }

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    public void ANegativeTotalIsRejectedNotClamped(long total)
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, total).Add(c => c.PageHref, Destination)));
    }

    private static string Destination(long page) => FormattableString.Invariant($"?page={page}#reviews");

    private static string Filtered(long page) => FormattableString.Invariant($"?level=warning&page={page}");

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo _current = CultureInfo.CurrentCulture;
        private readonly CultureInfo _ui = CultureInfo.CurrentUICulture;

        public CultureScope(string name)
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _current;
            CultureInfo.CurrentUICulture = _ui;
        }
    }

    private sealed class FrenchText : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.PaginationNavigation => "Pages des avis",
            FlText.PaginationNext => "Suivante",
            FlText.PaginationPageSize => "Lignes par page",
            FlText.PaginationRange => "{0}–{1} sur {2}",
            _ => null,
        };
    }

    public void Dispose() => _context.Dispose();
}
