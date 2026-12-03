using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// One list on one level, put in order by its user. The two buttons of an item move it by one place and are the
// component; the handle lifts an item for the arrow keys or for a drag, which is a faster way to the same result.
// .NET owns the order, the item that is lifted and what the status says. The script of the package turns the keys of
// a lifted handle and the path of a pointer into requests, and keeps focus on the control that had it when an item
// moves. A lift is provisional: the host hears of one move, when the item is dropped at another place, and of none
// when it is put back. Where no code runs each button is a named submit button of the host's form. A read-only list
// draws its items the same way, with nothing that moves them; the host's own actions of an item follow its buttons.
public sealed partial class FlSortableList<TItem>
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = [];
    [Parameter] public EventCallback<IReadOnlyList<TItem>> ItemsChanged { get; set; }
    [Parameter, EditorRequired] public Func<TItem, string>? ItemId { get; set; }
    [Parameter, EditorRequired] public Func<TItem, string>? ItemLabel { get; set; }
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }
    [Parameter] public RenderFragment<TItem>? ItemActions { get; set; }
    [Parameter] public EventCallback<FlSortableMove> OnReorder { get; set; }
    [Parameter] public bool Draggable { get; set; } = true;
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public string? Name { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-label", "aria-labelledby", "data-fl-sortable", "onflsortablerequest",
    };

    private static readonly object PlaceKey = new();

    private List<Entry> _entries = [];
    private string[] _seen = [];
    private string _id = "";
    private string _status = "";
    private string? _lifted;
    private int _origin;
    private int _target;
    private bool _pointer;

    private sealed record Entry(string Id, string Label, TItem Item);

    // While a page that will be interactive is prerendered its render mode is already assigned, so the prerendered
    // markup is the markup of the first interactive render.
    private bool IsLive => RendererInfo.IsInteractive || AssignedRenderMode is not null;

    private bool HasHandle => Draggable && !ReadOnly;
    private bool Posts => !ReadOnly && !string.IsNullOrWhiteSpace(Name);
    private string HelpId => _id + "-help";
    private string StatusId => _id + "-status";
    private string CssClass => FlFieldBinding.WithHostClass("fl-sortable-list", AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    // An item lifted with the keys is drawn at the place it has reached. One that a pointer drags stays where it was,
    // since it follows the pointer, and an empty place shows where it would drop.
    private IReadOnlyList<Entry> Shown => _lifted is null || _pointer || _target == _origin ? _entries : Moved(_origin, _target);

    private int PlaceAt => _lifted is not null && _pointer && _target != _origin ? _target : -1;

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label) || Items is null || ItemId is null || ItemLabel is null)
        {
            throw new InvalidOperationException("A sortable list needs a Label, which is its name, its Items, and ItemId and ItemLabel to tell and to name them.");
        }
        string? id = FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString();
        if (!ReadOnly && string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("A sortable list needs an id: its help and its status are named after it.");
        }
        _id = id ?? "";

        Dictionary<string, Entry> given = new(StringComparer.Ordinal);
        string[] order = new string[Items.Count];
        for (int index = 0; index < Items.Count; index++)
        {
            TItem item = Items[index];
            Entry entry = new(ItemId(item), ItemLabel(item), item);
            if (string.IsNullOrEmpty(entry.Id) || !given.TryAdd(entry.Id, entry))
            {
                throw new InvalidOperationException("The ids of the items of a sortable list must be unique and not empty.");
            }
            if (string.IsNullOrWhiteSpace(entry.Label))
            {
                throw new InvalidOperationException("Every item of a sortable list needs a label: its buttons are named after it.");
            }
            order[index] = entry.Id;
        }

        // A bound list shows the order its host holds, so a host that keeps its list refuses a move. With no binding
        // the list keeps the order its user made until the host passes another one.
        bool changed = !order.AsSpan().SequenceEqual(_seen);
        _entries = ItemsChanged.HasDelegate || changed ? [.. order.Select(key => given[key])] : [.. _entries.Select(entry => given[entry.Id])];
        _seen = order;
        if (_lifted is not null && (changed || Disabled || !HasHandle || IndexOf(_lifted) != _origin))
        {
            _lifted = null;
        }
    }

    private int IndexOf(string id) => _entries.FindIndex(entry => entry.Id == id);

    // What a move button of the static form sends. A button at an end of the list is disabled and sends nothing.
    private string? Posted(Entry entry, int from, int to) =>
        to < 0 || to >= _entries.Count ? null : new FlSortableMove(entry.Id, from, to).Posted;

    private List<Entry> Moved(int from, int to)
    {
        List<Entry> moved = [.. _entries];
        Entry entry = moved[from];
        moved.RemoveAt(from);
        moved.Insert(to, entry);
        return moved;
    }

    private void Say(FlText text, Entry entry, int index) =>
        _status = Services.GetText(text, entry.Label, index + 1, _entries.Count);

    private Task OnHandleAsync(string id) => _lifted == id ? DropAsync() : LiftAsync(id, pointer: false);

    private async Task LiftAsync(string id, bool pointer)
    {
        // An item that is still lifted is put down where it is first.
        await DropAsync();
        int index = IndexOf(id);
        if (index < 0 || Disabled || !HasHandle)
        {
            return;
        }
        _lifted = id;
        _origin = _target = index;
        _pointer = pointer;
        Say(FlText.SortableLifted, _entries[index], index);
    }

    private void MoveLifted(string id, int to)
    {
        if (_lifted != id)
        {
            return;
        }
        to = Math.Clamp(to, 0, _entries.Count - 1);
        if (to != _target)
        {
            _target = to;
            Say(FlText.SortableMoved, _entries[_origin], to);
        }
    }

    private Task DropAsync()
    {
        if (_lifted is not { } id)
        {
            return Task.CompletedTask;
        }
        int from = _origin;
        int to = _target;
        _lifted = null;
        Say(FlText.SortableDropped, _entries[from], to);
        return from == to ? Task.CompletedTask : CommitAsync(id, from, to);
    }

    private void Cancel(string id)
    {
        if (_lifted == id)
        {
            _lifted = null;
            Say(FlText.SortableCancelled, _entries[_origin], _origin);
        }
    }

    private async Task MoveByAsync(string id, int by)
    {
        await DropAsync();
        int from = IndexOf(id);
        int to = from + by;
        if (Disabled || ReadOnly || from < 0 || to < 0 || to >= _entries.Count)
        {
            return;
        }
        Say(FlText.SortableMoved, _entries[from], to);
        await CommitAsync(id, from, to);
    }

    // The one place where the host hears of a move: once, with the place the item had and the one it has now.
    private async Task CommitAsync(string id, int from, int to)
    {
        _entries = Moved(from, to);
        await ItemsChanged.InvokeAsync([.. _entries.Select(entry => entry.Item)]);
        await OnReorder.InvokeAsync(new FlSortableMove(id, from, to));
    }

    // What the script asks for, as "action:id" or "to:index:id". Each names what is wanted of one item, so a request
    // that arrives after the item was dropped changes nothing.
    private Task OnRequestAsync(ChangeEventArgs args)
    {
        string? request = args.Value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
            _ => null,
        };
        int split = request?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (split <= 0)
        {
            return Task.CompletedTask;
        }

        string id = request![(split + 1)..];
        switch (request[..split])
        {
            case "grab":
                return LiftAsync(id, pointer: true);
            case "up":
                MoveLifted(id, _target - 1);
                break;
            case "down":
                MoveLifted(id, _target + 1);
                break;
            case "to":
                int next = id.IndexOf(':', StringComparison.Ordinal);
                if (next > 0 && int.TryParse(id[..next], NumberStyles.None, CultureInfo.InvariantCulture, out int to))
                {
                    MoveLifted(id[(next + 1)..], to);
                }
                break;
            case "drop":
                return _lifted == id ? DropAsync() : Task.CompletedTask;
            case "cancel":
                Cancel(id);
                break;
        }
        return Task.CompletedTask;
    }
}
