using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A group of items under a label. It is also where one item of several is picked: each item with a Choice is a
// menuitemradio, checked when its Choice is the Value of the group. The host keeps that value.
public sealed partial class FlMenuGroup
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter] private FlMenu? Menu { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-labelledby",
    };

    private string CssClass => FlFieldBinding.WithHostClass("fl-menu__group", AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private string? LabelId => string.IsNullOrWhiteSpace(Label) ? null : Menu!.GroupLabelId(Label);

    // Without a Label the host may name the group itself.
    private string? LabelledBy => LabelId ?? FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();

    internal bool CanChoose => ValueChanged.HasDelegate;

    internal bool IsChosen(string value) => Value == value;

    internal Task ChooseAsync(string value) => Value == value ? Task.CompletedTask : ValueChanged.InvokeAsync(value);

    protected override void OnParametersSet()
    {
        if (Menu is null)
        {
            throw new InvalidOperationException("A FlMenuGroup belongs inside a FlMenu.");
        }
    }
}
