using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlTimeInput<TValue> : IFlFieldControl
{
    [Parameter] public TimeOnly? Min { get; set; }
    [Parameter] public TimeOnly? Max { get; set; }
    [Parameter] public int? Step { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [CascadingParameter] private FlFieldContext? Field { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(FlTemporalValue.OwnedAttributes, StringComparer.OrdinalIgnoreCase) { "step" };
    private readonly FlFieldBinding _field;

    public FlTimeInput() => _field = new(this);

    string? IFlFieldControl.Id => _field.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _field.Refresh(StateHasChanged);

    // Keep the string binder rather than Razor's automatic typed binder for a literal input type.
    private const string NativeType = "time";
    private string? Name => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? StepValue => Step?.ToString(CultureInfo.InvariantCulture);

    private static string? Limit(TimeOnly? limit) => limit is TimeOnly value ? FlTemporalValue.Format(value) : null;

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        if (FlTemporalValue.TypeOf<TValue>() != typeof(TimeOnly))
        {
            throw new InvalidOperationException("FlTimeInput requires TimeOnly or TimeOnly?.");
        }
        if (Step is <= 0)
        {
            throw new InvalidOperationException("FlTimeInput Step must be a positive number of seconds.");
        }
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        _field.Update(Field, FieldIdentifier, AdditionalAttributes, Services);
    }

    protected override string FormatValueAsString(TValue? value) => FlTemporalValue.Format(value);

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (FlTemporalValue.TryParse(value, out result))
        {
            validationErrorMessage = null;
            return true;
        }
        validationErrorMessage = Services.GetText(FlText.TimeInputInvalid, DisplayName ?? Field?.Label ?? FieldIdentifier.FieldName);
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _field.Dispose(Services);
        }
        base.Dispose(disposing);
    }
}
