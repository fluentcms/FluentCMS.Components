using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// One family for two jobs. Tabs with panels show one view of a subject at a time; tabs with an Href are
// a row of pages. The server markup works with no script: a panel tab is a jump link to its panel, and
// every panel is in the page. The library's script turns that markup into the ARIA tabs pattern in every
// render mode. It owns role, aria-selected, tabindex, hidden and the panel's name; this component owns the rest.
//
// The host's children are rendered twice, once in the list, where each FlTab draws its tab, and once after
// it, where each draws its panel. Both follow the host's order and keys, so tabs and panels never part.
public sealed partial class FlTabs
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public bool Contained { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "role", "aria-label", "aria-labelledby", "data-fl-tabs",
    };

    // The tabs drawn in the list. Only for the form of the set and for checks, never for order.
    private readonly List<FlTab> _tabs = [];
    private string _id = "";
    private string? _reserved;
    private string? _stem;
    private string? _lastValue;
    private string? _local;
    // Counts the presses whose answer is complete. The script counts the presses it sent; while some are
    // still open it keeps the selection it showed, and once all are answered it takes the selection this
    // component rendered, which may be the old one when the host did not accept the change. A host that
    // awaits its decision leaves the press open until it has decided.
    private int _revision;
    private int _open;
    private bool _disposed;

    internal bool IsPanels => _tabs.Count > 0 && _tabs.TrueForAll(tab => tab.Href is null);

    private bool IsPages => _tabs.Count > 0 && _tabs.TrueForAll(tab => tab.Href is not null);

    private string? RevisionAttribute => IsPanels ? _revision.ToString(CultureInfo.InvariantCulture) : null;

    private string RootClass => FlFieldBinding.WithHostClass(Contained ? "fl-tabs fl-tabs--contained" : "fl-tabs", AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? RootAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private object? NameAttribute(string name) => FlFieldBinding.HostValue(AdditionalAttributes, name);

    // The name of the list: Label, or else the host's own aria-label or aria-labelledby.
    private string? ListLabel => !string.IsNullOrWhiteSpace(Label) ? Label : NameAttribute("aria-label")?.ToString();

    private string? ListLabelledBy => string.IsNullOrWhiteSpace(ListLabel) ? NameAttribute("aria-labelledby")?.ToString() : null;

    private string? CurrentValue => ValueChanged.HasDelegate ? Value : _local ?? Value;

    // Only the tab with the value is selected. When none has it, the first panel in the page is shown, which
    // is the first enabled tab in the host's order; the stylesheet and the script both take that one.
    internal bool IsSelected(string value) => CurrentValue == value;

    // A disabled tab that is not selected has no panel, so nothing can reach its content.
    internal bool HasPanel(FlTab tab) => IsPanels && (!tab.Disabled || IsSelected(tab.Value));

    internal string TabId(string value) => $"{_id}__tab-{Hex(value)}";

    internal string PanelId(string value) => $"{_id}__panel-{Hex(value)}";

    // Ids come from the value, not the position, so a reordered or growing set keeps them.
    private static string Hex(string value) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(value));

    // Relative to the base and with the query, so that the link stays in this document under any <base>.
    internal string JumpHref(string value)
    {
        string here = Navigation.ToBaseRelativePath(Navigation.Uri);
        int fragment = here.IndexOf('#', StringComparison.Ordinal);
        return (fragment < 0 ? here : here[..fragment]) + "#" + PanelId(value);
    }

    internal void Register(FlTab tab)
    {
        if (!_tabs.Contains(tab))
        {
            _tabs.Add(tab);
        }
        Refresh();
    }

    internal void Unregister(FlTab tab)
    {
        if (_tabs.Remove(tab))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    protected override void OnParametersSet()
    {
        if (Value != _lastValue)
        {
            _lastValue = Value;
            _local = null;
        }

        string? name = !string.IsNullOrWhiteSpace(ListLabel) ? ListLabel : !string.IsNullOrWhiteSpace(ListLabelledBy) ? ListLabelledBy : null;
        if (name is null)
        {
            throw new InvalidOperationException("FlTabs needs a Label, or an aria-labelledby, to name its list of tabs.");
        }

        if (NameAttribute("id")?.ToString() is { } hostId && !string.IsNullOrWhiteSpace(hostId))
        {
            Release();
            _id = hostId;
            return;
        }
        // Generated ids are unique within one render root. Two sets with the same name in different roots,
        // such as two interactive islands of one page, would get the same ids: give one of them an id.
        string stem = FlIds.Stem("tabs", name);
        if (_stem != stem)
        {
            Release();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        _id = _reserved!;
    }

    private void Validate()
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlTab tab in _tabs)
        {
            if (!values.Add(tab.Value))
            {
                throw new InvalidOperationException($"Each FlTab in a FlTabs needs its own Value; '{tab.Value}' is used twice.");
            }
        }
        if (!IsPanels && !IsPages && _tabs.Count > 0)
        {
            throw new InvalidOperationException("The tabs of one FlTabs are either all pages, each with an Href, or all panels, with none.");
        }
    }

    internal async Task SelectAsync(FlTab tab, MouseEventArgs press)
    {
        // A press with a modifier is left to the browser, as the script does, and is not counted.
        if (press.CtrlKey || press.ShiftKey || press.AltKey || press.MetaKey || tab.Disabled)
        {
            return;
        }
        // While an earlier choice is still open, a choice of the current tab is the user turning back,
        // and the host hears it like any other.
        if (tab.Value == CurrentValue && _open == 0)
        {
            _revision++;
            return;
        }
        _open++;
        try
        {
            if (ValueChanged.HasDelegate)
            {
                await ValueChanged.InvokeAsync(tab.Value);
            }
            else
            {
                _local = tab.Value;
            }
        }
        finally
        {
            _open--;
            _revision++;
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

    public void Dispose()
    {
        _disposed = true;
        Release();
    }
}

// Which part of a FlTab is drawn where the host's children are rendered.
internal sealed class FlTabPart
{
    internal static readonly FlTabPart Tab = new();
    internal static readonly FlTabPart Panel = new();
}
