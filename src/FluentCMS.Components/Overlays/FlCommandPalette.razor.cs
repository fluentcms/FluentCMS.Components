using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// A search over the page on a native modal dialog (decision record 0006): the browser opens it from an invoker, holds
// focus inside, closes it on Escape and on a press on the backdrop, and gives focus back. The script of the package
// adds the shortcut, the active result under the arrow keys and Enter, and keeps focus in the input. This component
// owns the items, the filter and the answers of a search, and runs what was chosen. Where no code runs there is
// nothing to filter with, and the palette is a search form that sends its text to the host's page of results.
public sealed partial class FlCommandPalette
{
    [Parameter] public IReadOnlyList<FlCommandPaletteItem> Items { get; set; } = [];
    [Parameter] public Func<string, CancellationToken, ValueTask<IReadOnlyList<FlCommandPaletteItem>>>? Search { get; set; }
    [Parameter] public EventCallback<Exception> OnSearchError { get; set; }
    [Parameter] public EventCallback<FlCommandPaletteItem> OnRun { get; set; }
    [Parameter] public bool Open { get; set; }
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }
    [Parameter] public string? Shortcut { get; set; } = "Control+K";
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? InputLabel { get; set; }
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public string? EmptyHint { get; set; }
    [Parameter] public string? LoadingText { get; set; }
    [Parameter] public string? SearchAction { get; set; }
    [Parameter] public string SearchName { get; set; } = "q";
    [Parameter] public RenderFragment? SearchFields { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "open", "closedby", "aria-label", "aria-labelledby", "aria-modal", "data-fl-shortcut",
        "data-fl-overlay-open", "onfloverlaytoggle",
    };

    private IReadOnlyList<FlCommandPaletteItem> _results = [];
    private CancellationTokenSource? _cancel;
    private Task _notifications = Task.CompletedTask;
    private string _id = "";
    private string _text = "";
    private string _query = "";
    private string _answeredText = "";
    private int _ticket;
    private bool _loading;
    private bool _failed;
    private bool _open;
    private bool _openParameter;
    private long _received;
    private long _answered;

    // While a page that will be interactive is prerendered its render mode is already assigned, so the prerendered
    // markup is the markup of the first interactive render.
    private bool IsLive => RendererInfo.IsInteractive || AssignedRenderMode is not null;

    private string InputId => _id + "-input";
    private string ListId => _id + "-list";
    private string Name => string.IsNullOrWhiteSpace(Label) ? Services.GetText(FlText.CommandPalette) : Label;
    private string InputName => string.IsNullOrWhiteSpace(InputLabel) ? Services.GetText(FlText.CommandPaletteSearch) : InputLabel;
    private string? ShortcutAttribute => string.IsNullOrWhiteSpace(Shortcut) ? null : Shortcut.Trim();
    private string CssClass => FlFieldBinding.WithHostClass("fl-command-palette", AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    // As on FlDialog: in static rendering a closed palette carries no state and is the browser's alone.
    private string? State => !_open && !IsLive ? null : FormattableString.Invariant($"{(_open ? 1 : 0)}:{_answered}");

    // The list: the items that the typed text matches, or what the search returned for it.
    private IReadOnlyList<FlCommandPaletteItem> Listed
    {
        get
        {
            string query = _query.Trim();
            if (query.Length == 0)
            {
                return Items;
            }
            if (Search is not null)
            {
                return _loading ? [] : _results;
            }
            return [.. Items.Where(item => item.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase))];
        }
    }

    private string OptionId(FlCommandPaletteItem item) => $"{_id}-option-{Hex(item.Id)}";
    private string GroupId(ItemRun run) => $"{_id}-group-{Hex(run.Group!)}{(run.Repeat == 0 ? "" : $"-{run.Repeat}")}";
    private static string Hex(string text) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(text));

    protected override void OnParametersSet()
    {
        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is not { } id || string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("A command palette needs an id: its list and its options are named after it, and a button opens it with commandfor.");
        }
        ArgumentNullException.ThrowIfNull(Items);
        if (string.IsNullOrWhiteSpace(SearchName))
        {
            throw new InvalidOperationException("SearchName is the name the typed text is sent under; it must not be blank.");
        }
        _id = id;
        Check(Items);

        // A bound palette shows what its host holds. With no binding the last toggle of the page holds until the
        // host changes the parameter.
        if (OpenChanged.HasDelegate || Open != _openParameter)
        {
            // A close that the host made is not reported by the page, so the palette is emptied here.
            if (_open && !Open)
            {
                Reset();
            }
            _open = Open;
        }
        _openParameter = Open;
    }

    private static void Check(IReadOnlyList<FlCommandPaletteItem> items)
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (FlCommandPaletteItem item in items)
        {
            if (string.IsNullOrEmpty(item.Id) || !ids.Add(item.Id))
            {
                throw new InvalidOperationException("FlCommandPalette item ids must be unique and not empty.");
            }
            if (string.IsNullOrWhiteSpace(item.Label) || item.Group is { } group && string.IsNullOrWhiteSpace(group))
            {
                throw new InvalidOperationException("FlCommandPalette item and group labels must not be blank.");
            }
        }
    }

    private static List<ItemRun> Runs(IReadOnlyList<FlCommandPaletteItem> items)
    {
        List<ItemRun> runs = [];
        foreach (FlCommandPaletteItem item in items)
        {
            if (runs.Count == 0 || !string.Equals(runs[^1].Group, item.Group, StringComparison.Ordinal))
            {
                runs.Add(new ItemRun(item.Group, runs.Count(run => string.Equals(run.Group, item.Group, StringComparison.Ordinal)), []));
            }
            runs[^1].Items.Add(item);
        }
        return runs;
    }

    private Task OnTextAsync(string? text)
    {
        _text = text ?? "";
        return SetQueryAsync(_text);
    }

    private Task SetQueryAsync(string query)
    {
        _query = query;
        _ticket++;
        _failed = false;
        CancelSearch();
        if (Search is null || query.Trim().Length == 0)
        {
            _loading = false;
            _results = [];
            _answeredText = query;
            return Task.CompletedTask;
        }
        return SearchAsync(query);
    }

    // As in FlCombobox: an answer is shown only while its ticket is the newest one, so a slow answer to an older text
    // never replaces the answer to the latest one, whether or not the host's search observes the cancellation, and a
    // search of the latest text that fails shows that it failed until the next text searches again.
    [SuppressMessage("Design", "CA1031", Justification = "Whatever the host's search throws is a failed search, which the palette shows and the host hears of.")]
    private async Task SearchAsync(string query)
    {
        int ticket = _ticket;
        CancellationTokenSource cancel = _cancel = new();
        _loading = true;
        Exception? error = null;
        try
        {
            IReadOnlyList<FlCommandPaletteItem> results = await Search!(query.Trim(), cancel.Token);
            if (ticket != _ticket)
            {
                return;
            }
            ArgumentNullException.ThrowIfNull(results);
            Check(results);
            _results = results;
            _answeredText = query;
        }
        catch (Exception exception)
        {
            // A search that a newer text replaced may end in a cancellation or in whatever its client makes of one.
            if (ticket == _ticket)
            {
                error = exception;
                _results = [];
                _answeredText = query;
                _failed = true;
            }
        }
        finally
        {
            if (ticket == _ticket)
            {
                _loading = false;
            }
        }
        if (error is not null)
        {
            StateHasChanged();
            await OnSearchError.InvokeAsync(error);
        }
    }

    private void CancelSearch()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
    }

    // A palette that closed opens again empty, on its items.
    private void Reset()
    {
        _text = "";
        _ = SetQueryAsync("");
    }

    private Task OnToggleAsync(ChangeEventArgs args)
    {
        if (!DisclosureRequest.TryRead(args, out long sequence, out bool open) || sequence <= _received)
        {
            return Task.CompletedTask;
        }

        _received = sequence;
        return _notifications = NotifyInOrderAsync(_notifications, sequence, open);
    }

    private async Task NotifyInOrderAsync(Task previous, long sequence, bool open)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        await SetOpenAsync(open);
        _answered = Math.Max(_answered, sequence);
    }

    private async Task SetOpenAsync(bool open)
    {
        if (OpenChanged.HasDelegate)
        {
            await OpenChanged.InvokeAsync(open);
        }
        else
        {
            _open = open;
        }
        if (!open)
        {
            Reset();
        }
    }

    // The palette closes before the host hears of the choice, so that focus is back on the page when a command runs.
    private async Task RunAsync(FlCommandPaletteItem item, int ticket)
    {
        // A second press that was sent before the first one closed the palette runs nothing, nor does a press on a
        // result rendered for an older text.
        if (!_open || ticket != _ticket)
        {
            return;
        }
        await SetOpenAsync(false);
        await OnRun.InvokeAsync(item);
    }

    // An item that cannot run has no handler at all, so a click dispatched by script cannot run it.
    private EventCallback<MouseEventArgs> RunHandler(FlCommandPaletteItem item)
    {
        int ticket = _ticket;
        return item.Disabled ? default : EventCallback.Factory.Create<MouseEventArgs>(this, () => RunAsync(item, ticket));
    }

    void IDisposable.Dispose()
    {
        _ticket++;
        CancelSearch();
    }

    private sealed record ItemRun(string? Group, int Repeat, List<FlCommandPaletteItem> Items);
}
