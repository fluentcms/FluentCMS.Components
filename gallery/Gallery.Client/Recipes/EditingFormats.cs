using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Gallery.Client.Recipes;

// A recipe, not part of the library: the formats an application edits dates, times and numbers in, taken from the
// culture a person chose for their account rather than from the browser or the language of the interface. A host
// copies it and adapts the messages. It reads one explicit pattern per kind and never falls back to another culture,
// so a text that means something else elsewhere is refused instead of read another way.
public sealed class EditingFormats
{
    private static readonly DateOnly SampleDate = new(2026, 12, 31);
    private static readonly TimeOnly SampleTime = new(14, 5);
    private const decimal SampleNumber = 1234.5m;
    private const NumberStyles Decimal = NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    private readonly string[] _dates;
    private readonly string[] _times;

    public EditingFormats(CultureInfo culture)
    {
        Culture = culture;
        DateTimeFormatInfo formats = culture.DateTimeFormat;
        // Two digits for the day and the month and four for the year, in the culture's order, so the hint is unambiguous.
        DatePattern = Padded(formats.ShortDatePattern);
        _dates = [.. new[] { DatePattern, formats.ShortDatePattern }.Select(Spaced)];
        TimePattern = formats.ShortTimePattern;
        _times = [.. new[] { TimePattern, Padded(TimePattern) }.Select(Spaced)];
    }

    public CultureInfo Culture { get; }

    public string DatePattern { get; }

    public string TimePattern { get; }

    public string DateExample => FormatDate(SampleDate);

    public string TimeExample => FormatTime(SampleTime);

    public string NumberExample => FormatNumber(SampleNumber);

    public string FormatDate(DateOnly value) => value.ToString(DatePattern, Culture);

    public string FormatTime(TimeOnly value) => value.ToString(TimePattern, Culture);

    // No group separators: "1 234,5" reads well, but a typed one is easy to confuse with a decimal mark elsewhere.
    public string FormatNumber(decimal value) => value.ToString("0.############################", Culture);

    public bool TryParseDate(string? text, out DateOnly value) =>
        DateOnly.TryParseExact(Spaced(text?.Trim()), _dates, Culture, DateTimeStyles.None, out value);

    public bool TryParseTime(string? text, out TimeOnly value) =>
        TimeOnly.TryParseExact(Spaced(text?.Trim()), _times, Culture, DateTimeStyles.None, out value);

    // A group separator is refused rather than skipped: "1,5" is one and a half in French and fifteen in English.
    public bool TryParseNumber(string? text, out decimal value)
    {
        value = default;
        string group = Culture.NumberFormat.NumberGroupSeparator;
        if (string.IsNullOrWhiteSpace(text) || (group.Length > 0 && text.Contains(group, StringComparison.Ordinal))
            || (group == "\u202F" && text.Contains('\u00A0', StringComparison.Ordinal)))
        {
            return false;
        }
        return decimal.TryParse(text, Decimal, Culture, out value);
    }

    // The value that goes to storage or to an API is invariant, whatever the person typed.
    public static string Invariant(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Invariant(TimeOnly value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Invariant(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    public static bool TryGet(string? name, [NotNullWhen(true)] out EditingFormats? formats)
    {
        formats = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }
        try
        {
            formats = new EditingFormats(CultureInfo.GetCultureInfo(name, predefinedOnly: true));
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    // A culture may put a no-break space before "PM" that nobody types; any space reads as a space.
    private static string Spaced(string? text) => (text ?? "").Replace('\u202F', ' ').Replace('\u00A0', ' ');

    private static string Padded(string pattern)
    {
        var padded = new System.Text.StringBuilder(pattern.Length + 4);
        for (int at = 0; at < pattern.Length; at++)
        {
            char letter = pattern[at];
            int run = 1;
            while (at + run < pattern.Length && pattern[at + run] == letter)
            {
                run++;
            }
            int width = letter switch
            {
                'd' or 'M' or 'H' or 'h' or 'm' when run < 2 => 2,
                'y' when run < 4 => 4,
                _ => run,
            };
            padded.Append(letter, width);
            at += run - 1;
        }
        return padded.ToString();
    }
}
