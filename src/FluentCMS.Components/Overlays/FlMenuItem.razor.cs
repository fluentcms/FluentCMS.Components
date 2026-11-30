using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// An item of a menu. It is a link when it goes somewhere, a submit button when it posts its form, and a plain button
// when .NET runs its action; the first two need no script and no interactive mode. With Checked it is a
// menuitemcheckbox, and with a Choice inside a FlMenuGroup it is a menuitemradio. The component never changes either
// state itself: it tells the host, and draws what the host passes back. The parameter is not named Value, because a
// submit item needs the native value attribute for what it posts.
public sealed partial class FlMenuItem
{
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public FlIconDefinition? IconEnd { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public string? Shortcut { get; set; }
    [Parameter] public string? Badge { get; set; }
    [Parameter] public bool Danger { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool Busy { get; set; }
    [Parameter] public string? Href { get; set; }
    [Parameter] public FlButtonType Type { get; set; } = FlButtonType.Button;
    [Parameter] public bool? Checked { get; set; }
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }
    [Parameter] public string? Choice { get; set; }
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter] private FlMenuGroup? Group { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    // The script gives the items of an open menu their tabindex, so the component renders none.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "href", "role", "tabindex", "disabled", "aria-checked", "aria-disabled", "aria-busy", "onclick",
    };

    private bool Unavailable => Disabled || Busy;
    private bool ShowBusy => Busy && !Disabled;
    private string? BusyDescription => ShowBusy ? Services.GetText(FlText.Loading) : null;
    private string Role => Checked is not null ? "menuitemcheckbox" : Choice is not null ? "menuitemradio" : "menuitem";
    private string? AriaChecked => Checked is { } on ? Text(on) : Choice is { } choice ? Text(Group!.IsChosen(choice)) : null;
    private string CssClass => FlFieldBinding.WithHostClass(Danger ? "fl-menu__item fl-menu__item--danger" : "fl-menu__item", AdditionalAttributes);

    // An item that cannot be used keeps its place and its focus, and loses everything that would act.
    private string NativeType => Unavailable ? "button" : Type switch
    {
        FlButtonType.Submit => "submit",
        FlButtonType.Reset => "reset",
        _ => "button",
    };

    private bool HasAction => OnClick.HasDelegate || (Checked is not null && CheckedChanged.HasDelegate) || (Choice is not null && Group!.CanChoose);

    private EventCallback<MouseEventArgs> ClickHandler =>
        Unavailable || !HasAction ? default : EventCallback.Factory.Create<MouseEventArgs>(this, OnClickAsync);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute =>
        !OwnedAttributes.Contains(attribute.Key)
        && !(ShowBusy && (attribute.Key.Equals("aria-description", StringComparison.OrdinalIgnoreCase) || attribute.Key.Equals("aria-describedby", StringComparison.OrdinalIgnoreCase)))
        && !(Unavailable && FlButton.UnavailableAttributes.Contains(attribute.Key)));

    private static string Text(bool value) => value ? "true" : "false";

    protected override void OnParametersSet()
    {
        if (ChildContent is null)
        {
            throw new InvalidOperationException("A FlMenuItem needs ChildContent: the words of the item.");
        }
        if (Checked is not null && Choice is not null)
        {
            throw new InvalidOperationException("A FlMenuItem is checked on its own with Checked, or picked in its group with Choice, not both.");
        }
        if (Choice is not null && Group is null)
        {
            throw new InvalidOperationException("A FlMenuItem with a Choice belongs inside a FlMenuGroup, which holds the value that is picked.");
        }
        if (Href is not null && Type != FlButtonType.Button)
        {
            throw new InvalidOperationException("A FlMenuItem with an Href is a link and cannot use a submit or reset Type.");
        }
    }

    private async Task OnClickAsync(MouseEventArgs press)
    {
        if (Checked is { } on)
        {
            await CheckedChanged.InvokeAsync(!on);
        }
        else if (Choice is { } choice)
        {
            await Group!.ChooseAsync(choice);
        }
        await OnClick.InvokeAsync(press);
    }
}
