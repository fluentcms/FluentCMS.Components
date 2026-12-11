using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// A native range input in every render mode, with the invariant wire format of FlNumberInput. A range always holds a
// value, so only the numeric types that cannot be null are taken.
public sealed partial class FlSlider<TValue> : IFlFieldControl
{
    [Parameter] public decimal Min { get; set; }
    [Parameter] public decimal Max { get; set; } = 100;
    [Parameter] public decimal Step { get; set; } = 1;
    [Parameter] public string? ValueText { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public string ParsingErrorMessage { get; set; } = "The {0} field must be a number.";

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly bool Supported = Array.IndexOf(
        [typeof(int), typeof(long), typeof(short), typeof(float), typeof(double), typeof(decimal)], typeof(TValue)) >= 0;

    // class goes on the wrapper; the rest of the host's attributes go on the native input.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "type", "value", "min", "max", "step", "readonly", "disabled", "required", "aria-invalid",
        "aria-describedby", "aria-valuetext", "onchange", "oninput", "data-fl-static",
    };

    private readonly FlFieldBinding _binding;

    public FlSlider() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    // A range has no readonly; read-only is a disabled range that cannot move in any render mode, and a hidden input
    // that posts the value as a read-only text input would.
    private bool Locked => Disabled || ReadOnly;

    private string? ValueTextAttribute => string.IsNullOrWhiteSpace(ValueText) ? null : ValueText;

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private ElementReference _element;

    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Locked, _element, preventScroll);

    // A range never holds text that is not a number; the message is formatted as the framework's InputNumber formats it.
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (FlNumberValue.TryParse(value, out result))
        {
            validationErrorMessage = null;
            return true;
        }
        validationErrorMessage = string.Format(CultureInfo.InvariantCulture, ParsingErrorMessage, DisplayName ?? FieldIdentifier.FieldName);
        return false;
    }

    protected override string? FormatValueAsString(TValue? value) => FlNumberValue.Format(value);

    protected override void OnParametersSet()
    {
        if (!Supported)
        {
            throw new InvalidOperationException(
                $"FlSlider takes int, long, short, float, double or decimal, not '{typeof(TValue)}': a range always holds a value, so it cannot be null.");
        }
        if (Max <= Min)
        {
            throw new InvalidOperationException($"The Max of a FlSlider ({Format(Max)}) must be greater than its Min ({Format(Min)}).");
        }
        if (Step <= 0)
        {
            throw new InvalidOperationException($"The Step of a FlSlider must be greater than zero, not {Format(Step)}.");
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
