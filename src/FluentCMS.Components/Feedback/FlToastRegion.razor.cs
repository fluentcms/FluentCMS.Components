using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components;

// Draws the toasts that IFlToastService holds for this scope, in two live regions: one for errors, which are read at
// once, and one for the rest. The lists are in the page before any toast is, and the region is a popover that the
// script keeps shown, so that a toast is read when it arrives and once. While a modal dialog is open the script puts
// the region inside that dialog, where it can be used; the element around it keeps its place in the page (decision
// record 0008). A toast needs code that runs, so where nothing is interactive the component renders nothing.
public sealed partial class FlToastRegion
{
    [Parameter] public FlToastPosition Position { get; set; } = FlToastPosition.BottomEnd;
    [Parameter] public string? Label { get; set; }
    [Parameter] public int? Limit { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "popover", "aria-label", "aria-labelledby", "aria-live", "aria-atomic", "aria-relevant",
    };

    // The errors first: they lie beyond the other toasts.
    private static readonly bool[] Lists = [true, false];

    private FlToastService? _service;

    // The prerender of an interactive page draws the region, so the first interactive render changes nothing.
    private bool Drawn => RendererInfo.IsInteractive || AssignedRenderMode is not null;

    private string Name => string.IsNullOrWhiteSpace(Label) ? Services.GetText(FlText.ToastRegionNotifications) : Label;

    private string CloseName => Services.GetText(FlText.Close);

    private string CssClass => FlFieldBinding.WithHostClass(Position switch
    {
        FlToastPosition.BottomStart => "fl-toast-region fl-toast-region--start",
        FlToastPosition.TopEnd => "fl-toast-region fl-toast-region--top",
        FlToastPosition.TopStart => "fl-toast-region fl-toast-region--top fl-toast-region--start",
        _ => "fl-toast-region",
    }, AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    protected override void OnInitialized()
    {
        // Only a live region holds toasts. A toast raised while prerendering belongs to a scope that ends with the
        // request: drawn, its buttons would do nothing, and the interactive render would take it away again.
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        _service = Services.GetService<IFlToastService>() switch
        {
            FlToastService service => service,
            null => throw new InvalidOperationException("FlToastRegion draws the toasts of the service that AddFluentCmsComponents() registers. Call it where the services of the application are set up."),
            _ => throw new InvalidOperationException("FlToastRegion draws the toasts of the library's own IFlToastService. Another implementation is registered, so it has nothing to draw: render your own region for that service, or register none."),
        };
        _service.Attach(this);
        _service.Changed += OnChanged;
    }

    protected override void OnParametersSet()
    {
        if (Limit < 1)
        {
            throw new InvalidOperationException("Limit must be 1 or more; omit it to draw every toast.");
        }

        _service?.Limit(this, Limit);
    }

    void IDisposable.Dispose()
    {
        if (_service is not null)
        {
            _service.Changed -= OnChanged;
            _service.Detach(this);
        }
    }

    // The time of a toast ends on a thread of its timer.
    private void OnChanged() => _ = InvokeAsync(StateHasChanged);

    // A toast that stays has no time to hold, and so no handler: nothing is sent for a pointer that crosses it.
    private EventCallback<PointerEventArgs> Pointer(FlToastEntry toast, bool held) => toast.Duration is null
        ? default
        : EventCallback.Factory.Create<PointerEventArgs>(this, () => Hold(toast, FlToastHold.Pointer, held));

    private EventCallback<FocusEventArgs> Focus(FlToastEntry toast, bool held) => toast.Duration is null
        ? default
        : EventCallback.Factory.Create<FocusEventArgs>(this, () => Hold(toast, FlToastHold.Focus, held));

    private void Hold(FlToastEntry toast, FlToastHold reason, bool held)
    {
        if (held)
        {
            _service!.Hold(toast.Id, reason);
        }
        else
        {
            _service!.Release(toast.Id, reason);
        }
    }

    private void Close(long id) => _service!.Dismiss(id);

    // The icon carries the tone. A neutral toast has none.
    private static FlIconDefinition? ToneIcon(FlTone tone) => tone switch
    {
        FlTone.Info => FlIcons.Info,
        FlTone.Success => FlIcons.CircleCheck,
        FlTone.Warning => FlIcons.TriangleAlert,
        FlTone.Danger => FlIcons.CircleAlert,
        _ => null,
    };

    private static string ToastClass(FlTone tone) => tone switch
    {
        FlTone.Info => "fl-toast fl-toast--info",
        FlTone.Success => "fl-toast fl-toast--success",
        FlTone.Warning => "fl-toast fl-toast--warning",
        FlTone.Danger => "fl-toast fl-toast--danger",
        _ => "fl-toast",
    };
}
