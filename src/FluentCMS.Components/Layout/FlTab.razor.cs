using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A tab of a FlTabs. The parent draws the tab in its list; this component draws the panel, so that the
// panel always shows this component's own content.
public sealed partial class FlTab
{
    [Parameter, EditorRequired] public string Value { get; set; } = "";
    [Parameter, EditorRequired] public string Text { get; set; } = "";
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public int? Count { get; set; }
    [Parameter] public FlTabStatus? Status { get; set; }
    [Parameter] public string? StatusText { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public string? Href { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter] private FlTabs? Parent { get; set; }

    private FlTabs Tabs => Parent ?? throw new InvalidOperationException("A FlTab belongs inside a FlTabs.");

    private string? _drawn;

    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(Value) || string.IsNullOrWhiteSpace(Text))
        {
            throw new InvalidOperationException("A FlTab needs a nonempty Value and a nonblank Text.");
        }
        if (Status is not null && string.IsNullOrWhiteSpace(StatusText))
        {
            throw new InvalidOperationException("A FlTab with a Status needs a StatusText: the dot alone says nothing to a screen reader.");
        }
        if (Href is not null && ChildContent is not null)
        {
            throw new InvalidOperationException("A FlTab with an Href is a page and has no panel; remove its ChildContent.");
        }

        // The parent draws the tab, so it hears of a change in what it draws, and only then: the parent's
        // render passes new parameters here, and telling it of every one would never end.
        string drawn = Describe();
        if (drawn != _drawn)
        {
            _drawn = drawn;
            Tabs.Register(this);
        }
    }

    private string Describe()
    {
        var parts = new List<string?> { Value, Text, Icon?.Content, Count?.ToString(System.Globalization.CultureInfo.InvariantCulture), Status?.ToString(), StatusText, Disabled.ToString(), Href };
        if (AdditionalAttributes is not null)
        {
            foreach (var attribute in AdditionalAttributes)
            {
                parts.Add(attribute.Key + "=" + attribute.Value);
            }
        }
        return string.Join("\u001f", parts);
    }

    public void Dispose() => Parent?.Unregister(this);
}
