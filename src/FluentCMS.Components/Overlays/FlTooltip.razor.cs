using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// A short text for a control that already has a name. The tooltip is a hint popover after its control, and the control
// names it with interestfor: a browser with interest invokers shows it, and the script of the library does elsewhere.
// The control lists it in aria-describedby from the first render, shown or not, so the description never depends on
// the script. A tooltip is never the name of its control.
public sealed partial class FlTooltip
{
    [Parameter, EditorRequired] public string Text { get; set; } = "";
    [Parameter] public string? Shortcut { get; set; }
    [Parameter] public FlTooltipPlacement Placement { get; set; } = FlTooltipPlacement.Above;
    [Parameter] public bool RepeatsName { get; set; }
    [Parameter, EditorRequired] public RenderFragment<FlTooltipTrigger>? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase) { "class", "id", "role", "popover" };

    private FlTooltipTrigger? _trigger;
    private string? _reserved;
    private string? _stem;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, Owned);

    private string CssClass => FlFieldBinding.WithHostClass(Placement switch
    {
        FlTooltipPlacement.Below => "fl-tooltip fl-tooltip--below",
        FlTooltipPlacement.Start => "fl-tooltip fl-tooltip--start",
        FlTooltipPlacement.End => "fl-tooltip fl-tooltip--end",
        _ => "fl-tooltip",
    }, AdditionalAttributes);

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            throw new InvalidOperationException("FlTooltip needs a Text.");
        }
        if (ChildContent is null)
        {
            throw new InvalidOperationException("FlTooltip needs its control as ChildContent; the control takes the attributes of the context.");
        }

        string id = ResolveId();
        if (_trigger is null || _trigger.TooltipId != id || _trigger.Described == RepeatsName)
        {
            _trigger = new FlTooltipTrigger(id, !RepeatsName);
        }
    }

    private string ResolveId()
    {
        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is { } hostId && !string.IsNullOrWhiteSpace(hostId))
        {
            Release();
            return hostId;
        }
        // Generated ids are unique within one render root, in render order. Tooltips with the same text in different
        // roots, such as two interactive islands of one page, would get the same ids: give them an id.
        string stem = FlIds.Stem("tooltip", Text);
        if (_stem != stem)
        {
            Release();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        return _reserved!;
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
