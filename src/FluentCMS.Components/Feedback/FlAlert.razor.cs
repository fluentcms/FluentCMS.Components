using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlAlert
{
    [Parameter] public FlBadgeTone Tone { get; set; } = FlBadgeTone.Neutral;
    [Parameter] public string? Title { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public bool NoIcon { get; set; }
    [Parameter] public bool Assertive { get; set; }
    [Parameter] public bool Announce { get; set; } = true;
    [Parameter] public bool Dismissible { get; set; }
    [Parameter] public EventCallback OnDismiss { get; set; }
    [Parameter] public bool DismissSubmit { get; set; }
    [Parameter] public IReadOnlyDictionary<string, object>? DismissAttributes { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-live", "aria-atomic", "aria-relevant",
    };

    private static readonly HashSet<string> OwnedDismissAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "aria-label", "aria-labelledby", "onclick",
    };

    private string? HostId => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } id ? id : null;

    // The title id comes from the host's id, so it is the same on the first render and when the page becomes interactive.
    private string? TitleId => Title is not null && HostId is { } id ? id + "-title" : null;

    // Only an alert with a role is a named region; a plain alert inside a host's region keeps its title id for the host to point at.
    private bool TitleNames => TitleId is not null && Announce;

    private string? LabelledBy => TitleNames ? TitleId : null;

    // An alert that does not announce is plain content, for a live region the host has already put in the page.
    private string? Role => !Announce ? null : Assertive ? "alert" : "status";

    // A button that calls back into .NET does nothing until the page is interactive. The first render, prerendered or interactive,
    // is the same markup without it. OnAfterRender runs only on a live page; the button is added by a later render, after the
    // first one has reached the browser, on the very same alert. A button that submits its form works without script and is
    // always drawn.
    private bool _live;

    private bool ShowClose => Dismissible && (DismissSubmit || (OnDismiss.HasDelegate && _live));

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_live)
        {
            return;
        }

        _live = true;
        if (Dismissible && OnDismiss.HasDelegate)
        {
            // Let the browser take the first render before the second is asked for.
            await Task.Yield();
            await InvokeAsync(StateHasChanged);
        }
    }

    private string CloseName => Services.GetText(FlText.Close);

    private EventCallback<MouseEventArgs> DismissHandler => DismissSubmit || !OnDismiss.HasDelegate
        ? default
        : EventCallback.Factory.Create<MouseEventArgs>(this, () => OnDismiss.InvokeAsync());

    // The title owns the naming relation only when it has an id to point at; otherwise the host's name stays.
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(a => !OwnedAttributes.Contains(a.Key)
            && !(TitleNames && (a.Key.Equals("aria-label", StringComparison.OrdinalIgnoreCase) || a.Key.Equals("aria-labelledby", StringComparison.OrdinalIgnoreCase))));

    private IEnumerable<KeyValuePair<string, object>>? DismissHostAttributes =>
        DismissAttributes?.Where(a => !OwnedDismissAttributes.Contains(a.Key));

    private FlIconDefinition ToneIcon => Icon ?? Tone switch
    {
        FlBadgeTone.Success => FlIcons.CircleCheck,
        FlBadgeTone.Warning => FlIcons.TriangleAlert,
        FlBadgeTone.Danger => FlIcons.CircleAlert,
        FlBadgeTone.Pending => FlIcons.Clock,
        _ => FlIcons.Info,
    };

    private string CssClass => Tone switch
    {
        FlBadgeTone.Info => "fl-alert fl-alert--info",
        FlBadgeTone.Success => "fl-alert fl-alert--success",
        FlBadgeTone.Warning => "fl-alert fl-alert--warning",
        FlBadgeTone.Danger => "fl-alert fl-alert--danger",
        FlBadgeTone.Pending => "fl-alert fl-alert--pending",
        _ => "fl-alert",
    } + FlBadge.HostClass(AdditionalAttributes);

    protected override void OnParametersSet()
    {
        if (Tone == FlBadgeTone.Accent)
        {
            throw new InvalidOperationException("An alert has no Accent tone; use Neutral, Info, Success, Warning, Danger or Pending.");
        }
        if (Title is not null && string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("Title must contain text; omit it for an alert with only a message.");
        }
        if (Title is null && ChildContent is null)
        {
            throw new InvalidOperationException("An alert needs a Title or ChildContent: the words say what the tone means.");
        }
        if (Assertive && !Announce)
        {
            throw new InvalidOperationException("An urgent alert has to announce itself; Assertive and Announce=false cannot go together.");
        }
        if (Icon is not null && NoIcon)
        {
            throw new InvalidOperationException("Choose Icon or NoIcon, not both.");
        }
        if (!Dismissible)
        {
            string? stray = OnDismiss.HasDelegate ? nameof(OnDismiss) : DismissSubmit ? nameof(DismissSubmit)
                : DismissAttributes is not null ? nameof(DismissAttributes) : null;
            if (stray is not null)
            {
                throw new InvalidOperationException($"{stray} is for a dismissible alert; set Dismissible.");
            }
            return;
        }
        if (DismissSubmit == OnDismiss.HasDelegate)
        {
            throw new InvalidOperationException(DismissSubmit
                ? "Choose OnDismiss or DismissSubmit, not both."
                : "A dismissible alert needs OnDismiss (interactive) or DismissSubmit inside a form (static); otherwise its button does nothing.");
        }
    }
}