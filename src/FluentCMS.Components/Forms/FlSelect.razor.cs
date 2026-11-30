using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlSelect : IFlFieldControl
{
    [Parameter, EditorRequired] public IReadOnlyList<FlSelectOption> Options { get; set; } = [];
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool Disabled { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "value", "disabled", "required", "aria-invalid", "aria-describedby",
        "multiple", "size", "readonly", "onchange",
    };

    private readonly HashSet<string> _values = new(StringComparer.Ordinal);
    private readonly List<OptionRun> _runs = [];
    private readonly FlFieldBinding _binding;

    public FlSelect() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string SelectedValue => Value is { } value && _values.Contains(value) ? value : "";

    // Static HTML rendering writes selected from a nonempty bound value; the empty option is marked
    // in the markup. On takeover we keep the same default selection without duplicating attributes.
    private bool IsSelected(string value) => RendererInfo.IsInteractive && SelectedValue == value;

    private void SetSelection(string? value) => CurrentValueAsString = value;

    private string BoxClass
    {
        get
        {
            string classes = Size switch
            {
                FlSize.Small => "fl-select fl-select--s",
                FlSize.Large => "fl-select fl-select--l",
                _ => "fl-select",
            };
            return FlFieldBinding.WithHostClass(classes, AdditionalAttributes);
        }
    }

    private string ControlClass => FlFieldBinding.WithValidationClass("fl-select__control", EditContext, FieldIdentifier);

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private bool IsRequired => _binding.IsRequired(AdditionalAttributes);

    private string? AriaInvalid => _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes);

    private string? DescribedBy => _binding.DescribedBy(AdditionalAttributes);

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        SetOptions();
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services);
    }

    private void SetOptions()
    {
        ArgumentNullException.ThrowIfNull(Options);
        _values.Clear();
        _runs.Clear();
        OptionRun? run = null;
        foreach (FlSelectOption option in Options)
        {
            if (string.IsNullOrEmpty(option.Value))
            {
                throw new InvalidOperationException("FlSelect reserves the empty value for its placeholder.");
            }
            if (!_values.Add(option.Value))
            {
                throw new InvalidOperationException("FlSelect option values must be unique.");
            }
            if (string.IsNullOrWhiteSpace(option.Label) || option.Group is { } label && string.IsNullOrWhiteSpace(label))
            {
                throw new InvalidOperationException("FlSelect option and group labels must not be blank.");
            }
            if (run is null || !string.Equals(run.Group, option.Group, StringComparison.Ordinal))
            {
                run = new OptionRun(option.Group, []);
                _runs.Add(run);
            }
            run.Options.Add(option);
        }
    }

    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = string.IsNullOrEmpty(value) ? null : value;
        validationErrorMessage = null;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _binding.Dispose(Services);
        }
        base.Dispose(disposing);
    }

    private sealed record OptionRun(string? Group, List<FlSelectOption> Options);
}
