using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlRadioGroup : IFlFieldControl
{
    [Parameter, EditorRequired] public IReadOnlyList<FlRadioOption> Options { get; set; } = [];
    [Parameter] public bool Horizontal { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "role", "required", "aria-label", "aria-labelledby", "aria-describedby", "aria-required", "aria-invalid",
    };

    private readonly FlChoiceBinding _binding;
    private FlRadioOption? _firstEnabled;
    private bool _checkedMarker;

    public FlRadioGroup() => _binding = new(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => "radiogroup";
    string? IFlFieldControl.GroupDescription => GroupDescription;
    bool? IFlFieldControl.GroupRequired => Required;

    private string Name => string.IsNullOrEmpty(NameAttributeValue) ? $"__fl_radio_{_binding.Id}" : NameAttributeValue;
    private bool Required => _firstEnabled is not null &&
        (Field?.Required == true || FlChoiceBinding.HostValue(AdditionalAttributes, "required") is not (null or false));
    private IEnumerable<KeyValuePair<string, object>>? GroupAttributes => FlChoiceBinding.Except(AdditionalAttributes, OwnedAttributes);
    private object? StandaloneAttribute(string name) => Field is null ? FlChoiceBinding.HostValue(AdditionalAttributes, name) : null;
    private string? GroupDescription => FlChoiceBinding.HostValue(AdditionalAttributes, "aria-describedby")?.ToString();
    private string? StandaloneDescribedBy => Field is null ? FlIdRefs.Merge([], GroupDescription) : null;
    private string? StandaloneInvalid => Field is null && FlChoiceBinding.IsInvalid(EditContext, FieldIdentifier, AdditionalAttributes) ? "true" : null;

    private string OptionId(FlRadioOption option) => $"{_binding.Id}__choice-{Convert.ToHexStringLower(Encoding.UTF8.GetBytes(option.Value))}";

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlChoiceBinding.WithCanonicalName(AdditionalAttributes);
        ArgumentNullException.ThrowIfNull(Options);
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlRadioOption option in Options)
        {
            if (string.IsNullOrEmpty(option.Value) || !values.Add(option.Value) || string.IsNullOrWhiteSpace(option.Label))
            {
                throw new InvalidOperationException("FlRadioGroup requires unique, nonempty option values and nonblank labels.");
            }
        }
        _firstEnabled = Disabled ? null : Options.FirstOrDefault(option => !option.Disabled);
        string? ariaLabel = FlChoiceBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();
        string? labelledBy = FlChoiceBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();
        string? fallbackLabel = !string.IsNullOrWhiteSpace(ariaLabel) ? ariaLabel : labelledBy;
        if (Field is null && string.IsNullOrWhiteSpace(fallbackLabel))
        {
            throw new InvalidOperationException("A standalone FlRadioGroup needs a nonblank aria-label or aria-labelledby.");
        }
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, fallbackLabel);
    }

    private RenderFragment Radio(FlRadioOption option, string id, string? descriptionId) => builder =>
    {
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "class", FlChoiceBinding.WithValidationClass("fl-radio-group__control", EditContext, FieldIdentifier));
        builder.AddAttribute(2, "type", "radio");
        builder.AddAttribute(3, "id", id);
        builder.AddAttribute(4, "name", Name);
        builder.AddAttribute(5, "value", option.Value);
        builder.AddAttribute(6, "disabled", Disabled || option.Disabled);
        builder.AddAttribute(7, "required", Required && ReferenceEquals(option, _firstEnabled));
        builder.AddAttribute(8, "aria-describedby", descriptionId);
        // The browser unchecks a sibling without firing its change event. As with InputRadio, force
        // the selected radio to be checked again when a host rejects or changes the incoming value.
        builder.AddAttribute(9, "checked", Value == option.Value ? MarkChecked() : null);
        builder.AddAttribute(10, "onchange", EventCallback.Factory.CreateBinder<string?>(this, v => CurrentValueAsString = v, CurrentValueAsString));
        builder.SetUpdatesAttributeName("checked");
        builder.CloseElement();
    };

    private string MarkChecked()
    {
        _checkedMarker = !_checkedMarker;
        return _checkedMarker ? "checked" : "";
    }

    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = value;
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
}
