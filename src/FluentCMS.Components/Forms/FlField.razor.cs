using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlField : IDisposable
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";
    [Parameter] public string? Help { get; set; }
    [Parameter] public string? Error { get; set; }
    [Parameter] public string? Hint { get; set; }
    [Parameter] public bool Required { get; set; }
    [Parameter] public bool Horizontal { get; set; }
    [Parameter] public bool Group { get; set; }
    [Parameter] public FlIconDefinition? Mark { get; set; }
    [Parameter] public string? MarkText { get; set; }
    [Parameter] public string? For { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter] private EditContext? CascadedEditContext { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-labelledby", "aria-describedby", "aria-required", "aria-invalid",
    };

    private readonly FlFieldContext _context;
    private EditContext? _subscribed;
    private string _rendered = "";
    private string? _renderedError;
    private bool _disposed;

    public FlField() => _context = new FlFieldContext(this);

    internal EditContext? EditContext => _subscribed;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    // Keep references on the group that owns the parts and role, including any from a registered child group.
    private string? GroupDescribedBy => _context.IsGroup ? _context.GroupDescribedBy(HostDescribedBy) : FlIdRefs.Merge([], HostDescribedBy);

    private object? HostDescribedBy => AdditionalAttributes?.FirstOrDefault(attribute =>
        attribute.Key.Equals("aria-describedby", StringComparison.OrdinalIgnoreCase)).Value;
    private bool IsRadioGroup => _context.GroupRole == "radiogroup";
    private bool ShowRequiredMark => IsRadioGroup ? _context.RadioGroupRequired : Required;
    private string? GroupRequired => IsRadioGroup && ShowRequiredMark ? "true" : null;
    private string? GroupInvalid => IsRadioGroup && _context.ErrorText is not null ? "true" : null;

    private string CssClass
    {
        get
        {
            string classes = Horizontal ? "fl-field fl-field--horizontal" : "fl-field";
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

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException("FlField requires a nonblank Label.");
        }
        if (Mark is not null && string.IsNullOrWhiteSpace(MarkText))
        {
            throw new InvalidOperationException("A FlField with a Mark needs a MarkText: the icon alone says nothing to a screen reader.");
        }
        if (!ReferenceEquals(_subscribed, CascadedEditContext))
        {
            if (_subscribed is not null)
            {
                _subscribed.OnValidationStateChanged -= OnValidationStateChanged;
            }
            _subscribed = CascadedEditContext;
            if (_subscribed is not null)
            {
                _subscribed.OnValidationStateChanged += OnValidationStateChanged;
            }
        }
    }

    // A control reports in after the field has rendered; render again only when what it reported changed.
    internal void Refresh()
    {
        string snapshot = Snapshot();
        if (!_disposed && snapshot != _rendered)
        {
            _rendered = snapshot;
            StateHasChanged();
        }
    }

    // Only a counted control's length is shown, so an uncounted one leaves it out.
    private string Snapshot() => string.Join("|", _context.Controls.Select(control =>
        $"{control.Id}:{control.GroupRole}:{control.MaxLength}:{(control.MaxLength is null ? null : control.Length)}:{control.GroupRequired}:{control.GroupDescription}"));

    private void OnValidationStateChanged(object? sender, ValidationStateChangedEventArgs e)
    {
        // The inputs update their own validation state. An unchanged field error need not replay the child content.
        if (!_disposed && !string.Equals(_renderedError, _context.ErrorText, StringComparison.Ordinal))
        {
            StateHasChanged();
        }
    }

    void IDisposable.Dispose()
    {
        _disposed = true;
        if (_subscribed is not null)
        {
            _subscribed.OnValidationStateChanged -= OnValidationStateChanged;
        }
    }
}
