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

    private int _revision;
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

    // A changed revision lets the initializer restore a rejected native change even when Open did not change.
    private string? ControlledState => OpenChanged.HasDelegate ? FormattableString.Invariant($"{(Open ? 1 : 0)}:{_revision}") : null;
    private EventCallback<ChangeEventArgs> ToggleHandler => OpenChanged.HasDelegate
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnNativeToggleAsync)
        : default;

    protected override void OnParametersSet()
    {
        if (Summary is null)
        {
            throw new InvalidOperationException("A disclosure needs a Summary with text.");
        }
    }

    private async Task OnNativeToggleAsync(ChangeEventArgs args)
    {
        bool? open = args.Value switch
        {
            bool value => value,
            JsonElement { ValueKind: JsonValueKind.True } => true,
            JsonElement { ValueKind: JsonValueKind.False } => false,
            _ => null,
        };
        if (open is null || !OpenChanged.HasDelegate)
        {
            return;
        }

        if (open.Value != Open)
        {
            await OpenChanged.InvokeAsync(open.Value);
        }
        _revision++;
    }
}
