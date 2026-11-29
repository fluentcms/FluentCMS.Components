namespace FluentCMS.Components.Browser.Harness;

// Gallery pages of components declared Static whose markup is the same in every mode, each with a
// *PrerenderTests row that proves the first interactive render equals the prerendered markup. A check
// of their markup, CSS or layout learns nothing new in an interactive mode.
// Declared Static but left out: pagination (links in static, controlled buttons when interactive),
// tag (its remove-and-focus section renders only when interactive) and icon (no prerender test).
public static class StaticPages
{
    private static readonly HashSet<string> Paths =
    [
        "alert", "avatar", "badge", "button", "card", "choices", "date-time", "empty-state", "field",
        "form-post", "number-input", "patterns", "progress", "segmented", "select", "text-area",
        "text-input", "theme-provider",
    ];

    public static bool Contains(string path) => Paths.Contains(path);
}
