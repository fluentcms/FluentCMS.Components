using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlDateInput<TValue>
{
    [Parameter] public bool WithTime { get; set; }
    [Parameter] public string? Min { get; set; }
    [Parameter] public string? Max { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private string? Name => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    protected override void OnParametersSet()
    {
        Type expected = WithTime ? typeof(DateTime) : typeof(DateOnly);
        if (FlTemporalValue.TypeOf<TValue>() != expected)
        {
            throw new InvalidOperationException($"FlDateInput requires {expected.Name} or {expected.Name}? when WithTime is {WithTime}.");
        }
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
        validationErrorMessage = Services.GetText(WithTime ? FlText.InvalidDateTime : FlText.InvalidDate, DisplayName ?? FieldIdentifier.FieldName);
        return false;
    }
}
