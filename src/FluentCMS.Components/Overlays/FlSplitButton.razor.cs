using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// Two native buttons and a menu. The action is a button, a submit button or a link, and never names the menu; the
// toggle names the menu in popovertarget and has no action of its own. So neither can do the work of the other.
public sealed partial class FlSplitButton
{
    [Parameter] public FlButtonVariant Variant { get; set; } = FlButtonVariant.Secondary;
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public string? Href { get; set; }
    [Parameter] public FlButtonType Type { get; set; } = FlButtonType.Button;
    [Parameter] public bool Busy { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }
    [Parameter, EditorRequired] public string ToggleLabel { get; set; } = "";
    [Parameter, EditorRequired] public RenderFragment? Menu { get; set; }
    [Parameter] public IReadOnlyDictionary<string, object>? ActionAttributes { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "role", "aria-labelledby",
    };

    // The action cannot be made the invoker of a popover: that is the work of the toggle.
    private static readonly HashSet<string> OwnedActionAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "popovertarget", "popovertargetaction",
    };

    private string _id = "";
    private string? _reserved;
    private string? _stem;

    private string ActionId => _id + "__action";
    private string ToggleId => _id + "__toggle";
    private string MenuId => _id + "__menu";

    private string RootClass => FlFieldBinding.WithHostClass(
        Variant == FlButtonVariant.Primary ? "fl-split-button fl-split-button--primary" : "fl-split-button", AdditionalAttributes);

    private string ActionClass => FlFieldBinding.WithHostClass("fl-split-button__action", ActionAttributes);

    private IEnumerable<KeyValuePair<string, object>>? RootAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    // A command aimed at the menu would open it from the action as well.
    private IEnumerable<KeyValuePair<string, object>>? ActionHostAttributes => ActionAttributes?.Where(attribute =>
        !OwnedActionAttributes.Contains(attribute.Key)
        && !(attribute.Key.Equals("commandfor", StringComparison.OrdinalIgnoreCase) && string.Equals(attribute.Value?.ToString(), MenuId, StringComparison.Ordinal)));

    // The group is named after its action, unless the host names it.
    private string? GroupLabelledBy => FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString()
        ?? (FlFieldBinding.HostValue(AdditionalAttributes, "aria-label") is null ? ActionId : null);

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(ToggleLabel))
        {
            throw new InvalidOperationException("FlSplitButton needs a ToggleLabel: the toggle has no text, and its name must differ from that of the action.");
        }
        if (ChildContent is null || Menu is null)
        {
            throw new InvalidOperationException("FlSplitButton needs ChildContent, the words of its action, and a Menu with its items.");
        }
        if (Variant == FlButtonVariant.Subtle)
        {
            throw new InvalidOperationException("A split button is Secondary or Primary.");
        }

        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is { } hostId && !string.IsNullOrWhiteSpace(hostId))
        {
            Release();
            _id = hostId;
            return;
        }
        // Generated ids are unique within one render root, as those of FlTabs: two split buttons with the same toggle
        // label in different roots need an id from the host.
        string stem = FlIds.Stem("split-button", ToggleLabel);
        if (_stem != stem)
        {
            Release();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        _id = _reserved!;
    }

    private void Release()
    {
        if (_reserved is not null)
        {
            FlIds.Release(Services, _reserved);
            _reserved = null;
        }
        _stem = null;
    }

    void IDisposable.Dispose() => Release();
}
