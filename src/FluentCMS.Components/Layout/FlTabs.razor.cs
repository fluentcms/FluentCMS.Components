using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// One family for two jobs. Tabs with panels show one view of a subject at a time; tabs with an Href are
// a row of pages. The server markup works with no script: a panel tab is a jump link to its panel, and
// every panel is in the page. The library's script turns that markup into the ARIA tabs pattern in every
// render mode. It owns role, aria-selected, tabindex, hidden and the panel's name; this component owns the rest.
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

    private static readonly HashSet<string> OwnedTabAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "href", "role", "tabindex", "aria-controls", "aria-selected", "aria-current", "aria-disabled", "onclick",
    };

    private readonly List<FlTab> _tabs = [];
    private string _id = "";
    private string? _reserved;
    private string? _stem;
    private string? _lastValue;
    private string? _local;
    // Counts the presses .NET has handled. The script counts the presses it sent; while some are still on
    // their way it keeps the selection it showed, and once they are all answered it takes the selection this
    // component rendered, which may be the old one when the host did not accept the change.
    private int _revision;
    private bool _disposed;

    private bool IsPanels => _tabs.Count > 0 && _tabs.TrueForAll(tab => tab.Href is null);

    private string? RevisionAttribute => IsPanels ? _revision.ToString(CultureInfo.InvariantCulture) : null;

    private string RootClass => FlFieldBinding.WithHostClass(Contained ? "fl-tabs fl-tabs--contained" : "fl-tabs", AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? RootAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private object? NameAttribute(string name) => FlFieldBinding.HostValue(AdditionalAttributes, name);

    // The name of the list: Label, or else the host's own aria-label or aria-labelledby.
    private string? ListLabel => !string.IsNullOrWhiteSpace(Label) ? Label : NameAttribute("aria-label")?.ToString();

    private string? ListLabelledBy => string.IsNullOrWhiteSpace(ListLabel) ? NameAttribute("aria-labelledby")?.ToString() : null;

    private string? CurrentValue => ValueChanged.HasDelegate ? Value : _local ?? Value;

    internal FlTab? Selected
    {
        get
        {
            string? current = CurrentValue;
            FlTab? match = _tabs.Find(tab => tab.Value == current);
            return match ?? (IsPanels ? _tabs.Find(tab => !tab.Disabled) : null);
        }
    }

    internal bool IsSelected(FlTab tab) => ReferenceEquals(Selected, tab);

    // A disabled tab that is not selected has no panel, so nothing can reach its content.
    internal bool HasPanel(FlTab tab) => IsPanels && _tabs.Contains(tab) && (!tab.Disabled || IsSelected(tab));

    internal string TabId(FlTab tab) => $"{_id}__tab-{Hex(tab.Value)}";

    internal string PanelId(FlTab tab) => $"{_id}__panel-{Hex(tab.Value)}";

    // Ids come from the value, not the position, so a reordered or growing set keeps them.
    private static string Hex(string value) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(value));

    // Relative to the base and with the query, so that the link stays in this document under any <base>.
    private string JumpHref(FlTab tab)
    {
        string here = Navigation.ToBaseRelativePath(Navigation.Uri);
        int fragment = here.IndexOf('#', StringComparison.Ordinal);
        return (fragment < 0 ? here : here[..fragment]) + "#" + PanelId(tab);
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

    internal void Refresh()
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
        if (_tabs.Exists(tab => tab.Href is null) && _tabs.Exists(tab => tab.Href is not null))
        {
            throw new InvalidOperationException("The tabs of one FlTabs are either all pages, each with an Href, or all panels, with none.");
        }
    }

    private async Task SelectAsync(FlTab tab, MouseEventArgs press)
    {
        // A press with a modifier is left to the browser, as the script does, and is not counted.
        if (press.CtrlKey || press.ShiftKey || press.AltKey || press.MetaKey || tab.Disabled)
        {
            return;
        }
        _revision++;
        if (tab.Value == CurrentValue)
        {
            return;
        }
        if (ValueChanged.HasDelegate)
        {
            await ValueChanged.InvokeAsync(tab.Value);
        }
        else
        {
            _local = tab.Value;
        }
    }

    private RenderFragment RenderTab(FlTab tab) => builder =>
    {
        bool panels = IsPanels;
        bool selected = IsSelected(tab);
        builder.OpenElement(0, "a");
        builder.SetKey(tab.Value);
        builder.AddMultipleAttributes(1, FlFieldBinding.Except(tab.AdditionalAttributes, OwnedTabAttributes));
        builder.AddAttribute(2, "class", FlFieldBinding.WithHostClass("fl-tabs__tab", tab.AdditionalAttributes));
        if (panels)
        {
            builder.AddAttribute(3, "id", TabId(tab));
            builder.AddAttribute(4, "href", tab.Disabled ? null : JumpHref(tab));
            builder.AddAttribute(5, "aria-controls", HasPanel(tab) ? PanelId(tab) : null);
        }
        else
        {
            builder.AddAttribute(6, "href", tab.Disabled ? null : tab.Href);
            // As FlButton does: a link that cannot be followed keeps the role of a link.
            builder.AddAttribute(7, "role", tab.Disabled ? "link" : null);
            builder.AddAttribute(8, "aria-current", selected ? "page" : null);
        }
        builder.AddAttribute(9, "aria-disabled", tab.Disabled ? "true" : null);
        if (panels && !tab.Disabled)
        {
            builder.AddAttribute(10, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, press => SelectAsync(tab, press)));
        }
        if (tab.Icon is { } icon)
        {
            builder.OpenComponent<FlIcon>(11);
            builder.AddComponentParameter(12, nameof(FlIcon.Icon), icon);
            builder.CloseComponent();
        }
        builder.AddContent(13, tab.Text);
        // A space between the parts keeps the words of the name apart; between flex items it takes no room.
        if (tab.Count is { } count)
        {
            builder.AddContent(22, " ");
            builder.OpenElement(14, "span");
            builder.AddAttribute(15, "class", "fl-tabs__count");
            builder.AddContent(16, count);
            builder.CloseElement();
        }
        if (tab.Status is { } status)
        {
            builder.OpenElement(17, "span");
            builder.AddAttribute(18, "class", status switch
            {
                FlTabStatus.Success => "fl-tabs__dot fl-tabs__dot--success",
                FlTabStatus.Warning => "fl-tabs__dot fl-tabs__dot--warning",
                FlTabStatus.Danger => "fl-tabs__dot fl-tabs__dot--danger",
                _ => "fl-tabs__dot",
            });
            builder.CloseElement();
            builder.AddContent(23, " ");
            builder.OpenElement(19, "span");
            builder.AddAttribute(20, "class", "fl-visually-hidden");
            builder.AddContent(21, tab.StatusText);
            builder.CloseElement();
        }
        builder.CloseElement();
    };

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
