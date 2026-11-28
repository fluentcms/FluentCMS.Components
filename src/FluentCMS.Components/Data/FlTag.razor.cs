using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlTag
{
    [Parameter, EditorRequired] public string Text { get; set; } = "";
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public bool InList { get; set; }
    [Parameter] public bool Removable { get; set; }
    [Parameter] public EventCallback OnRemove { get; set; }
    [Parameter] public bool RemoveSubmit { get; set; }
    [Parameter] public IReadOnlyDictionary<string, object>? RemoveAttributes { get; set; }
    [Parameter] public string? RemoveLabel { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private ElementReference _remove;
    private bool _captureRemove;
    private TaskCompletionSource? _focusRequest;

    private static readonly HashSet<string> OwnedRemoveAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "aria-label", "aria-labelledby", "disabled", "onclick",
    };

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase));

    private IEnumerable<KeyValuePair<string, object>>? RemoveHostAttributes =>
        RemoveAttributes?.Where(attribute => !OwnedRemoveAttributes.Contains(attribute.Key));

    private string? AriaDisabled => Removable && Disabled ? "true" : null;

    private string RemoveName => RemoveLabel ?? Services.GetText(FlText.Remove, Text);

    private string CssClass => "fl-tag" + FlBadge.HostClass(AdditionalAttributes);

    // A disabled tag has no handler at all, so even a click dispatched by script cannot remove it.
    private EventCallback<MouseEventArgs> RemoveHandler => Disabled || !OnRemove.HasDelegate
        ? default
        : EventCallback.Factory.Create<MouseEventArgs>(this, () => OnRemove.InvokeAsync());

    // The host owns focus after a removal: it knows which tag is next or previous, or where "add" is.
    public async ValueTask FocusRemoveAsync()
    {
        if (!Removable)
        {
            throw new InvalidOperationException("This tag has no remove button to focus.");
        }
        if (_captureRemove)
        {
            await _remove.FocusAsync();
            return;
        }

        // The first request renders the button with its reference, then focuses it.
        _captureRemove = true;
        var request = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _focusRequest = request;
        await InvokeAsync(StateHasChanged);
        await request.Task;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusRequest is { } request)
        {
            _focusRequest = null;
            try
            {
                // In WebAssembly this render runs inside the host's own after-render, before the reference is filled in.
                await Task.Yield();
                await _remove.FocusAsync();
                request.SetResult();
            }
            catch (Exception error)
            {
                request.SetException(error);
            }
        }
    }

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            throw new InvalidOperationException("Text must contain the value of the tag.");
        }
        if (!Removable)
        {
            string? stray = OnRemove.HasDelegate ? nameof(OnRemove) : RemoveSubmit ? nameof(RemoveSubmit)
                : RemoveLabel is not null ? nameof(RemoveLabel) : Disabled ? nameof(Disabled)
                : RemoveAttributes is not null ? nameof(RemoveAttributes) : null;
            if (stray is not null)
            {
                throw new InvalidOperationException($"{stray} is for a removable tag; set Removable.");
            }
            return;
        }
        if (RemoveLabel is not null && string.IsNullOrWhiteSpace(RemoveLabel))
        {
            throw new InvalidOperationException("RemoveLabel must contain text, or be omitted.");
        }
        if (RemoveSubmit == OnRemove.HasDelegate)
        {
            throw new InvalidOperationException(RemoveSubmit
                ? "Choose OnRemove or RemoveSubmit, not both."
                : "A removable tag needs OnRemove (interactive) or RemoveSubmit inside a form (static); otherwise its button does nothing.");
        }
    }
}