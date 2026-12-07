using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// A tab of a FlTabs. The parent renders its children twice: in the list this component draws its tab, and
// after the list it draws its panel. Each part keeps the place the host gave it.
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
    [CascadingParameter] private FlTabPart? Part { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "href", "role", "tabindex", "aria-controls", "aria-selected", "aria-current", "aria-disabled", "onclick",
    };

    private FlTabs Tabs => Parent ?? throw new InvalidOperationException("A FlTab belongs inside a FlTabs.");

    private (string Value, bool Disabled, bool Page)? _registered;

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

        // The tab part tells the parent what decides the form of the set and its checks, and only when that
        // changes: the parent's render passes new parameters here, and telling it every time would never end.
        FlTabs tabs = Tabs;
        if (Part == FlTabPart.Tab && _registered != (Value, Disabled, Href is not null))
        {
            _registered = (Value, Disabled, Href is not null);
            tabs.Register(this);
        }
    }

    private void DrawTab(RenderTreeBuilder builder)
    {
        FlTabs tabs = Tabs;
        bool panels = tabs.IsPanels;
        builder.OpenElement(0, "a");
        builder.AddMultipleAttributes(1, FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes));
        builder.AddAttribute(2, "class", FlFieldBinding.WithHostClass("fl-tabs__tab", AdditionalAttributes));
        if (panels)
        {
            builder.AddAttribute(3, "id", tabs.TabId(Value));
            builder.AddAttribute(4, "href", Disabled ? null : tabs.JumpHref(Value));
            builder.AddAttribute(5, "aria-controls", tabs.HasPanel(this) ? tabs.PanelId(Value) : null);
        }
        else
        {
            builder.AddAttribute(6, "href", Disabled ? null : Href);
            // As FlButton does: a link that cannot be followed keeps the role of a link.
            builder.AddAttribute(7, "role", Disabled ? "link" : null);
            builder.AddAttribute(8, "aria-current", tabs.IsSelected(Value) ? "page" : null);
        }
        builder.AddAttribute(9, "aria-disabled", Disabled ? "true" : null);
        // Only with a status: a null here would also take away an aria-label of the host's.
        if (StatusName is { } name)
        {
            builder.AddAttribute(10, "aria-label", name);
        }
        if (panels && !Disabled)
        {
            builder.AddAttribute(11, "onclick", EventCallback.Factory.Create<MouseEventArgs>(tabs, press => tabs.SelectAsync(this, press)));
        }
        // The dot leads, as the dot of a badge does.
        if (Status is { } status)
        {
            builder.OpenElement(12, "span");
            builder.AddAttribute(13, "class", status switch
            {
                FlTabStatus.Success => "fl-tabs__dot fl-tabs__dot--success",
                FlTabStatus.Warning => "fl-tabs__dot fl-tabs__dot--warning",
                FlTabStatus.Danger => "fl-tabs__dot fl-tabs__dot--danger",
                _ => "fl-tabs__dot",
            });
            builder.CloseElement();
        }
        if (Icon is { } icon)
        {
            builder.OpenComponent<FlIcon>(14);
            builder.AddComponentParameter(15, nameof(FlIcon.Icon), icon);
            builder.CloseComponent();
        }
        builder.AddContent(16, Text);
        // A space between the parts keeps the words of the name apart; between flex items it takes no room.
        if (Count is { } count)
        {
            builder.AddContent(17, " ");
            builder.OpenElement(18, "span");
            builder.AddAttribute(19, "class", "fl-tabs__count");
            builder.AddContent(20, count);
            builder.CloseElement();
        }
        builder.CloseElement();
    }

    // A tab with a status is named in full, "SEO, 1 problem", with the separator of the language. A hidden text in the
    // tab would be read as "SEO , 1 problem": browsers put a space around a box that is positioned out of the line.
    private string? StatusName => Status is null
        ? null
        : Text + (Count is { } count ? " " + count.ToString(CultureInfo.CurrentCulture) : "") + Services.GetText(FlText.TabStatus, StatusText);

    void IDisposable.Dispose()
    {
        if (_registered is not null)
        {
            Parent?.Unregister(this);
        }
    }
}
