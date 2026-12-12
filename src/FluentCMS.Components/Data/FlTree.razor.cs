using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// Two forms on one stylesheet. Where code runs it is the tree pattern: .NET renders the roles, the levels and every
// state, and holds the branches, what is open, what is selected and what is loading; the library's script gives the
// items their roving tabindex, moves focus with the keys at once, and asks for each change of state with one event.
// Where nothing runs it is nested lists of links, every level the host listed open, with no toggle: nothing could
// answer one.
public sealed partial class FlTree
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<FlTreeItem> Items { get; set; } = [];
    [Parameter] public string? Selected { get; set; }
    [Parameter] public EventCallback<string?> SelectedChanged { get; set; }
    [Parameter] public IReadOnlyList<string> Expanded { get; set; } = [];
    [Parameter] public EventCallback<IReadOnlyList<string>> ExpandedChanged { get; set; }
    [Parameter] public string? Current { get; set; }
    [Parameter] public Func<FlTreeItem, CancellationToken, Task<IReadOnlyList<FlTreeItem>>>? LoadChildren { get; set; }
    [Parameter] public EventCallback<FlTreeLoadError> OnLoadError { get; set; }
    [Parameter] public int MaxDepth { get; set; } = 64;
    [Parameter] public int MaxItems { get; set; } = 10_000;
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "tabindex", "aria-label", "aria-labelledby", "data-fl-tree", "onfltreerequest",
    };

    private enum Shown
    {
        Leaf,
        Closed,
        Busy,
        Failed,
        Open,
    }

    private sealed class BranchLoad : IDisposable
    {
        private CancellationTokenSource? _cancellation = new();

        internal CancellationToken Token => _cancellation?.Token ?? CancellationToken.None;
        internal IReadOnlyList<FlTreeItem>? Children { get; set; }
        internal bool Failed { get; set; }

        internal void Finish() => End(cancel: false);

        // Gives the load up: one that is still running is told to stop.
        public void Dispose() => End(cancel: true);

        private void End(bool cancel)
        {
            if (_cancellation is { } cancellation)
            {
                _cancellation = null;
                if (cancel)
                {
                    cancellation.Cancel();
                }
                cancellation.Dispose();
            }
        }
    }

    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (FlTreeItem Item, int Level)> _index = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BranchLoad> _loads = new(StringComparer.Ordinal);
    private readonly List<FlTreeItem> _unloaded = [];
    private string[] _seenExpanded = [];
    private string? _seenSelected;
    private string? _selected;
    // What the index and the loads were built from. A host that has other data passes another instance.
    private IReadOnlyList<FlTreeItem>? _builtItems;
    private Task _requests = Task.CompletedTask;
    private FlTreeItem? _failed;
    private bool _busy;
    private bool _disposed;

    // The tree pattern needs code that runs. While a page that will be interactive is prerendered its render mode is
    // already assigned, so the prerendered markup is the markup of the first interactive render.
    private bool IsTree => RendererInfo.IsInteractive || AssignedRenderMode is not null;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, Owned);

    private string CssClass => FlFieldBinding.WithHostClass("fl-tree", AdditionalAttributes);

    // What the status region says: that a branch loads, and after that the last load that failed, for as long as its
    // branch still shows the failure.
    private string Status => _busy ? Services.GetText(FlText.Loading)
        : _failed is { } item && _loads.TryGetValue(item.Id, out BranchLoad? load) && load.Failed ? Services.GetText(FlText.TreeLoadFailed, item.Text)
        : "";

    private static bool HasAddress(FlTreeItem item) => !string.IsNullOrWhiteSpace(item.Href);

    private string? CurrentOf(FlTreeItem item) => Current == item.Id ? "page" : null;

    private static string Number(int count) => count.ToString("N0", CultureInfo.CurrentCulture);

    private string CountText(int count) =>
        count == 1 ? Services.GetText(FlText.TreeOneItem) : Services.GetText(FlText.TreeItems, count);

    private IReadOnlyList<FlTreeItem>? ChildrenOf(FlTreeItem item) =>
        item.Children ?? (_loads.TryGetValue(item.Id, out BranchLoad? load) ? load.Children : null);

    // A branch whose children would have to be loaded is one only where a loader can answer: no dead toggle.
    private bool CanOpen(FlTreeItem item) =>
        item.Children is { Count: > 0 } || (item.Branch && (item.Children is not null || LoadChildren is not null));

    private Shown StateOf(FlTreeItem item)
    {
        if (!CanOpen(item))
        {
            return Shown.Leaf;
        }
        if (!_expanded.Contains(item.Id))
        {
            return Shown.Closed;
        }
        if (ChildrenOf(item) is not null)
        {
            return Shown.Open;
        }
        return _loads.TryGetValue(item.Id, out BranchLoad? load) && load.Failed ? Shown.Failed : Shown.Busy;
    }

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label) || Items is null)
        {
            throw new InvalidOperationException("A tree needs a Label, which is its name, and its Items.");
        }

        // Without a callback the tree keeps what the user opened and selected, until the host passes another value.
        if (!Expanded.SequenceEqual(_seenExpanded, StringComparer.Ordinal))
        {
            _seenExpanded = [.. Expanded];
            _expanded.Clear();
            _expanded.UnionWith(_seenExpanded);
        }
        if (Selected != _seenSelected)
        {
            _seenSelected = Selected;
            _selected = Selected;
        }

        if (!ReferenceEquals(Items, _builtItems))
        {
            foreach (BranchLoad load in _loads.Values)
            {
                load.Dispose();
            }
            _loads.Clear();
            _builtItems = Items;
            _index.Clear();
            Merge(Items, 1);
        }
        Prune();
    }

    // Adds items and every descendant they list to the index, or nothing when one of them cannot be held. The walk keeps
    // its own stack, so the depth of a hierarchy costs no call stack; the limits keep the renders, which recurse, bounded.
    private void Merge(IReadOnlyList<FlTreeItem> items, int level)
    {
        var found = new Dictionary<string, (FlTreeItem Item, int Level)>(StringComparer.Ordinal);
        var pending = new Stack<(IReadOnlyList<FlTreeItem> Items, int Level)>();
        pending.Push((items, level));
        while (pending.TryPop(out (IReadOnlyList<FlTreeItem> Items, int Level) next))
        {
            foreach (FlTreeItem item in next.Items)
            {
                if (item is null || string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Text)
                    || _index.ContainsKey(item.Id) || !found.TryAdd(item.Id, (item, next.Level)))
                {
                    throw new InvalidOperationException(
                        $"Each item of a tree needs a nonblank Text and an Id that no other item of the tree has; check '{item?.Id}'.");
                }
                if (next.Level > MaxDepth)
                {
                    throw new InvalidOperationException(
                        $"'{item.Id}' is deeper than the MaxDepth of the tree, {MaxDepth} levels.");
                }
                if (_index.Count + found.Count > MaxItems)
                {
                    throw new InvalidOperationException(
                        $"'{item.Id}' is one more than the MaxItems of the tree, {MaxItems} items, loaded ones included.");
                }
                if (ChildrenOf(item) is { } children)
                {
                    pending.Push((children, next.Level + 1));
                }
            }
        }

        foreach (KeyValuePair<string, (FlTreeItem Item, int Level)> entry in found)
        {
            _index.Add(entry.Key, entry.Value);
        }
    }

    // A branch that was closed no longer waits for its load, and one that failed asks again when it is opened again.
    private void Prune()
    {
        foreach ((string id, BranchLoad load) in _loads.Where(entry => entry.Value.Children is null && !_expanded.Contains(entry.Key)).ToArray())
        {
            load.Dispose();
            _loads.Remove(id);
        }
    }

    // What this render shows of the branches that load: which ones have not been asked for yet, and whether one waits.
    private void Survey()
    {
        _unloaded.Clear();
        _busy = false;
        if (LoadChildren is not null)
        {
            Visit(Items);
        }

        void Visit(IReadOnlyList<FlTreeItem> items)
        {
            foreach (FlTreeItem item in items)
            {
                switch (StateOf(item))
                {
                    case Shown.Open:
                        Visit(ChildrenOf(item)!);
                        break;
                    case Shown.Busy:
                        _busy = true;
                        if (!_loads.ContainsKey(item.Id))
                        {
                            _unloaded.Add(item);
                        }
                        break;
                }
            }
        }
    }

    // Loads start after the render that shows the branch waiting, never during prerendering, which has no such step.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_unloaded.Count == 0 || LoadChildren is not { } loader)
        {
            return;
        }

        FlTreeItem[] wanted = [.. _unloaded];
        _unloaded.Clear();
        var started = new List<Task>(wanted.Length);
        foreach (FlTreeItem item in wanted)
        {
            // One load for each branch: a branch that is already waiting is not asked for again.
            if (_loads.ContainsKey(item.Id))
            {
                continue;
            }
            var load = new BranchLoad();
            _loads.Add(item.Id, load);
            started.Add(LoadAsync(loader, item, load));
        }
        await Task.WhenAll(started);
    }

    [SuppressMessage("Design", "CA1031", Justification = "Whatever the host's loader throws is a failed load, which the branch shows with a way to try again.")]
    private async Task LoadAsync(Func<FlTreeItem, CancellationToken, Task<IReadOnlyList<FlTreeItem>>> loader, FlTreeItem item, BranchLoad load)
    {
        IReadOnlyList<FlTreeItem>? children = null;
        Exception? error = null;
        try
        {
            children = await loader(item, load.Token) ?? [];
        }
        catch (Exception exception)
        {
            error = exception;
        }

        // Only the load its branch waits for may answer. One that was given up, or replaced by another try or by other
        // items, is late and is dropped.
        if (_disposed || !_loads.TryGetValue(item.Id, out BranchLoad? current) || !ReferenceEquals(current, load))
        {
            return;
        }

        load.Finish();
        if (children is not null)
        {
            // Only the new items are checked, against those the tree holds. Children the tree cannot hold are data,
            // not parameters: none of them is kept, and the branch fails and can be tried again.
            try
            {
                Merge(children, _index[item.Id].Level + 1);
                load.Children = children;
            }
            catch (InvalidOperationException exception)
            {
                error = exception;
            }
        }
        if (error is not null)
        {
            load.Failed = true;
            _failed = item;
        }
        StateHasChanged();
        if (error is not null)
        {
            await OnLoadError.InvokeAsync(new FlTreeLoadError(item, error));
        }
    }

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

        string action = request![..split];
        string id = request[(split + 1)..];
        return _requests = InOrderAsync(_requests, () => AnswerAsync(action, id));
    }

    // A request is answered from what the host made of the one before it, so it waits for that answer. One that failed
    // has reported that to its own event. One still waiting when the tree goes is dropped: its host may be gone too.
    private async Task InOrderAsync(Task previous, Func<Task> answer)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (!_disposed)
        {
            await answer();
        }
    }

    // The script says what is wanted, not "toggle", so a request that arrives twice changes nothing the second time.
    private Task AnswerAsync(string action, string id)
    {
        if (!_index.TryGetValue(id, out (FlTreeItem Item, int Level) indexed))
        {
            return Task.CompletedTask;
        }

        FlTreeItem item = indexed.Item;
        switch (action)
        {
            case "expand" when CanOpen(item) && !_expanded.Contains(id):
                return SetExpandedAsync(id, true);
            case "collapse" when _expanded.Contains(id):
                return SetExpandedAsync(id, false);
            case "select" when !item.Disabled && !HasAddress(item) && _selected != id:
                return SelectAsync(id);
            case "retry" when _loads.TryGetValue(id, out BranchLoad? load) && load.Failed:
                _loads.Remove(id);
                break;
        }
        return Task.CompletedTask;
    }

    private async Task SetExpandedAsync(string id, bool open)
    {
        if (ExpandedChanged.HasDelegate)
        {
            // The host owns the list: it gets a proposal, and the tree shows what it passes back.
            List<string> proposal = [.. Expanded.Where(other => other != id)];
            if (open)
            {
                proposal.Add(id);
            }
            await ExpandedChanged.InvokeAsync(proposal);
            return;
        }

        if (open)
        {
            _expanded.Add(id);
        }
        else
        {
            _expanded.Remove(id);
        }
        Prune();
    }

    private Task SelectAsync(string id)
    {
        if (SelectedChanged.HasDelegate)
        {
            return SelectedChanged.InvokeAsync(id);
        }

        _selected = id;
        return Task.CompletedTask;
    }

    void IDisposable.Dispose()
    {
        _disposed = true;
        foreach (BranchLoad load in _loads.Values)
        {
            load.Dispose();
        }
        _loads.Clear();
    }
}
