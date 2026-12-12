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
    [Parameter] public Func<TRow, string>? SelectionLabel { get; set; }
    [Parameter] public string? SelectionTitle { get; set; }
    [Parameter] public IReadOnlyList<string> SelectedIds { get; set; } = [];
    [Parameter] public EventCallback<IReadOnlyList<string>> SelectedIdsChanged { get; set; }
    [Parameter] public bool Busy { get; set; }
    [Parameter] public bool Flush { get; set; }
    [Parameter] public RenderFragment? Empty { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-busy", "aria-label", "aria-labelledby", "data-fl-table", "data-fl-table-selection",
    };

    private readonly record struct RowEntry(string Id, TRow Row, EventCallback<ChangeEventArgs> Select);

    private readonly List<RowEntry> _rows = [];
    private readonly HashSet<string> _selection = new(StringComparer.Ordinal);
    private FlSortKey[] _sort = [];
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    // What the state above was built from. A caller that changes one of these passes another instance.
    private IReadOnlyList<TRow>? _builtRows;
    private Func<TRow, string>? _builtRowId;
    private IReadOnlyList<string>? _builtSelection;
    private IReadOnlyList<FlColumn<TRow>>? _builtColumns;
    private IReadOnlyList<FlSortKey>? _builtSort;
    private Task _proposals = Task.CompletedTask;
    private int _selectionVersion;
    private bool _disposed;
    private bool Selectable => !string.IsNullOrWhiteSpace(SelectionName);
    private bool AllVisibleSelected => !Busy && _rows.Count > 0 && _rows.All(row => _selection.Contains(row.Id));
    private string? SelectionVersion => SelectedIdsChanged.HasDelegate ? _selectionVersion.ToString(CultureInfo.InvariantCulture) : null;
    private string ExpectedSelection(string id) => _selection.Contains(id) ? "true" : "false";
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute => !Owned.Contains(attribute.Key));

    private string CssClass => AdditionalAttributes?.FirstOrDefault(attribute => attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } extra
        ? "fl-table " + extra : "fl-table";

    private static string? ColumnClass(FlColumn<TRow> column) =>
        column.ActionsColumn ? "fl-table__actions" : column.Choice ? "fl-table__select" : column.Numeric ? "fl-table__num" : null;

    private string SelectLabel(TRow row) => SelectionLabel?.Invoke(row) ?? Services.GetText(FlText.TableSelectRow, RowLabel!(row));

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label) || Columns.Count == 0 || RowId is null)
        {
            throw new InvalidOperationException("A table needs a Label, at least one column, and a stable RowId function.");
        }
        if (Selectable && RowLabel is null && SelectionLabel is null)
        {
            throw new InvalidOperationException("A selectable table needs a RowLabel or a SelectionLabel to name each checkbox.");
        }
        if (SortChanged.HasDelegate && SortHref is null)
        {
            throw new InvalidOperationException("SortChanged needs a SortHref to keep sorting available without script.");
        }

        bool columnsChanged = !ReferenceEquals(Columns, _builtColumns);
        if (columnsChanged)
        {
            _keys.Clear();
            foreach (FlColumn<TRow> column in Columns)
            {
                if (string.IsNullOrWhiteSpace(column.Key) || !_keys.Add(column.Key) || string.IsNullOrWhiteSpace(column.Title) || column.Cell is null)
                {
                    throw new InvalidOperationException("Each table column needs a unique Key, Title and Cell.");
                }
                if (column.Choice && (column.ActionsColumn || column.RowHeader))
                {
                    throw new InvalidOperationException("A Choice column holds the control that chooses its row, so it is neither a RowHeader nor a column of Actions.");
                }
            }
            _builtColumns = Columns;
        }
        if (columnsChanged || !ReferenceEquals(Sort, _builtSort))
        {
            // The order usually comes from the address, where an old link can name a column that is gone, or a key twice.
            _keys.Clear();
            _sort = [.. Sort.Where(sort => Columns.Any(column => column.Sortable && column.Key == sort.Key) && _keys.Add(sort.Key))];
            _builtSort = Sort;
        }

        if (!ReferenceEquals(Rows, _builtRows) || RowId != _builtRowId)
        {
            _keys.Clear();
            _builtRows = null;
            _rows.Clear();
            foreach (TRow row in Rows)
            {
                string id = RowId(row);
                if (string.IsNullOrWhiteSpace(id) || !_keys.Add(id))
                {
                    throw new InvalidOperationException("RowId must return a unique nonblank value for each row on the page.");
                }
                _rows.Add(new(id, row, EventCallback.Factory.Create<ChangeEventArgs>(this, args => SelectAsync([id], args.Value is true))));
            }
            _builtRows = Rows;
            _builtRowId = RowId;
        }
        if (!ReferenceEquals(SelectedIds, _builtSelection))
        {
            _selection.Clear();
            _selection.UnionWith(SelectedIds);
            _builtSelection = SelectedIds;
        }
    }

    private int SortIndex(string key)
    {
        for (int i = 0; i < _sort.Length; i++)
        {
            if (_sort[i].Key == key)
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
            return index == 0 ? _sort[0].Descending ? [] : [new(key, true)] : [new(key)];
        }

        List<FlSortKey> proposed = [.. _sort];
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
        ? EventCallback.Factory.Create<MouseEventArgs>(this, args => InOrderAsync(() => SortChanged.InvokeAsync(ProposeSort(key, args.ShiftKey))))
        : default;

    private EventCallback<ChangeEventArgs> SelectionHandler(RowEntry row) => SelectedIdsChanged.HasDelegate ? row.Select : default;

    private EventCallback<ChangeEventArgs> PageHandler => SelectedIdsChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, args => SelectAsync([.. _rows.Select(row => row.Id)], args.Value is true))
        : default;

    private Task SelectAsync(string[] ids, bool selected) => InOrderAsync(() => UpdateSelectionAsync(ids, selected));

    private Task InOrderAsync(Func<Task> propose) => _proposals = ProposeInOrderAsync(_proposals, propose);

    // A proposal is built from what the caller made of the one before it. A caller that is still handling that one has
    // not passed its answer back, so the next proposal waits for it. A failed one has reported that to its own event.
    // One still waiting when the table goes is dropped: its caller may be gone too.
    private async Task ProposeInOrderAsync(Task previous, Func<Task> propose)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (!_disposed)
        {
            await propose();
        }
    }

    private async Task UpdateSelectionAsync(string[] ids, bool selected)
    {
        if (Busy)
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

    void IDisposable.Dispose() => _disposed = true;
}
