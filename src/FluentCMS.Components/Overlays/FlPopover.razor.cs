using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A named panel that is not modal, on the markup of decision record 0006: an element with the popover attribute that a
// button of the host names with popovertarget. The browser opens it, closes it, places it by that button and gives focus
// back. The script carries out the state of the model and reports each toggle of the page, as for FlDialog.
public sealed partial class FlPopover
{
    [Parameter] public bool Open { get; set; }
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Label { get; set; }
    [Parameter] public FlPopoverAlign Align { get; set; } = FlPopoverAlign.Start;
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Footer { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "popover", "role", "aria-label", "aria-labelledby", "data-fl-overlay-open", "onfloverlaytoggle",
    };

    private string _id = "";
    private bool _open;
    private bool _openParameter;
    private long _received;
    private long _answered;
    private Task _notifications = Task.CompletedTask;

    private bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    private bool HasLabel => !string.IsNullOrWhiteSpace(Label);
    private string TitleId => _id + "-title";
    // The host's own aria-labelledby or aria-label names the panel only where the component has no name to give.
    private bool HostNames => !HasTitle && !HasLabel;
    private string? LabelledBy => HasTitle ? TitleId : HostNames ? HostName("aria-labelledby") : null;
    private string? NameLabel => HasLabel ? Label : HostNames ? HostName("aria-label") : null;
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, Owned);

    private string CssClass => FlFieldBinding.WithHostClass(Align == FlPopoverAlign.End ? "fl-popover fl-popover--end" : "fl-popover", AdditionalAttributes);

    // The state of the model and the number of the last toggle of the page that it has answered. In static rendering a
    // closed popover carries none and is the browser's alone: the script brings an overlay with a state back to the
    // server's markup after each update of the document, and would close one that the reader had opened.
    private string? State => !_open && !RendererInfo.IsInteractive && AssignedRenderMode is null
        ? null
        : FormattableString.Invariant($"{(_open ? 1 : 0)}:{_answered}");

    protected override void OnParametersSet()
    {
        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is not { } id || string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("FlPopover needs an id: the button that opens it names it with popovertarget.");
        }
        _id = id;

        if (HasTitle && HasLabel)
        {
            throw new InvalidOperationException("Label names a popover that has no Title; supply one of the two.");
        }
        if (HostNames && HostName("aria-labelledby") is null && HostName("aria-label") is null)
        {
            throw new InvalidOperationException("FlPopover needs a name: a Title, a Label, or an aria-labelledby.");
        }
        if (Actions is not null && !HasTitle)
        {
            throw new InvalidOperationException("Actions stand beside the Title in the header; supply a Title.");
        }

        // A bound popover shows what its host holds, so a host that keeps its value refuses a toggle. With no binding
        // the last toggle of the page holds until the host changes the parameter.
        if (OpenChanged.HasDelegate || Open != _openParameter)
        {
            _open = Open;
        }
        _openParameter = Open;
    }

    private string? HostName(string attribute) =>
        FlFieldBinding.HostValue(AdditionalAttributes, attribute)?.ToString() is { } name && !string.IsNullOrWhiteSpace(name) ? name : null;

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
        // Keep asynchronous callers in the order of the page. A notification that failed has reported that to its own
        // toggle, and must not fail the ones after it.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (OpenChanged.HasDelegate)
        {
            await OpenChanged.InvokeAsync(open);
        }
        else
        {
            _open = open;
        }
        _answered = Math.Max(_answered, sequence);
    }
}
