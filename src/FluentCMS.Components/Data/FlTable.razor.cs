using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlTable<TRow>
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<TRow> Rows { get; set; } = [];
    [Parameter, EditorRequired] public Func<TRow, string>? RowId { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<FlColumn<TRow>> Columns { get; set; } = [];
    [Parameter] public IReadOnlyList<FlSortKey> Sort { get; set; } = [];
    [Parameter] public EventCallback<IReadOnlyList<FlSortKey>> SortChanged { get; set; }
    [Parameter] public Func<IReadOnlyList<FlSortKey>, string>? SortHref { get; set; }
    [Parameter] public string? SelectionName { get; set; }
    [Parameter] public Func<TRow, string>? RowLabel { get; set; }
    [Parameter] public IReadOnlyList<string> SelectedIds { get; set; } = [];
    [Parameter] public EventCallback<IReadOnlyList<string>> SelectedIdsChanged { get; set; }
    [Parameter] public bool Loading { get; set; }
    [Parameter] public bool Flush { get; set; }
    [Parameter] public RenderFragment? EmptyContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-busy", "aria-label", "aria-labelledby", "data-fl-table", "data-fl-table-selection",
    };

    private readonly List<(string Id, TRow Row)> _rows = [];
    private readonly HashSet<string> _selection = new(StringComparer.Ordinal);
    private int _selectionVersion;
    private bool Selectable => !string.IsNullOrWhiteSpace(SelectionName);
    private bool AllVisibleSelected => !Loading && _rows.Count > 0 && _rows.All(row => _selection.Contains(row.Id));
    private string? SelectionVersion => SelectedIdsChanged.HasDelegate ? _selectionVersion.ToString(CultureInfo.InvariantCulture) : null;
    private string ExpectedSelection(string id) => _selection.Contains(id) ? "true" : "false";
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute => !Owned.Contains(attribute.Key));

    private string CssClass => AdditionalAttributes?.FirstOrDefault(attribute => attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } extra
        ? "fl-table " + extra : "fl-table";

    private static string? ColumnClass(FlColumn<TRow> column) => column.Actions ? "fl-table__actions" : column.Numeric ? "fl-table__num" : null;

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label) || Columns.Count == 0 || RowId is null)
        {
            throw new InvalidOperationException("A table needs a Label, at least one column, and a stable RowId function.");
        }
        if (Selectable && RowLabel is null)
        {
            throw new InvalidOperationException("A selectable table needs a RowLabel to name each checkbox.");
        }
        if (SortChanged.HasDelegate && SortHref is null)
        {
            throw new InvalidOperationException("SortChanged needs a SortHref to keep sorting available without script.");
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlColumn<TRow> column in Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Key) || !keys.Add(column.Key) || string.IsNullOrWhiteSpace(column.Title) || column.Cell is null)
            {
                throw new InvalidOperationException("Each table column needs a unique Key, Title and Cell.");
            }
        }
        keys.Clear();
        foreach (FlSortKey sort in Sort)
        {
            if (!keys.Add(sort.Key) || !Columns.Any(column => column.Sortable && column.Key == sort.Key))
            {
                throw new InvalidOperationException("Sort keys must be distinct and name sortable columns.");
            }
        }

        keys.Clear();
        _rows.Clear();
        foreach (TRow row in Rows)
        {
            string id = RowId(row);
            if (string.IsNullOrWhiteSpace(id) || !keys.Add(id))
            {
                throw new InvalidOperationException("RowId must return a unique nonblank value for each row on the page.");
            }
            _rows.Add((id, row));
        }
        _selection.Clear();
        _selection.UnionWith(SelectedIds);
    }

    private int SortIndex(string key)
    {
        for (int i = 0; i < Sort.Count; i++)
        {
            if (Sort[i].Key == key)
            {
                return i;
            }
        }
        return -1;
    }

    private FlSortKey[] ProposeSort(string key, bool append)
    {
        int index = SortIndex(key);
        if (!append)
        {
            return index == 0 ? Sort[0].Descending ? [] : [new(key, true)] : [new(key)];
        }

        List<FlSortKey> proposed = [.. Sort];
        if (index < 0)
        {
            proposed.Add(new(key));
        }
        else if (proposed[index].Descending)
        {
            proposed.RemoveAt(index);
        }
        else
        {
            proposed[index] = new(key, true);
        }
        return [.. proposed];
    }

    private string? SortDestination(FlColumn<TRow> column)
    {
        if (!column.Sortable || SortHref is null) return null;
        string href = SortHref(ProposeSort(column.Key, append: false));
        return !string.IsNullOrWhiteSpace(href) ? href
            : throw new InvalidOperationException("SortHref must return a destination for each sortable column.");
    }

    private EventCallback<MouseEventArgs> SortHandler(string key) => SortChanged.HasDelegate
        ? EventCallback.Factory.Create<MouseEventArgs>(this, args => SortChanged.InvokeAsync(ProposeSort(key, args.ShiftKey)))
        : default;

    private EventCallback<ChangeEventArgs> SelectionHandler(string id) => SelectedIdsChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, args => UpdateSelectionAsync([id], args.Value is true))
        : default;

    private EventCallback<ChangeEventArgs> PageHandler => SelectedIdsChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, args => UpdateSelectionAsync(_rows.Select(row => row.Id), args.Value is true))
        : default;

    private async Task UpdateSelectionAsync(IEnumerable<string> ids, bool selected)
    {
        if (Loading)
        {
            return;
        }
        var proposal = new HashSet<string>(_selection, StringComparer.Ordinal);
        if (selected)
        {
            proposal.UnionWith(ids);
        }
        else
        {
            proposal.ExceptWith(ids);
        }

        await SelectedIdsChanged.InvokeAsync([.. proposal]);
        // Even a rejection must tell the initializer to restore the authoritative controls.
        _selectionVersion++;
    }
}
