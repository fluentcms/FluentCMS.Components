using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlDateInput<TValue> : IFlFieldControl
{
    [Parameter] public bool WithTime { get; set; }
    [Parameter] public DateTime? Min { get; set; }
    [Parameter] public DateTime? Max { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [CascadingParameter] private FlFieldContext? Field { get; set; }

    private readonly FlFieldBinding _field;

    public FlDateInput() => _field = new(this);

    string? IFlFieldControl.Id => _field.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _field.Refresh(StateHasChanged);

    private string? Name => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    private string? Limit(DateTime? limit) => limit is not DateTime value ? null
        : WithTime ? FlTemporalValue.Format(value) : FlTemporalValue.Format(DateOnly.FromDateTime(value));

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        Type expected = WithTime ? typeof(DateTime) : typeof(DateOnly);
        if (FlTemporalValue.TypeOf<TValue>() != expected)
        {
            throw new InvalidOperationException($"FlDateInput requires {expected.Name} or {expected.Name}? when WithTime is {WithTime}.");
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
        validationErrorMessage = Services.GetText(WithTime ? FlText.DateInputInvalidDateTime : FlText.DateInputInvalid, DisplayName ?? Field?.Label ?? FieldIdentifier.FieldName);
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
