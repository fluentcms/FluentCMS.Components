using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A native modal dialog (decision record 0006). A button with command="show-modal" and commandfor opens it, and the
// browser holds focus inside, closes it and gives focus back, with no script and no circuit. The component names it,
// and tells an ordinary dialog from an alert dialog, which a press on the backdrop never closes. The action of a
// confirmation is a button of the host: no way of closing the dialog runs it. A dialog that requires an action closes by
// a button of its footer alone (decision record 0011).
public sealed partial class FlDialog
{
    [Parameter, EditorRequired] public string? Title { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Footer { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool Alert { get; set; }
    [Parameter] public bool RequireAction { get; set; }
    [Parameter] public bool Open { get; set; }
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public string? CloseLabel { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "open", "closedby", "aria-label", "aria-labelledby", "aria-describedby", "aria-modal",
        "data-fl-overlay-open", "onfloverlaytoggle",
    };

    private string _id = "";
    private bool _open;
    private bool _openParameter;
    private long _received;
    private long _answered;
    private Task _notifications = Task.CompletedTask;

    // The ids come from the host's id, so they are the same on the first render and when the page becomes interactive.
    private string TitleId => _id + "-title";
    private string DescriptionId => _id + "-description";

    private string? Role => Alert ? "alertdialog" : null;

    // Only an ordinary dialog may be closed by a press on the backdrop. Escape closes both, unless the dialog requires an
    // action: then the browser closes it for no close request at all.
    private string? ClosedBy => RequireAction ? "none" : Alert ? null : "any";

    private string? DescribedBy => FlIdRefs.Merge(
        Description is null ? [] : [DescriptionId], FlFieldBinding.HostValue(AdditionalAttributes, "aria-describedby"));

    private string CloseName => string.IsNullOrWhiteSpace(CloseLabel) ? Services.GetText(FlText.Close) : CloseLabel;

    private string CssClass => FlFieldBinding.WithHostClass(
        Size switch { FlSize.Small => "fl-dialog fl-dialog--s", FlSize.Large => "fl-dialog fl-dialog--l", _ => "fl-dialog" }, AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    // The state of the model and the number of the last toggle of the page that it has answered. In static rendering a
    // closed dialog carries none and is the browser's alone: the script brings a dialog with a state back to the
    // server's markup after each update of the document, and would close one that the reader had opened.
    private string? State => !_open && !RendererInfo.IsInteractive && AssignedRenderMode is null
        ? null
        : FormattableString.Invariant($"{(_open ? 1 : 0)}:{_answered}");

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("A dialog needs a Title: it is the name of the dialog.");
        }
        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is not { } id || string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("A dialog needs an id: the buttons that open and close it name it with commandfor.");
        }
        if (Description is not null && string.IsNullOrWhiteSpace(Description))
        {
            throw new InvalidOperationException("Description must contain text; omit it for a dialog with no description.");
        }
        if (Description is null && ChildContent is null)
        {
            throw new InvalidOperationException("A dialog needs a Description or ChildContent.");
        }
        if (RequireAction && Footer is null)
        {
            throw new InvalidOperationException(
                "A dialog that requires an action needs a Footer with a button that closes it, such as command=\"close\": Escape, the backdrop and the close button do not.");
        }
        _id = id;
        if (Alert && DescribedBy is null)
        {
            throw new InvalidOperationException("An alert dialog needs a Description, or an aria-describedby, that says what its action does.");
        }

        // A bound dialog shows what its host holds, so a host that keeps its value refuses a toggle. With no binding
        // the last toggle of the page holds until the host changes the parameter.
        if (OpenChanged.HasDelegate || Open != _openParameter)
        {
            _open = Open;
        }
        _openParameter = Open;
    }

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
        if (!open)
        {
            await OnClose.InvokeAsync();
        }
        _answered = Math.Max(_answered, sequence);
    }
}
