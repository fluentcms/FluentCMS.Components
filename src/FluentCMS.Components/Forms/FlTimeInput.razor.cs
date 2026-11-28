using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlTimeInput<TValue>
{
    [Parameter] public string? Min { get; set; }
    [Parameter] public string? Max { get; set; }
    [Parameter] public int? Step { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    // Keep the string binder rather than Razor's automatic typed binder for a literal input type.
    private const string NativeType = "time";
    private string? Name => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? StepValue => Step?.ToString(CultureInfo.InvariantCulture);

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
        validationErrorMessage = Services.GetText(FlText.InvalidTime, DisplayName ?? FieldIdentifier.FieldName);
        return false;
    }
}
