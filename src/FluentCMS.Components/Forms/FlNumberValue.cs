using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

namespace FluentCMS.Components;

// The wire format of a number input and a range: invariant, as the framework's InputNumber reads and writes it.
// It reads with NumberStyles.Number for every type, as BindConverter does. Each type is named here, so that a
// trimmed app keeps neither every member of TValue nor a type converter.
internal static class FlNumberValue
{
    internal static string? Format<T>(T? value) => (value as IFormattable)?.ToString(null, CultureInfo.InvariantCulture);

    // Blank text is null for a nullable type and an error for the others.
    internal static bool TryParse<T>(string? text, [MaybeNullWhen(false)] out T result)
    {
        result = default;
        if (string.IsNullOrEmpty(text))
        {
            return default(T) is null;
        }

        Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        object? parsed = type == typeof(int) ? Parse<int>(text)
            : type == typeof(long) ? Parse<long>(text)
            : type == typeof(short) ? Parse<short>(text)
            : type == typeof(float) ? Parse<float>(text)
            : type == typeof(double) ? Parse<double>(text)
            : type == typeof(decimal) ? Parse<decimal>(text)
            : null;
        if (parsed is null)
        {
            return false;
        }
        // A boxed number unboxes to its nullable form as well.
        result = (T)parsed;
        return true;
    }

    private static object? Parse<TNumber>(string text) where TNumber : struct, INumber<TNumber> =>
        TNumber.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out TNumber number) && TNumber.IsFinite(number) ? number : null;
}
