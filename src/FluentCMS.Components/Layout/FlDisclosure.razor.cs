using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlDisclosure
{
    [Parameter, EditorRequired] public RenderFragment? Summary { get; set; }
    [Parameter] public bool Open { get; set; }
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }
    [Parameter] public bool Bordered { get; set; }
    [Parameter] public string? Name { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "open", "name", "data-fl-disclosure-open", "onfldisclosuretoggle",
    };

    private bool _renderedOpen;
    private bool _wasControlled;
    private long _receivedSequence;
    private long _acknowledgedSequence;
    private Task _notifications = Task.CompletedTask;
    private string? GroupName => string.IsNullOrWhiteSpace(Name) ? null : Name;
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(a => !Owned.Contains(a.Key));

    private string CssClass
    {
        get
        {
            string classes = Bordered ? "fl-disclosure fl-disclosure--bordered" : "fl-disclosure";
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

    private string? ControlledState => OpenChanged.HasDelegate
        ? FormattableString.Invariant($"{(Open ? 1 : 0)}:{_acknowledgedSequence}")
        : null;
    private EventCallback<ChangeEventArgs> ToggleHandler => OpenChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnNativeToggleAsync)
        : default;

    protected override void OnParametersSet()
    {
        if (Summary is null)
        {
            throw new InvalidOperationException("A disclosure needs a Summary with text.");
        }

        // After the initial native markup, controlled changes go through the acknowledgement.
        // Rendering Open straight to the attribute could overwrite a later browser change.
        if (!_wasControlled || !OpenChanged.HasDelegate)
        {
            _renderedOpen = Open;
        }
        _wasControlled = OpenChanged.HasDelegate;
    }

    private Task OnNativeToggleAsync(ChangeEventArgs args)
    {
        if (!OpenChanged.HasDelegate || args.Value is not JsonElement { ValueKind: JsonValueKind.Object } request
            || !request.TryGetProperty("sequence", out var number) || number.ValueKind != JsonValueKind.Number
            || !number.TryGetInt64(out long sequence) || sequence <= _receivedSequence
            || !request.TryGetProperty("open", out var open) || open.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return Task.CompletedTask;
        }

        _receivedSequence = sequence;
        return _notifications = NotifyInOrderAsync(_notifications, sequence, open.GetBoolean());
    }

    private async Task NotifyInOrderAsync(Task previous, long sequence, bool open)
    {
        // Keep asynchronous callers in browser order; Open may still hold an older request's value.
        await previous;
        await OpenChanged.InvokeAsync(open);
        _acknowledgedSequence = sequence;
    }
}
