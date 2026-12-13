using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// The types, the invariant wire format and ParsingErrorMessage are those of the framework's InputNumber (int, long,
// short, float, double, decimal and their nullable forms). It does not derive from it: InputNumber keeps every member
// of TValue and a type converter in a trimmed app.
public sealed partial class FlNumberInput<TValue> : IFlFieldControl
{
    private const string DefaultParsingErrorMessage = "The {0} field must be a number.";

    [Parameter] public string ParsingErrorMessage { get; set; } = DefaultParsingErrorMessage;
    [Parameter] public decimal? Min { get; set; }
    [Parameter] public decimal? Max { get; set; }
    [Parameter] public decimal? Step { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public string? Prefix { get; set; }
    [Parameter] public string? Suffix { get; set; }
    [Parameter] public bool ShowSteps { get; set; } = true;
    [Parameter] public bool AlignEnd { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool UpdateOnInput { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly Type Underlying = Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);
    private static readonly bool Integral = Underlying == typeof(int) || Underlying == typeof(long) || Underlying == typeof(short);
    private static readonly bool Supported = Integral || Underlying == typeof(float) || Underlying == typeof(double) || Underlying == typeof(decimal);

    // class goes on the box; the rest of the host's attributes go on the native input.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "type", "value", "min", "max", "step", "readonly", "disabled", "required", "aria-invalid", "aria-describedby",
        "onchange", "oninput", "data-fl-value", "data-fl-live",
    };

    private readonly FlFieldBinding _binding;
    private string? _typed;
    private string? _typedFor;

    public FlNumberInput() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    // A whole-number type steps by the native 1; a fractional type without a Step accepts any value, as the
    // framework's InputNumber does, and so has nothing to step by.
    private string? StepAttribute => Step is { } step ? Format(step) : Integral ? null : "any";

    private bool HasSteps => ShowSteps && StepAttribute != "any";

    // The initializer turns a step off at a limit; while the input cannot change, both stay off.
    private bool StepsLocked => Disabled || ReadOnly;

    private string BoxClass
    {
        get
        {
            string classes = "fl-input" + Size switch { FlSize.Small => " fl-input--s", FlSize.Large => " fl-input--l", _ => "" } + " fl-number-input";
            if (AlignEnd)
            {
                classes += " fl-number-input--end";
            }
            return FlFieldBinding.WithHostClass(classes, AdditionalAttributes);
        }
    }

    private string ControlClass => FlFieldBinding.WithValidationClass("fl-input__control fl-number-input__control", EditContext, FieldIdentifier);

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private bool IsRequired => _binding.IsRequired(AdditionalAttributes);

    private string? AriaInvalid => _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes);

    // A unit matters to the value, so in a field it describes the input after the field's own parts.
    private string? DescribedBy => _binding.DescribedBy(AdditionalAttributes,
        Prefix is null ? null : PartId("prefix"), Suffix is null ? null : PartId("suffix"));

    private string? PartId(string part) => _binding.Id is { } id ? $"{id}__{part}" : null;

    private static string? Format(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    // The text as typed stays in the box while the value is the one it was typed for, so "1.50" is not rewritten to "1.5".
    private string? ShownValue => _typed is not null && string.Equals(_typedFor, CurrentValueAsString, StringComparison.Ordinal)
        ? _typed
        : CurrentValueAsString;

    // Text that does not parse yet commits nothing and shows no error until change. The script holds back the input
    // of a text the browser cannot read as a number ("-", "1e"), which would otherwise arrive as a blank.
    private void OnLiveInput(string? text)
    {
        if (FlNumberValue.TryParse<TValue>(text, out _))
        {
            CurrentValueAsString = text;
        }
        _typed = text;
        _typedFor = CurrentValueAsString;
    }

    private void OnLiveChange(ChangeEventArgs args)
    {
        _typed = null;
        CurrentValueAsString = args.Value?.ToString();
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (FlNumberValue.TryParse(value, out result))
        {
            validationErrorMessage = null;
            return true;
        }
        // A ParsingErrorMessage the host sets is formatted as the framework's InputNumber formats it.
        validationErrorMessage = string.Equals(ParsingErrorMessage, DefaultParsingErrorMessage, StringComparison.Ordinal)
            ? Services.GetText(FlText.NumberInputInvalid, DisplayName ?? Field?.Label ?? FieldIdentifier.FieldName)
            : string.Format(CultureInfo.InvariantCulture, ParsingErrorMessage, DisplayName ?? FieldIdentifier.FieldName);
        return false;
    }

    protected override string? FormatValueAsString(TValue? value) => FlNumberValue.Format(value);

    private ElementReference _element;

    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        if (!Supported)
        {
            // The same rule and words as the framework's InputNumber, checked before anything is rendered.
            throw new InvalidOperationException($"The type '{Underlying}' is not a supported numeric type.");
        }
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services);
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
