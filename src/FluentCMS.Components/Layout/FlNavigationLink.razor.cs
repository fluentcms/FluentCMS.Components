using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlNavigationLink : IDisposable
{
    [Parameter] public string? Text { get; set; }
    [Parameter] public string? Href { get; set; }
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public int? Count { get; set; }
    [Parameter] public string? Badge { get; set; }
    [Parameter] public string? BadgeHiddenText { get; set; }
    [Parameter] public FlNavigationMatch Match { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool Expanded { get; set; }
    [Parameter] public EventCallback<bool> ExpandedChanged { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static string Number(int count) => count.ToString("N0", CultureInfo.CurrentCulture);

    [CascadingParameter] private FlNavigationContext? Navigation { get; set; }
    [CascadingParameter] private FlNavigationLink? Parent { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "href", "role", "aria-current", "aria-disabled", "open", "data-fl-disclosure-open", "onfldisclosuretoggle",
    };

    private bool _open;
    private bool _holdsCurrent;
    private bool _initialized;
    private bool _expandedSeen;
    private bool _lastExpanded;
    private bool _registered;
    // The panel of a group that the user opened in the rail, which the page toggles by itself.
    private bool _panelOpen;
    private bool _wasCollapsed;
    // A live group is toggled by the page, which reports each toggle with a number; the script writes what GroupState asks for.
    private bool _live;
    private bool _nativeOpen;
    private long _toggles;
    private (string?, FlNavigationMatch, bool, bool) _eligibility;

    private bool IsGroup => ChildContent is not null;
    // A rail has no room for the links of a group: it is drawn closed there, and what the user had open is kept for the sidebar.
    private bool IsOpen => Navigation?.Collapsed == true ? _panelOpen : _open;
    // A live rail takes the click from the browser: it draws the panel itself. Static markup, which no component runs, is left
    // to the browser and to the script of the package. RendererInfo.IsInteractive is false while prerendering, so the
    // prerendered markup is the markup of the first interactive render.
    private bool HoldsToggle => RendererInfo.IsInteractive && Navigation?.Collapsed == true;
    private EventCallback<MouseEventArgs> RailClick => HoldsToggle ? EventCallback.Factory.Create<MouseEventArgs>(this, OnRailClick) : default;
    private string GroupState => FormattableString.Invariant($"{(IsOpen ? 1 : 0)}:{_toggles}");
    internal FlNavigationLink? Group => Parent;
    internal bool CanBeCurrent => !IsGroup && !Disabled && Match != FlNavigationMatch.None && !string.IsNullOrWhiteSpace(Href);
    private bool IsCurrent => CanBeCurrent && ReferenceEquals(Navigation?.Current, this);
    private string? Tooltip => Navigation?.Collapsed == true ? Text : null;

    // A disabled link is not operable whatever the host puts on it, as on a disabled link button.
    private static readonly HashSet<string> UnavailableAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "tabindex", "contenteditable", "autofocus", "onclick",
        "form", "formaction", "formenctype", "formmethod", "formnovalidate", "formtarget",
        "command", "commandfor", "popovertarget", "popovertargetaction", "interestfor",
        "target", "download", "ping", "rel", "hreflang", "referrerpolicy",
        "onauxclick", "ondblclick", "onkeydown", "onkeypress", "onkeyup",
        "onmousedown", "onmouseup", "onpointerdown", "onpointerup", "ontouchstart", "ontouchend",
    };

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute =>
        !OwnedAttributes.Contains(attribute.Key) && !(Disabled && !IsGroup && UnavailableAttributes.Contains(attribute.Key)));

    private string LinkClass => WithHostClass("fl-navigation__link");
    private string GroupClass => WithHostClass("fl-navigation__group");

    private string WithHostClass(string classes)
    {
        if (AdditionalAttributes is not null)
        {
            foreach (var attribute in AdditionalAttributes)
            {
                if (attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase) && attribute.Value?.ToString() is { Length: > 0 } extra)
                {
                    classes += " " + extra;
                }
            }
        }
        return classes;
    }

    protected override void OnInitialized()
    {
        Navigation?.Register(this);
        _registered = Navigation is not null;
        Parent?.ChildRegistered();
    }

    protected override void OnParametersSet()
    {
        if (Navigation is null)
        {
            throw new InvalidOperationException("FlNavigationLink belongs inside an FlNavigation.");
        }
        if (string.IsNullOrWhiteSpace(Text))
        {
            throw new InvalidOperationException("Text must contain the visible name of the link.");
        }
        if (!string.IsNullOrWhiteSpace(BadgeHiddenText) && Badge is null)
        {
            throw new InvalidOperationException("BadgeHiddenText is read after the Badge; give a Badge or remove it.");
        }
        if (IsGroup)
        {
            if (Href is not null)
            {
                throw new InvalidOperationException("A group opens and closes; it has no Href. Remove Href or the child links.");
            }
            if (Disabled)
            {
                throw new InvalidOperationException("A group cannot be Disabled; disable its child links.");
            }
            if (Parent is not null)
            {
                throw new InvalidOperationException("A group cannot nest in another group; keep its child links in one level.");
            }
        }
        else if (!Disabled && string.IsNullOrWhiteSpace(Href))
        {
            throw new InvalidOperationException("A link needs an Href; give child links to make a group, or set Disabled.");
        }

        // Expanded is where the host wants the group to be. Between two changes of it the user's toggles decide.
        if (!_expandedSeen || Expanded != _lastExpanded)
        {
            _open = Expanded;
            _lastExpanded = Expanded;
            _expandedSeen = true;
        }
        FollowContext(notify: _initialized);
        // What decides whether the link can be current may change while the instance stays; the others must hear of it.
        (string?, FlNavigationMatch, bool, bool) eligibility = (Href, Match, Disabled, IsGroup);
        if (_initialized && eligibility != _eligibility)
        {
            Navigation.Changed();
        }
        _eligibility = eligibility;
        _initialized = true;
    }

    // The navigation is cascaded as a fixed value, so its context says when the rail or the current link changed.
    internal void ContextChanged()
    {
        if (_initialized)
        {
            FollowContext(notify: true);
            StateHasChanged();
        }
    }

    private void FollowContext(bool notify)
    {
        if (Navigation!.Collapsed != _wasCollapsed)
        {
            _panelOpen = false;
            _wasCollapsed = Navigation.Collapsed;
        }
        Evaluate(notify);
    }

    // A render that wrote the open attribute of a live group would undo a toggle of the page that it has not heard of yet.
    // The attribute keeps what the group had when it became live, and the state beside it carries every later change.
    private bool NativeOpen() => _live ? _nativeOpen : _nativeOpen = IsOpen;

    protected override void OnAfterRender(bool firstRender) => _live = IsGroup && RendererInfo.IsInteractive;

    // A group is open while it holds the current link, from the moment it starts to hold it. A rail shows the group as its
    // icon, drawn as current, and opens it only when asked; the sidebar opens it when it expands.
    private bool Evaluate(bool notify)
    {
        bool before = _open;
        bool holds = IsGroup && Navigation?.Collapsed == false && Navigation.Current is { } current && ReferenceEquals(current.Parent, this);
        if (holds && !_holdsCurrent && !_open)
        {
            _open = true;
            if (notify)
            {
                _ = ExpandedChanged.InvokeAsync(true);
            }
        }
        _holdsCurrent = holds;
        return before != _open;
    }

    // A child registers while the group is rendering, so the group learns late that it holds the current link.
    internal void ChildRegistered()
    {
        if (Evaluate(notify: false))
        {
            StateHasChanged();
        }
    }

    // In a live rail the click is held back (HoldsToggle), so what it toggles is the panel, drawn from _panelOpen,
    // while _open keeps what the sidebar had. Opening the panel asks the sidebar to expand; closing it asks nothing
    // and reports the group as closed.
    private async Task OnRailClick(MouseEventArgs _)
    {
        if (!Navigation!.Collapsed)
        {
            return;
        }
        _panelOpen = !_panelOpen;
        bool changed = _open != _panelOpen;
        _open = _panelOpen;
        // Blazor reads HoldsToggle once this call has first returned, and in WebAssembly the callbacks below render at once.
        // Expanding the sidebar there would withdraw the hold, and the browser would toggle the details it has just been shown open.
        await Task.Yield();
        if (changed)
        {
            await ExpandedChanged.InvokeAsync(_open);
        }
        if (_panelOpen)
        {
            await Navigation.RequestExpandAsync();
        }
    }

    // Everywhere else the page toggles the details, whether the user asked or the browser opened it for a match of
    // find in page or for a fragment. The script reports the state the element is in, so nothing here has to guess it.
    private Task OnGroupToggle(ChangeEventArgs args)
    {
        if (!DisclosureRequest.TryRead(args, out long toggles, out bool open) || toggles <= _toggles)
        {
            return Task.CompletedTask;
        }
        _toggles = toggles;
        if (Navigation!.Collapsed)
        {
            _panelOpen = open;
        }
        if (_open == open)
        {
            return Task.CompletedTask;
        }
        _open = open;
        return ExpandedChanged.InvokeAsync(open);
    }

    void IDisposable.Dispose()
    {
        // The context has nothing more to tell a link that is going.
        _initialized = false;
        if (_registered)
        {
            Navigation!.Unregister(this);
        }
    }
}
