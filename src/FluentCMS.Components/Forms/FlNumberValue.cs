using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FluentCMS.Components;

// The wire format of a number input and a range: invariant, as the framework's InputNumber reads and writes it.
// It reads with NumberStyles.Number for every type, as BindConverter does. Each type is named here, so that a trimmed app keeps neither every member of TValue nor a type converter.
internal static class FlNumberValue
{
    internal static string? Format<T>(T? value) => value switch
    {
        int number => number.ToString(CultureInfo.InvariantCulture),
        long number => number.ToString(CultureInfo.InvariantCulture),
        short number => number.ToString(CultureInfo.InvariantCulture),
        float number => number.ToString(CultureInfo.InvariantCulture),
        double number => number.ToString(CultureInfo.InvariantCulture),
        decimal number => number.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    // Blank text is null for a nullable type and an error for the others.
    internal static bool TryParse<T>(string? text, [MaybeNullWhen(false)] out T result)
    {
        result = default;
        if (string.IsNullOrEmpty(text))
        {
            return default(T) is null;
        }

        Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        CultureInfo culture = CultureInfo.InvariantCulture;
        object? parsed = null;
        if (type == typeof(int))
        {
            parsed = int.TryParse(text, NumberStyles.Number, culture, out int number) ? number : null;
        }
        else if (type == typeof(long))
        {
            parsed = long.TryParse(text, NumberStyles.Number, culture, out long number) ? number : null;
        }
        else if (type == typeof(short))
        {
            parsed = short.TryParse(text, NumberStyles.Number, culture, out short number) ? number : null;
        }
        else if (type == typeof(float))
        {
            parsed = float.TryParse(text, NumberStyles.Number, culture, out float number) && float.IsFinite(number) ? number : null;
        }
        else if (type == typeof(double))
        {
            parsed = double.TryParse(text, NumberStyles.Number, culture, out double number) && double.IsFinite(number) ? number : null;
        }
        else if (type == typeof(decimal))
        {
            parsed = decimal.TryParse(text, NumberStyles.Number, culture, out decimal number) ? number : null;
        }

        if (parsed is null)
        {
            return false;
        }
        // A boxed number unboxes to its nullable form as well.
        result = (T)parsed;
        return true;
    }
}
