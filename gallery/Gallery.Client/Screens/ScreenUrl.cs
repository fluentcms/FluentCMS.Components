using System.Web;

namespace Gallery.Client.Screens;

// The state of a reference screen is its address, so that a link, a native form and an interactive handler all reach
// the same result. This writes an address of the gallery from the one in view with some of its query changed.
public static class ScreenUrl
{
    // What every link of the frame keeps: the appearance of the gallery, the rail and the content locale.
    public static readonly IReadOnlyList<string> FrameKeys = ["theme", "density", "dir", "rail", "locale"];

    // An address of a screen that keeps the frame as it is and nothing else.
    public static string Frame(string uri, string page, params (string Key, string? Value)[] changes) => Keep(uri, page, FrameKeys, changes);

    // A null value takes the key out. The keys that stay keep their order, and new ones go to the end.
    public static string With(string uri, string page, params (string Key, string? Value)[] changes)
    {
        var query = HttpUtility.ParseQueryString(new Uri(uri).Query);
        List<KeyValuePair<string, string>> parts = [];
        foreach (string? key in query.AllKeys)
        {
            if (key is null || changes.Any(change => change.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            foreach (string value in query.GetValues(key) ?? [])
            {
                parts.Add(new(key, value));
            }
        }
        foreach ((string key, string? value) in changes)
        {
            if (value is not null)
            {
                parts.Add(new(key, value));
            }
        }
        return Write(page, parts);
    }

    // Only the named keys of the address in view, for a link that starts a view of the page again.
    public static string Keep(string uri, string page, IEnumerable<string> keys, params (string Key, string? Value)[] changes)
    {
        var query = HttpUtility.ParseQueryString(new Uri(uri).Query);
        List<KeyValuePair<string, string>> parts = [];
        foreach (string key in keys)
        {
            if (query[key] is { Length: > 0 } value && !changes.Any(change => change.Key == key))
            {
                parts.Add(new(key, value));
            }
        }
        foreach ((string key, string? value) in changes)
        {
            if (value is not null)
            {
                parts.Add(new(key, value));
            }
        }
        return Write(page, parts);
    }

    private static string Write(string page, List<KeyValuePair<string, string>> parts) => parts.Count == 0 ? page
        : page + "?" + string.Join('&', parts.Select(part => $"{Uri.EscapeDataString(part.Key)}={Uri.EscapeDataString(part.Value)}"));
}
