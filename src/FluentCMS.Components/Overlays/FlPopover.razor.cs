using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A named panel that is not modal, on the markup of decision record 0006: an element with the popover attribute that a
// button of the host names with popovertarget. The browser opens it, closes it, places it by that button and gives focus
// back. With a bound Open the script carries out the state of the model and reports each toggle of the page.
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
    private bool _wasControlled;
    private long _receivedSequence;
    private long _acknowledgedSequence;
    private Task _notifications = Task.CompletedTask;

    private bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    private bool HasLabel => !string.IsNullOrWhiteSpace(Label);
    private string TitleId => _id + "__title";
    // The host's own aria-labelledby or aria-label names the panel only where the component has no name to give.
    private bool HostNames => !HasTitle && !HasLabel;
    private string? LabelledBy => HasTitle ? TitleId : HostNames ? HostName("aria-labelledby") : null;
    private string? NameLabel => HasLabel ? Label : HostNames ? HostName("aria-label") : null;
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, Owned);

    private string CssClass => FlFieldBinding.WithHostClass(Align == FlPopoverAlign.End ? "fl-popover fl-popover--end" : "fl-popover", AdditionalAttributes);

    private bool IsControlledInteractive => OpenChanged.HasDelegate && RendererInfo.IsInteractive;
    private string? ControlledState => OpenChanged.HasDelegate
        ? FormattableString.Invariant($"{(Open ? 1 : 0)}:{_acknowledgedSequence}")
        : null;
    private EventCallback<ChangeEventArgs> ToggleHandler => OpenChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnNativeToggleAsync)
        : default;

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
        // The page opens and closes a popover by itself. Only a bound state hears of it, so a one-way Open would go stale.
        if (Open && !OpenChanged.HasDelegate)
        {
            throw new InvalidOperationException("Open needs OpenChanged, since the page also opens and closes the popover: use @bind-Open.");
        }

        bool controlled = OpenChanged.HasDelegate;
        if (_wasControlled && !controlled)
        {
            // A new binding starts after all requests received by the previous one.
            _acknowledgedSequence = _receivedSequence;
        }
        _wasControlled = controlled;
    }

    private string? HostName(string attribute) =>
        FlFieldBinding.HostValue(AdditionalAttributes, attribute)?.ToString() is { } name && !string.IsNullOrWhiteSpace(name) ? name : null;

    private Task OnNativeToggleAsync(ChangeEventArgs args)
    {
        if (!OpenChanged.HasDelegate || !DisclosureRequest.TryRead(args, out long sequence, out bool open) || sequence <= _receivedSequence)
        {
            return Task.CompletedTask;
        }

        _receivedSequence = sequence;
        return _notifications = NotifyInOrderAsync(_notifications, sequence, open);
    }

    private async Task NotifyInOrderAsync(Task previous, long sequence, bool open)
    {
        // Keep asynchronous callers in browser order; Open may still hold an older request's value.
        // A notification that failed has reported that to its own toggle, and must not fail the ones after it.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (sequence <= _acknowledgedSequence || !OpenChanged.HasDelegate)
        {
            return;
        }
        await OpenChanged.InvokeAsync(open);
        _acknowledgedSequence = Math.Max(_acknowledgedSequence, sequence);
    }
}
