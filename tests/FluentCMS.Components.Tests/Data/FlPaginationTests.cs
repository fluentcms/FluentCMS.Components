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
            .Add(c => c.Href, Destination).AddUnmatched("id", "reviews"));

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
            .Add(c => c.Href, page => { called++; return Destination(page); }));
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
    public void RangeAndWindowDoNotOverflowAtIntegerLimits()
    {
        _context.Services.AddSingleton<IFlTextProvider, FrenchText>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, int.MaxValue).Add(c => c.Page, int.MaxValue)
            .Add(c => c.PageSize, 1_073_741_824).Add(c => c.Href, Destination));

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
        var pages = new List<int>();
        var sizes = new List<int>();
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.PageSize, 25)
            .Add(c => c.PageChanged, pages.Add).Add(c => c.PageSizeChanged, sizes.Add).Add(c => c.PageSizes, [10, 50]));
        await cut.Find("button[aria-label='Next page']").ClickAsync(new MouseEventArgs());
        await cut.Find("select").ChangeAsync("50");
        Assert.Equal([2], pages);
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
        var cut = _context.Render<FlPagination>(p => p.Add(c => c.TotalItems, 128).Add(c => c.Href, Destination)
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
            p.Add(c => c.TotalItems, total).Add(c => c.PageSize, size).Add(c => c.Href, Destination);
            if (both) p.Add(c => c.PageChanged, _ => { });
        }));
    }

    private static string Destination(int page) => FormattableString.Invariant($"?page={page}#reviews");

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
