using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace FluentCMS.Components;

public sealed partial class FlAppShell : IDisposable
{
    [Parameter] public RenderFragment? Navigation { get; set; }
    [Parameter] public RenderFragment? HeaderStart { get; set; }
    [Parameter] public RenderFragment? HeaderCenter { get; set; }
    [Parameter] public RenderFragment? HeaderEnd { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public bool Collapsed { get; set; }
    [Parameter] public string? SkipLinkText { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private NavigationManager Location { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase) { "class" };

    private bool _disposed;

    private string? HostId => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } id ? id : null;

    // The ids of the parts come from the id of the shell, so that they are the same on first render and when the page
    // becomes interactive, and so that the component never makes up an id.
    private string MainId => HostId + "-main";
    private string DrawerId => HostId + "-drawer";

    // The base of a page can be the base of its render mode, so "#main" alone would leave the document. The address
    // of this page keeps its path and its query, and follows a navigation.
    private string SkipHref => new Uri(Location.Uri).PathAndQuery + "#" + MainId;

    private string SkipText => string.IsNullOrWhiteSpace(SkipLinkText) ? Services.GetText(FlText.AppShellSkipToContent) : SkipLinkText;
    private string OpenLabel => Services.GetText(FlText.AppShellOpenNavigation);
    private string CloseLabel => Services.GetText(FlText.AppShellCloseNavigation);
    private string NavigationLabel => Services.GetText(FlText.AppShellNavigation);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private string CssClass
    {
        get
        {
            string classes = Collapsed ? "fl-app-shell fl-app-shell--collapsed" : "fl-app-shell";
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

    protected override void OnInitialized() => Location.LocationChanged += OnLocationChanged;

    protected override void OnParametersSet()
    {
        if (HostId is null)
        {
            throw new InvalidOperationException("FlAppShell needs an id: the skip link, the main region and the drawer take theirs from it.");
        }
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (!_disposed)
        {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    void IDisposable.Dispose()
    {
        _disposed = true;
        Location.LocationChanged -= OnLocationChanged;
    }
}