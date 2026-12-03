using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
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

    // A failed read is the host's EmptyContent (#206): it is drawn with no rows, and Loading wins over it.
    [Fact]
    public void LoadingWinsOverEmptyContentAndTheHeaderStaysActiveAroundIt()
    {
        RenderFragment failed = b =>
        {
            b.OpenElement(0, "div");
            b.AddAttribute(1, "role", "alert");
            b.AddContent(2, "Could not be loaded");
            b.CloseElement();
        };
        var cut = _context.Render<FlTable<Row>>(p => Core(p, rows: []).Add(c => c.EmptyContent, failed).Add(c => c.Loading, true));
        Assert.Empty(cut.FindAll("td.fl-table__empty, [role=alert]"));
        Assert.Equal(3, cut.FindAll("tbody[aria-hidden=true] tr").Count);
        Assert.Equal("Loading", cut.Find("[role=status]").TextContent);

        cut.Render(p => p.Add(c => c.Loading, false));
        Assert.Equal("Could not be loaded", cut.Find("td.fl-table__empty > [role=alert]").TextContent);
        Assert.Empty(cut.FindAll("[role=status], [aria-busy]"));
        Assert.Equal(2, cut.FindAll("thead th[scope=col] a.fl-table__sort[href]").Count);
        Assert.True(cut.Find("thead input").HasAttribute("disabled"));
    }

    [Fact]
    public void RejectsDuplicateRowIdentityAndMissingSortDestinations()
    {
        Assert.Contains("RowId", Assert.Throws<InvalidOperationException>(() => _context.Render<FlTable<Row>>(p => Core(p, [Rows[0], Rows[0]]))).Message, StringComparison.Ordinal);
        using var alternate = new BunitContext();
        Assert.Contains("SortHref", Assert.Throws<InvalidOperationException>(() => alternate.Render<FlTable<Row>>(p => Core(p, sortLinks: false)
            .Add(c => c.SortChanged, _ => { }))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownUnsortableAndRepeatedSortKeysAreIgnoredInTheHeadersAndInProposals()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        FlColumn<Row>[] columns = [.. Columns, new("id", "Id", row => b => b.AddContent(0, row.Id))];
        var sorts = new List<IReadOnlyList<FlSortKey>>();
        var cut = _context.Render<FlTable<Row>>(p => Core(p, columns: columns).Add(c => c.SortChanged, sorts.Add)
            .Add(c => c.Sort, [new("removed"), new("id"), new("score", true), new("score"), new("title")]));

        Assert.Equal("descending", cut.Find("thead .fl-table__num").GetAttribute("aria-sort"));
        Assert.Single(cut.FindAll("[aria-sort]"));
        Assert.Equal(["2", "1"], cut.FindAll("thead .fl-table__order").Select(order => order.TextContent));
        Assert.Equal("?sort=", cut.Find("thead .fl-table__num a").GetAttribute("href"));

        await cut.Find("thead th:not(.fl-table__num) a").ClickAsync(new MouseEventArgs { ShiftKey = true });
        Assert.Equal(["score:True", "title:True"], Assert.Single(sorts).Select(key => $"{key.Key}:{key.Descending}"));
    }

    [Fact]
    public async Task ASecondProposalStartsFromWhatTheCallerMadeOfTheFirst()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = _context.Render<SlowHost>();
        SlowHost host = cut.Instance;

        Task first = cut.Find("input[value=item-2]").ChangeAsync(true);
        Task second = cut.Find("input[value=item-1]").ChangeAsync(true);
        Task third = cut.Find("thead th:not(.fl-table__num) a").ClickAsync(new MouseEventArgs());
        Task fourth = cut.Find("thead th:not(.fl-table__num) a").ClickAsync(new MouseEventArgs());
        Assert.Equal(1, host.Started);
        host.Gate.SetResult();
        await Task.WhenAll(first, second, third, fourth);

        Assert.Equal(["item-1", "item-2"], host.Selection.Order(StringComparer.Ordinal));
        Assert.True(Assert.Single(host.Sort).Descending);
        Assert.Equal(4, host.Started);
    }

    [Fact]
    public void RowsAndSelectionAreReadAgainOnlyWhenTheCallerPassesOtherInstances()
    {
        int idsRead = 0;
        Func<Row, string> rowId = row =>
        {
            idsRead++;
            return row.Id;
        };
        string[] selection = ["item-2"];
        var cut = _context.Render<FlTable<Row>>(p => Core(p, rowId: rowId).Add(c => c.SelectedIds, selection));
        Assert.Equal(2, idsRead);

        cut.Render(p => p.Add(c => c.Flush, true).Add(c => c.Rows, Rows).Add(c => c.RowId, rowId).Add(c => c.SelectedIds, selection));
        Assert.Equal(2, idsRead);
        Assert.True(cut.Find("input[value=item-2]").HasAttribute("checked"));

        cut.Render(p => p.Add(c => c.Rows, [Rows[1]]).Add(c => c.SelectedIds, ["item-1"]));
        Assert.Equal(3, idsRead);
        Assert.Equal("item-1", Assert.Single(cut.FindAll("tbody [data-fl-table-row]")).GetAttribute("data-fl-table-row"));
        Assert.True(cut.Find("input[value=item-1]").HasAttribute("checked"));
    }

    [Fact]
    public void ASingleChoiceRadioCellHasNoSelectAllAndKeepsTheChosenIdAcrossAReorder()
    {
        string chosen = "item-1";
        FlColumn<Row>[] columns =
        [
            new("choose", "Choice", row => b =>
            {
                b.OpenElement(0, "span");
                b.AddAttribute(1, "class", "fl-radio");
                b.OpenElement(2, "input");
                b.AddAttribute(3, "class", "fl-radio__control");
                b.AddAttribute(4, "type", "radio");
                b.AddAttribute(5, "name", "chosen");
                b.AddAttribute(6, "value", row.Id);
                b.AddAttribute(7, "checked", chosen == row.Id);
                b.AddAttribute(8, "aria-label", "Choose " + row.Title);
                b.CloseElement();
                b.CloseElement();
            }),
            .. Columns,
        ];
        var cut = _context.Render<FlTable<Row>>(p => p.Add(c => c.Label, "Work items").Add(c => c.Rows, Rows)
            .Add(c => c.Columns, columns).Add(c => c.RowId, row => row.Id));

        Assert.Empty(cut.FindAll("input[type=checkbox], .fl-table__select, [data-fl-table-check], [data-fl-table-page]"));
        Assert.Equal(["item-2", "item-1"], cut.FindAll("tbody input[type=radio][name=chosen]").Select(radio => radio.GetAttribute("value")));
        Assert.Equal("Choose Alpha", Assert.Single(cut.FindAll("input[type=radio][checked]")).GetAttribute("aria-label"));

        cut.Render(p => p.Add(c => c.Rows, [Rows[1], Rows[0]]));
        Assert.Equal(["item-1", "item-2"], cut.FindAll("tbody [data-fl-table-row]").Select(row => row.GetAttribute("data-fl-table-row")));
        Assert.Equal("item-1", Assert.Single(cut.FindAll("input[type=radio][checked]")).GetAttribute("value"));
    }

    // The stylesheet cuts the element that holds the value, so the table renders the cell's fragment as it is: the
    // element stays the cell's own child, with the whole value for a screen reader and in its title.
    [Fact]
    public void ACutValueStaysTheCellsOwnElementWithItsWholeText()
    {
        const string Long = "https://example.com/news/2026/spring-release/whats-new-in-publishing-for-many-languages";
        Row[] rows = [new("item-1", Long, 1)];
        FlColumn<Row>[] columns =
        [
            new("title", "Title", row => b =>
            {
                b.OpenElement(0, "a");
                b.AddAttribute(1, "class", "fl-link fl-link--quiet fl-table__truncate");
                b.AddAttribute(2, "href", "items/" + row.Id);
                b.AddAttribute(3, "title", row.Title);
                b.AddContent(4, row.Title);
                b.CloseElement();
            }) { RowHeader = true },
            new("address", "Address", row => b =>
            {
                b.OpenElement(0, "span");
                b.AddAttribute(1, "class", "fl-table__truncate");
                b.AddAttribute(2, "title", row.Title);
                b.AddContent(3, row.Title);
                b.CloseElement();
            }),
        ];
        var cut = _context.Render<FlTable<Row>>(p => p.Add(c => c.Label, "Work items").Add(c => c.Rows, rows)
            .Add(c => c.Columns, columns).Add(c => c.RowId, row => row.Id));

        var values = cut.FindAll("tbody tr > :is(th, td) > .fl-table__truncate");
        Assert.Equal(["A", "SPAN"], values.Select(value => value.TagName));
        Assert.All(values, value =>
        {
            Assert.Equal(Long, value.TextContent);
            Assert.Equal(Long, value.GetAttribute("title"));
        });
        Assert.Equal(Long, cut.Find("tbody th[scope=row]").TextContent);
    }

    // A caller whose handlers finish later, as one that saves before it applies a change.
    private sealed class SlowHost : ComponentBase
    {
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<string> Selection { get; private set; } = [];
        public IReadOnlyList<FlSortKey> Sort { get; private set; } = [];
        public int Started { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlTable<Row>>(0);
            builder.AddComponentParameter(1, nameof(FlTable<Row>.Label), "Work items");
            builder.AddComponentParameter(2, nameof(FlTable<Row>.Rows), (IReadOnlyList<Row>)Rows);
            builder.AddComponentParameter(3, nameof(FlTable<Row>.Columns), (IReadOnlyList<FlColumn<Row>>)Columns);
            builder.AddComponentParameter(4, nameof(FlTable<Row>.RowId), (Func<Row, string>)(row => row.Id));
            builder.AddComponentParameter(5, nameof(FlTable<Row>.RowLabel), (Func<Row, string>)(row => row.Title));
            builder.AddComponentParameter(6, nameof(FlTable<Row>.SelectionName), "items");
            builder.AddComponentParameter(7, nameof(FlTable<Row>.SortHref), (Func<IReadOnlyList<FlSortKey>, string>)(_ => "?sort"));
            builder.AddComponentParameter(8, nameof(FlTable<Row>.SelectedIds), Selection);
            builder.AddComponentParameter(9, nameof(FlTable<Row>.Sort), Sort);
            builder.AddComponentParameter(10, nameof(FlTable<Row>.SelectedIdsChanged), EventCallback.Factory.Create<IReadOnlyList<string>>(this, SelectAsync));
            builder.AddComponentParameter(11, nameof(FlTable<Row>.SortChanged), EventCallback.Factory.Create<IReadOnlyList<FlSortKey>>(this, SortAsync));
            builder.CloseComponent();
        }

        private async Task SelectAsync(IReadOnlyList<string> ids)
        {
            Started++;
            await Gate.Task;
            Selection = ids;
        }

        private async Task SortAsync(IReadOnlyList<FlSortKey> sort)
        {
            Started++;
            await Gate.Task;
            Sort = sort;
        }
    }

    private static ComponentParameterCollectionBuilder<FlTable<Row>> Core(ComponentParameterCollectionBuilder<FlTable<Row>> p,
        IReadOnlyList<Row>? rows = null, bool sortLinks = true, IReadOnlyList<FlColumn<Row>>? columns = null, Func<Row, string>? rowId = null)
    {
        p.Add(c => c.Label, "Work items").Add(c => c.Rows, rows ?? Rows).Add(c => c.Columns, columns ?? Columns)
            .Add(c => c.RowId, rowId ?? (row => row.Id)).Add(c => c.RowLabel, row => row.Title).Add(c => c.SelectionName, "items");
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
