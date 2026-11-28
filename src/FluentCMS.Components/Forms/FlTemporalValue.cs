using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FluentCMS.Components;

internal static class FlTemporalValue
{
    internal static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "id", "name", "value", "min", "max", "readonly", "disabled", "required", "aria-invalid", "aria-describedby", "onchange",
    };

    private const string Date = "yyyy-MM-dd";
    private const string LocalDateTime = "yyyy-MM-dd'T'";
    private const string Minutes = "HH:mm";
    private const string Seconds = "HH:mm:ss";
    private static readonly string[] TimeFormats = [Minutes, Seconds, Seconds + ".f", Seconds + ".ff", Seconds + ".fff"];
    private static readonly string[] LocalFormats = [.. TimeFormats.Select(format => LocalDateTime + format)];

    internal static Type TypeOf<T>() => Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

    internal static string Format<T>(T? value) => value switch
    {
        DateOnly date => date.ToString(Date, CultureInfo.InvariantCulture),
        DateTime local => local.ToString(LocalDateTime, CultureInfo.InvariantCulture) + FormatTime(TimeOnly.FromDateTime(local)),
        TimeOnly time => FormatTime(time),
        _ => "",
    };

    private static string FormatTime(TimeOnly time) => time.Millisecond != 0
        ? time.ToString(Seconds + ".fff", CultureInfo.InvariantCulture).TrimEnd('0')
        : time.ToString(time.Second == 0 ? Minutes : Seconds, CultureInfo.InvariantCulture);

    internal static bool TryParse<T>(string? text, [MaybeNullWhen(false)] out T result)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        Type type = TypeOf<T>();
        object? value = null;
        if (type == typeof(DateOnly) && DateOnly.TryParseExact(text, Date, culture, DateTimeStyles.None, out DateOnly date))
        {
            value = date;
        }
        else if (type == typeof(DateTime) && DateTime.TryParseExact(text, LocalFormats, culture, DateTimeStyles.None, out DateTime local))
        {
            // The input has no time zone. Keep its fields, not an instant inferred from the host.
            value = local;
        }
        else if (type == typeof(TimeOnly) && TimeOnly.TryParseExact(text, TimeFormats, culture, DateTimeStyles.None, out TimeOnly time))
        {
            value = time;
        }
        if (value is T parsed)
        {
            result = parsed;
            return true;
        }
        result = default;
        return false;
    }

    internal static string BoxClass(string kind, FlSize size) => size switch
    {
        FlSize.Small => $"fl-input {kind} fl-input--s",
        FlSize.Large => $"fl-input {kind} fl-input--l",
        _ => $"fl-input {kind}",
    };
}
