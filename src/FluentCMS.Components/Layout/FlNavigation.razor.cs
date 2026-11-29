using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlNavigation : IDisposable
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? BrandHref { get; set; }
    [Parameter] public RenderFragment? Brand { get; set; }
    [Parameter] public RenderFragment? Switcher { get; set; }
    [Parameter] public RenderFragment? Footer { get; set; }
    [Parameter] public bool Collapsed { get; set; }
    [Parameter] public EventCallback<bool> CollapsedChanged { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "aria-label", "aria-labelledby", "data-fl-live",
    };

    private FlNavigationContext _context = default!;
    private bool _disposed;
    // The user opened a group in the rail and the host holds no state to hand the request to.
    private bool _expandedHere;
    private bool _lastCollapsed;
    // True once the component has rendered where its events run. OnAfterRender never runs for static or prerendered markup,
    // so this is false there, and the script of the package answers a group opened in the rail.
    private bool _live;
    private bool _marking;

    private bool IsCollapsed => Collapsed && !_expandedHere;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private string CssClass
    {
        get
        {
            string classes = IsCollapsed ? "fl-navigation fl-navigation--collapsed" : "fl-navigation";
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
    }

    protected override void OnInitialized()
    {
        _context = new FlNavigationContext(Navigation) { Expand = ExpandAsync };
        _lastCollapsed = Collapsed;
        _context.LinksChanged += Refresh;
        Navigation.LocationChanged += OnLocationChanged;
    }

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException("Label must contain text: a navigation landmark needs a name.");
        }
        // A change of Collapsed from the host starts over: what the user did in the rail no longer applies.
        if (Collapsed != _lastCollapsed)
        {
            _expandedHere = false;
            _lastCollapsed = Collapsed;
        }
        _context.Collapsed = IsCollapsed;
    }

    // The first interactive render writes the markup that was prerendered; the mark follows it a tick later, so that
    // taking over a page changes nothing a reader or a test could see between the two.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_live || _marking)
        {
            return;
        }
        _marking = true;
        await Task.Yield();
        if (!_disposed)
        {
            _live = true;
            StateHasChanged();
        }
    }
    // A host that handles CollapsedChanged holds the state and is asked. Without one the navigation expands itself:
    // nothing else would, and a rail the user opened should stay open through the renders of the host.
    private async Task ExpandAsync()
    {
        if (CollapsedChanged.HasDelegate)
        {
            await CollapsedChanged.InvokeAsync(false);
            return;
        }
        _expandedHere = true;
        _context.Collapsed = false;
        Refresh();
    }

    private void OnLocationChanged(object? sender, Microsoft.AspNetCore.Components.Routing.LocationChangedEventArgs e)
    {
        _context.Invalidate();
        Refresh();
    }

    private void Refresh()
    {
        if (!_disposed)
        {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    void IDisposable.Dispose()
    {
        _disposed = true;
        Navigation.LocationChanged -= OnLocationChanged;
        _context.LinksChanged -= Refresh;
    }
}
