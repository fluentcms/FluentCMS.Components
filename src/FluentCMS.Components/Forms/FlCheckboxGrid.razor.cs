using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlCheckboxGrid
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public string RowTitle { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<FlCheckboxGridItem> Rows { get; set; } = [];
    [Parameter, EditorRequired] public IReadOnlyList<FlCheckboxGridItem> Columns { get; set; } = [];
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public IReadOnlyList<FlCheckboxGridCell> Cells { get; set; } = [];
    [Parameter] public RenderFragment<FlCheckboxGridCell>? CellAction { get; set; }
    [Parameter] public string? CornerValue { get; set; }
    [Parameter] public EventCallback<FlCheckboxGridTickAll> OnTickAll { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "data-fl-checkbox-grid",
    };

    private readonly HashSet<string> _checked = new(StringComparer.Ordinal);
    private FlCheckboxGridCell[,] _cells = new FlCheckboxGridCell[0, 0];
    private FlCheckboxGridCell?[] _rowHeads = [];
    private FlCheckboxGridCell?[] _columnHeads = [];
    private FlCheckboxGridCell? _corner;
    private string _id = "";
    private string? _stem;
    private string? _reserved;
    private Task _proposals = Task.CompletedTask;
    private int _version;

    private bool Bound => ValueChanged.HasDelegate;
    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? AriaInvalid => EditContext?.GetValidationMessages(FieldIdentifier).Any() == true ? "true" : null;
    private string Version => Bound ? _version.ToString(CultureInfo.InvariantCulture) : "";
    private string? FormOwner => FlFieldBinding.FormOwner(AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute => !Owned.Contains(attribute.Key));

    private string TableClass => FlFieldBinding.WithValidationClass(FlFieldBinding.WithHostClass("fl-table fl-checkbox-grid", AdditionalAttributes), EditContext, FieldIdentifier);

    private static string? Join(params string?[] ids) => string.Join(' ', ids.OfType<string>()) is { Length: > 0 } joined ? joined : null;

    private static string? Own(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool Usable(FlCheckboxGridCell cell) => cell.Text is null && (cell.Locked is null || cell.Tickable);

    private static bool Ticks(FlCheckboxGridCell cell) => Usable(cell) && !cell.Alone;

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        if (string.IsNullOrWhiteSpace(Label) || string.IsNullOrWhiteSpace(RowTitle) || Rows.Count == 0 || Columns.Count == 0)
        {
            throw new InvalidOperationException("A checkbox grid needs a Label, a RowTitle, and at least one row and one column.");
        }
        Validate(Rows);
        Validate(Columns);

        var rows = Rows.Select((item, index) => (item.Key, index)).ToDictionary(pair => pair.Key, pair => pair.index, StringComparer.Ordinal);
        var columns = Columns.Select((item, index) => (item.Key, index)).ToDictionary(pair => pair.Key, pair => pair.index, StringComparer.Ordinal);
        _cells = new FlCheckboxGridCell[Rows.Count, Columns.Count];
        _rowHeads = [.. Rows.Select(item => Head(item.Key, "", Own(item.Value)))];
        _columnHeads = [.. Columns.Select(item => Head("", item.Key, Own(item.Value)))];
        _corner = Head("", "", Own(CornerValue));
        foreach (FlCheckboxGridCell cell in Cells)
        {
            // An empty key, which no row or column has, names the box of its own of a row, a column or the corner.
            if (cell.Row.Length == 0 || cell.Column.Length == 0)
            {
                SetHead(cell, rows, columns);
                continue;
            }
            if (!rows.TryGetValue(cell.Row, out int row) || !columns.TryGetValue(cell.Column, out int column))
            {
                throw new InvalidOperationException($"The cell '{cell.Value}' names a row or a column the grid does not have.");
            }
            _cells[row, column] = Copy(cell, null);
        }
        for (int row = 0; row < Rows.Count; row++)
        {
            for (int column = 0; column < Columns.Count; column++)
            {
                _cells[row, column] ??= new(Rows[row].Key, Columns[column].Key);
            }
        }

        _checked.Clear();
        _checked.UnionWith(Value ?? []);
        _version++;
        SetId();
    }

    private void SetHead(FlCheckboxGridCell cell, Dictionary<string, int> rows, Dictionary<string, int> columns)
    {
        FlCheckboxGridCell? head = null;
        if (cell.Column.Length > 0 && cell.Row.Length == 0 && columns.TryGetValue(cell.Column, out int column))
        {
            head = _columnHeads[column] = Mark(_columnHeads[column]);
        }
        else if (cell.Row.Length > 0 && rows.TryGetValue(cell.Row, out int row))
        {
            head = _rowHeads[row] = Mark(_rowHeads[row]);
        }
        else if (cell.Row.Length == 0 && cell.Column.Length == 0)
        {
            head = _corner = Mark(_corner);
        }
        if (head is null)
        {
            throw new InvalidOperationException($"The cell '{cell.Value}' names a row, a column or the corner that has no value of its own.");
        }

        FlCheckboxGridCell? Mark(FlCheckboxGridCell? own) => own is null ? null : Copy(cell, own.Own);
    }

    private static FlCheckboxGridCell? Head(string row, string column, string? own) => own is null ? null : new(row, column) { Own = own };

    private static FlCheckboxGridCell Copy(FlCheckboxGridCell cell, string? own) => new(cell.Row, cell.Column)
    {
        Note = string.IsNullOrWhiteSpace(cell.Note) ? null : cell.Note,
        Locked = string.IsNullOrWhiteSpace(cell.Locked) ? null : cell.Locked,
        Tickable = cell.Tickable,
        Text = string.IsNullOrWhiteSpace(cell.Text) ? null : cell.Text,
        Invalid = string.IsNullOrWhiteSpace(cell.Invalid) ? null : cell.Invalid,
        Alone = cell.Alone,
        Own = own,
    };

    private static void Validate(IReadOnlyList<FlCheckboxGridItem> items)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlCheckboxGridItem item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || item.Key.Contains(':', StringComparison.Ordinal) || !keys.Add(item.Key) || string.IsNullOrWhiteSpace(item.Label))
            {
                throw new InvalidOperationException("Each row and column of a checkbox grid needs a Label and a unique, nonblank Key with no colon.");
            }
        }
    }

    private void SetId()
    {
        if (AdditionalAttributes?.FirstOrDefault(attribute => attribute.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { } hostId
            && !string.IsNullOrWhiteSpace(hostId))
        {
            Release();
            _id = hostId;
            return;
        }
        // As for tabs: two grids with one label in different render roots need an id from the host.
        string stem = FlIds.Stem("checkbox-grid", Label);
        if (_stem != stem)
        {
            Release();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        _id = _reserved!;
    }

    private List<FlCheckboxGridCell> RowCells(int row) => [.. Enumerable.Range(0, Columns.Count).Select(column => _cells[row, column])];

    private List<FlCheckboxGridCell> ColumnCells(int column) => [.. Enumerable.Range(0, Rows.Count).Select(row => _cells[row, column])];

    private EventCallback<ChangeEventArgs> BoxHandler(FlCheckboxGridCell cell) => Bound && Usable(cell) ? ValueHandler(cell.Value) : default;

    private EventCallback<ChangeEventArgs> ValueHandler(string value) => Bound && !Disabled
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, args => ProposeAsync([value], args.Value is true))
        : default;

    private EventCallback<ChangeEventArgs> AllHandler(List<FlCheckboxGridCell> cells, string key, bool isRow) => Bound && !Disabled
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, args => ProposeAsync([.. cells.Where(Ticks).Select(cell => cell.Value)], args.Value is true,
            new(isRow ? key : "", isRow ? "" : key, args.Value is true)))
        : default;

    private Task ProposeAsync(string[] values, bool ticked, FlCheckboxGridTickAll? all = null) => _proposals = ProposeInOrderAsync(_proposals, values, ticked, all);

    // As in the table: a proposal is built from the caller's answer to the one before it.
    private async Task ProposeInOrderAsync(Task previous, string[] values, bool ticked, FlCheckboxGridTickAll? all)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        var proposal = new HashSet<string>(_checked, StringComparer.Ordinal);
        if (ticked)
        {
            proposal.UnionWith(values);
        }
        else
        {
            proposal.ExceptWith(values);
        }
        try
        {
            // Not CurrentValue: its setter keeps the proposal and does not wait for the caller's answer.
            await ValueChanged.InvokeAsync([.. proposal]);
            EditContext?.NotifyFieldChanged(FieldIdentifier);
        }
        finally
        {
            // A refusal must also tell the script to put the boxes back as the caller has them.
            _version++;
        }
        if (all is not null)
        {
            await OnTickAll.InvokeAsync(all);
        }
    }

    private void Release()
    {
        if (_reserved is not null)
        {
            FlIds.Release(Services, _reserved);
            _reserved = null;
        }
        _stem = null;
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out IReadOnlyList<string> result, [NotNullWhen(false)] out string? validationErrorMessage) =>
        throw new NotSupportedException("FlCheckboxGrid takes its value from its boxes, not from text.");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Release();
        }
        base.Dispose(disposing);
    }
}
