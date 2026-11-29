using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlTableTests : IDisposable
{
    private readonly BunitContext _context = new();
    private static readonly Row[] Rows = [new("item-2", "Beta", 22), new("item-1", "Alpha", 11)];
    private static readonly FlColumn<Row>[] Columns =
    [
        new("title", "Title", row => b => b.AddContent(0, row.Title)) { RowHeader = true, Sortable = true },
        new("score", "Score", row => b => b.AddContent(0, row.Score)) { Numeric = true, Sortable = true },
    ];

    [Fact]
    public void RendersNativeCellsAndOnlyOnePrimarySortWithLocalisedDescriptions()
    {
        _context.Services.AddSingleton<IFlTextProvider, TableTexts>();
        var cut = _context.Render<FlTable<Row>>(p => Core(p)
            .Add(c => c.SelectedIds, ["item-2"]).Add(c => c.Sort, [new("title"), new("score", true)]));

        Assert.Equal("Work items", cut.Find("[role=region]").GetAttribute("aria-label"));
        Assert.Equal("Work items", cut.Find("caption").TextContent);
        Assert.Empty(cut.FindAll("[role=grid], [aria-selected], tbody [tabindex]"));
        Assert.Equal("ascending", Assert.Single(cut.FindAll("[aria-sort]")).GetAttribute("aria-sort"));
        Assert.Contains("Clé 2, décroissant", cut.Find("thead .fl-table__num").TextContent, StringComparison.Ordinal);
        Assert.Equal("Beta", cut.Find("tbody tr:first-child th[scope=row]").TextContent);
        Assert.Equal("22", cut.Find("tbody tr:first-child td.fl-table__num").TextContent);
        Assert.Equal("Choisir Beta", cut.Find("input[name=items][value=item-2]").GetAttribute("aria-label"));
        Assert.True(cut.Find("input[name=items][value=item-2]").HasAttribute("checked"));
        Assert.False(cut.Find("thead input").HasAttribute("name"));
        Assert.True(cut.Find("thead .fl-checkbox").HasAttribute("hidden"));
        Assert.Equal("?sort=title:desc", cut.Find("thead th[aria-sort] a").GetAttribute("href"));
    }

    [Fact]
    public async Task ItProposesSortAndVisibleSelectionWithoutChangingCallerStateOrRows()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var sorts = new List<IReadOnlyList<FlSortKey>>();
        var selections = new List<IReadOnlyList<string>>();
        var cut = _context.Render<FlTable<Row>>(p => Core(p).Add(c => c.Sort, [new("score")])
            .Add(c => c.SortChanged, sorts.Add).Add(c => c.SelectedIds, ["other-page", "item-2"]).Add(c => c.SelectedIdsChanged, selections.Add));

        await cut.Find("thead th:not(.fl-table__num) a").ClickAsync(new MouseEventArgs { ShiftKey = true });
        Assert.Equal(["score", "title"], Assert.Single(sorts).Select(key => key.Key));
        Assert.Equal("score", Assert.Single(cut.Instance.Sort).Key);
        Assert.Equal(["item-2", "item-1"], cut.FindAll("tbody [data-fl-table-row]").Select(row => row.GetAttribute("data-fl-table-row")));

        await cut.Find("thead input").ChangeAsync(true);
        Assert.Equal(["item-1", "item-2", "other-page"], Assert.Single(selections).Order(StringComparer.Ordinal));
        await cut.Find("thead input").ChangeAsync(false);
        Assert.Equal(["other-page"], selections[1]);
        Assert.Equal(["other-page", "item-2"], cut.Instance.SelectedIds);
    }

    [Fact]
    public void BusyAndEmptyBodiesKeepHeadersAndSpanTheCorrectColumns()
    {
        var cut = _context.Render<FlTable<Row>>(p => Core(p, rows: []).Add(c => c.Loading, true));
        Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy"));
        Assert.Equal("Loading", cut.Find("[role=status]").TextContent);
        Assert.Equal(3, cut.FindAll("tbody[aria-hidden=true] tr").Count);
        Assert.True(cut.Find("thead input").HasAttribute("disabled"));
        cut.Render(p => p.Add(c => c.Loading, false).Add(c => c.EmptyContent, "No matching items"));
        Assert.Equal("3", cut.Find("td.fl-table__empty").GetAttribute("colspan"));
        Assert.Equal("No matching items", cut.Find("td.fl-table__empty").TextContent.Trim());
        Assert.False(cut.Find("table").HasAttribute("aria-busy"));
    }

    [Fact]
    public void RejectsDuplicateRowIdentityAndMissingSortDestinations()
    {
        Assert.Contains("RowId", Assert.Throws<InvalidOperationException>(() => _context.Render<FlTable<Row>>(p => Core(p, [Rows[0], Rows[0]]))).Message, StringComparison.Ordinal);
        using var alternate = new BunitContext();
        Assert.Contains("SortHref", Assert.Throws<InvalidOperationException>(() => alternate.Render<FlTable<Row>>(p => Core(p, sortLinks: false)
            .Add(c => c.SortChanged, _ => { }))).Message, StringComparison.Ordinal);
    }

    private static ComponentParameterCollectionBuilder<FlTable<Row>> Core(ComponentParameterCollectionBuilder<FlTable<Row>> p,
        IReadOnlyList<Row>? rows = null, bool sortLinks = true)
    {
        p.Add(c => c.Label, "Work items").Add(c => c.Rows, rows ?? Rows).Add(c => c.Columns, Columns)
            .Add(c => c.RowId, row => row.Id).Add(c => c.RowLabel, row => row.Title).Add(c => c.SelectionName, "items");
        if (sortLinks)
        {
            p.Add(c => c.SortHref, sort => "?sort=" + string.Join(',', sort.Select(key => key.Key + (key.Descending ? ":desc" : ":asc"))));
        }
        return p;
    }

    private sealed record Row(string Id, string Title, int Score);

    private sealed class TableTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.TableSelectRow => "Choisir {0}",
            FlText.TableSortDescending => "Clé {0}, décroissant",
            _ => null,
        };
    }

    public void Dispose() => _context.Dispose();
}
