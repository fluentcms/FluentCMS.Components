using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components;

internal static class FlTextExtensions
{
    [SuppressMessage("Globalization", "CA1305", Justification = "Placeholders in library text follow the UI culture, even when the data culture differs.")]
    internal static string GetText(this IServiceProvider services, FlText text, params object?[] arguments)
    {
        string template = services.GetService<IFlTextProvider>()?.GetText(text) ?? EnglishTextProvider.Instance.GetText(text);
        return arguments.Length == 0 ? template : string.Format(CultureInfo.CurrentUICulture, template, arguments);
    }

    // For a text whose argument is drawn as markup of its own. The text is formatted as every other one, so escaped
    // braces, a format and a translation that leaves the place out read as they would there; Before, the argument
    // and After together are always what GetText gives. Placed is false where the text has no place for it.
    internal static (string Before, string After, bool Placed) GetTextAround(this IServiceProvider services, FlText text, string argument)
    {
        const string Place = "";
        string marked = services.GetText(text, Place);
        int at = marked.IndexOf(Place, StringComparison.Ordinal);
        return at < 0
            ? (marked, "", false)
            : (marked[..at], marked[(at + Place.Length)..].Replace(Place, argument, StringComparison.Ordinal), true);
    }
}
