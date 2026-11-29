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
        "class", "aria-label", "aria-labelledby",
    };

    private FlNavigationContext _context = default!;
    private bool _disposed;
    // The user opened a group in the rail and the host holds no state to hand the request to.
    private bool _expandedHere;
    private bool _lastCollapsed;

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
        _context.SetCollapsed(IsCollapsed);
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
        _context.SetCollapsed(false);
        StateHasChanged();
    }

    // The address can change off the renderer, and the links it touches render from the context.
    private void OnLocationChanged(object? sender, Microsoft.AspNetCore.Components.Routing.LocationChangedEventArgs e) =>
        _ = InvokeAsync(() =>
        {
            if (!_disposed)
            {
                _context.LocationChanged();
            }
        });

    void IDisposable.Dispose()
    {
        _disposed = true;
        Navigation.LocationChanged -= OnLocationChanged;
        _context.Close();
    }
}
