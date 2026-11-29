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
        "class", "aria-label", "aria-labelledby", "data-fl-bound",
    };

    private FlNavigationContext _context = default!;
    private bool _disposed;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private string CssClass
    {
        get
        {
            string classes = Collapsed ? "fl-navigation fl-navigation--collapsed" : "fl-navigation";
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
        _context = new FlNavigationContext(Navigation);
        _context.LinksChanged += Refresh;
        Navigation.LocationChanged += OnLocationChanged;
    }

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException("Label must contain text: a navigation landmark needs a name.");
        }
        _context.Collapsed = Collapsed;
        _context.CollapsedChanged = CollapsedChanged;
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
