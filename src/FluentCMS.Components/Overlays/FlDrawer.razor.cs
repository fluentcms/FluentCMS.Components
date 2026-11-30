using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlDrawer
{
    [Parameter, EditorRequired] public string? Title { get; set; }
    [Parameter] public bool Open { get; set; }
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public bool RequireAction { get; set; }
    [Parameter] public FlDrawerSide Side { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public string? CloseLabel { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Footer { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    // A dialog with the open attribute is shown, but not as a modal: the script or an invoker opens this one.
    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "open", "aria-labelledby", "data-fl-overlay-open", "onfloverlaytoggle",
    };

    private bool _open;
    private bool _openParameter;
    private long _receivedSequence;
    private long _acknowledgedSequence;
    private Task _notifications = Task.CompletedTask;

    private string? HostId => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } id ? id : null;

    private string TitleId => HostId + "-title";
    private string CloseText => string.IsNullOrWhiteSpace(CloseLabel) ? Services.GetText(FlText.Close) : CloseLabel;

    // In static rendering a closed drawer carries no state and is the browser's alone, as a closed FlDialog is: the
    // script brings an overlay with a state back to the server's markup after each update of the document, and would
    // close one that the reader had opened.
    private string? State => !_open && !RendererInfo.IsInteractive && AssignedRenderMode is null
        ? null
        : FormattableString.Invariant($"{(_open ? 1 : 0)}:{_acknowledgedSequence}");
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?
        .Where(a => !Owned.Contains(a.Key) && !(RequireAction && a.Key.Equals("closedby", StringComparison.OrdinalIgnoreCase)));

    private string CssClass
    {
        get
        {
            string classes = "fl-drawer";
            if (Side == FlDrawerSide.Start)
            {
                classes += " fl-drawer--start";
            }
            classes += Size switch
            {
                FlSize.Small => " fl-drawer--s",
                FlSize.Large => " fl-drawer--l",
                _ => "",
            };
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

    protected override void OnParametersSet()
    {
        if (HostId is null)
        {
            throw new InvalidOperationException("FlDrawer needs an id: the button that opens it names it, and its title takes its id from it.");
        }
        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("FlDrawer needs a Title: it is the name of the dialog.");
        }
        if (RequireAction && Footer is null)
        {
            throw new InvalidOperationException(
                "A drawer that requires an action needs a Footer with a button that closes it, such as command=\"close\": Escape, the backdrop and the close button do not.");
        }

        // A bound host owns the state. Without a binding the page toggles the drawer and the parameter only moves it
        // when the host changes it.
        if (OpenChanged.HasDelegate || Open != _openParameter)
        {
            _open = Open;
        }
        _openParameter = Open;
    }

    private Task OnToggleAsync(ChangeEventArgs args)
    {
        if (!DisclosureRequest.TryRead(args, out long sequence, out bool open) || sequence <= _receivedSequence)
        {
            return Task.CompletedTask;
        }

        _receivedSequence = sequence;
        return _notifications = NotifyInOrderAsync(_notifications, sequence, open);
    }

    private async Task NotifyInOrderAsync(Task previous, long sequence, bool open)
    {
        // Keep asynchronous callers in browser order. A notification that failed has reported that to its own toggle,
        // and must not fail the ones after it.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (sequence <= _acknowledgedSequence)
        {
            return;
        }

        if (OpenChanged.HasDelegate)
        {
            await OpenChanged.InvokeAsync(open);
        }
        else
        {
            _open = open;
        }
        _acknowledgedSequence = Math.Max(_acknowledgedSequence, sequence);
        if (!open)
        {
            await OnClose.InvokeAsync();
        }
    }
}
