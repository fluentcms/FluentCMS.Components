using System.Text;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A menu is a native popover: the button that names it in popovertarget opens it, and the browser places it, closes it
// on Escape and on a press outside, and gives focus back. The library's script adds what HTML lacks: focus on the first
// item, the arrow keys, Home, End, a typed letter, Tab that closes, and the close after an action. It holds no state:
// whoever rendered aria-checked on an item owns it.
public sealed partial class FlMenu
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public FlMenuAlign Align { get; set; } = FlMenuAlign.Start;
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "popover", "role", "aria-label", "aria-labelledby",
    };

    internal string Id { get; private set; } = "";

    private string CssClass => FlFieldBinding.WithHostClass(Align == FlMenuAlign.End ? "fl-menu fl-menu--end" : "fl-menu", AdditionalAttributes);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private string? AriaLabel => !string.IsNullOrWhiteSpace(Label) ? Label : FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();

    private string? AriaLabelledBy => string.IsNullOrWhiteSpace(AriaLabel) ? FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString() : null;

    // The label of a group is named by the menu and its own words, so a menu in each row of a table keeps its ids apart.
    internal string GroupLabelId(string label) => $"{Id}__label-{Convert.ToHexStringLower(Encoding.UTF8.GetBytes(label.Trim()))}";

    protected override void OnParametersSet()
    {
        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is not { } id || string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("FlMenu needs an id: its button opens it by naming that id in popovertarget.");
        }
        if (string.IsNullOrWhiteSpace(AriaLabel) && string.IsNullOrWhiteSpace(AriaLabelledBy))
        {
            throw new InvalidOperationException("FlMenu needs a Label, or an aria-labelledby that names its button.");
        }
        Id = id;
    }
}
