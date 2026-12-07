using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

// What a capture of a route frames.
public enum Framing
{
    // Each demo of a gallery page by itself, so that the header of the gallery, the prose and the
    // tables of a page are in no baseline.
    Demos,

    // The whole main region of a gallery page, for a page whose specimens are not in demos.
    Main,

    // The window as it opens, for a page that is a shell of its own or a standalone page.
    Window,

    // A reference screen: the window as it opens, and its main region in full without the frame.
    Screen,
}

// The test class that captures a route. Classes run side by side, so the groups also keep the job short.
public enum VisualGroup
{
    Foundations,
    Forms,
    Content,
    Layout,
    Overlays,
    Screens,
}

// A route of the gallery and its heading, which a capture checks to prove it is of that route. The
// first mode is captured in every appearance, a further mode in light alone. The state tables of a page
// of demos are captured in forced colours a second time, in the wide window.
public sealed record VisualRoute(VisualGroup Group, string Path, string Heading, Framing Framing, params RenderMode[] Modes)
{
    public string Folder => Path.Length == 0 ? "start" : Path.Replace('/', '-');
}

// Every route in the header of the gallery is here, as a route with baselines or as one left out with
// its reason: InventoryTests fails for a page that is in neither list.
public static class VisualInventory
{
    private static readonly RenderMode[] Static = [RenderMode.Static];

    // A component declared Interactive draws other markup where the page is interactive.
    private static readonly RenderMode[] StaticAndServer = [RenderMode.Static, RenderMode.Server];

    // A screen is used where the page is interactive, and its static rendering is the fallback.
    private static readonly RenderMode[] ServerAndStatic = [RenderMode.Server, RenderMode.Static];

    public static readonly IReadOnlyList<VisualRoute> Routes =
    [
        new(VisualGroup.Foundations, "icon", "Icon", Framing.Demos, Static),
        new(VisualGroup.Foundations, "button", "Button", Framing.Demos, Static),
        new(VisualGroup.Foundations, "split-button", "Split button", Framing.Demos, Static),
        new(VisualGroup.Overlays, "menu", "Menu", Framing.Demos, Static),
        new(VisualGroup.Foundations, "badge", "Badge", Framing.Demos, Static),
        new(VisualGroup.Foundations, "tag", "Tag", Framing.Demos, Static),
        new(VisualGroup.Foundations, "avatar", "Avatar", Framing.Demos, Static),
        new(VisualGroup.Content, "card", "Card", Framing.Demos, Static),
        new(VisualGroup.Content, "alert", "Alert", Framing.Demos, Static),
        new(VisualGroup.Overlays, "dialog", "Dialog", Framing.Demos, Static),
        new(VisualGroup.Overlays, "command-palette", "Command palette", Framing.Demos, StaticAndServer),
        new(VisualGroup.Content, "toast", "Toast", Framing.Demos, StaticAndServer),
        new(VisualGroup.Content, "empty-state", "Empty state", Framing.Demos, Static),
        new(VisualGroup.Content, "empty-state/only", "Page not found", Framing.Window, Static),
        new(VisualGroup.Content, "progress", "Progress", Framing.Demos, Static),
        new(VisualGroup.Layout, "navigation", "Navigation", Framing.Demos, Static),
        new(VisualGroup.Layout, "app-shell", "App shell", Framing.Window, Static),
        new(VisualGroup.Layout, "app-shell/no-navigation", "You are not in a workspace yet", Framing.Window, Static),
        new(VisualGroup.Layout, "standalone", "Sign in", Framing.Window, Static),
        new(VisualGroup.Layout, "standalone/message", "Your session has ended", Framing.Window, Static),
        new(VisualGroup.Layout, "breadcrumb", "Breadcrumb", Framing.Demos, Static),
        new(VisualGroup.Layout, "disclosure", "Disclosure", Framing.Demos, Static),
        new(VisualGroup.Content, "table", "Table", Framing.Demos, StaticAndServer),
        new(VisualGroup.Content, "pagination", "Pagination", Framing.Demos, Static),
        new(VisualGroup.Content, "tree", "Tree", Framing.Demos, StaticAndServer),
        new(VisualGroup.Content, "sortable-list", "Sortable list", Framing.Demos, StaticAndServer),
        new(VisualGroup.Layout, "tabs", "Tabs", Framing.Demos, Static),
        new(VisualGroup.Forms, "field", "Field", Framing.Demos, Static),
        new(VisualGroup.Forms, "text-input", "Text input", Framing.Demos, Static),
        new(VisualGroup.Forms, "text-area", "Text area", Framing.Demos, Static),
        new(VisualGroup.Forms, "number-input", "Number input", Framing.Demos, Static),
        new(VisualGroup.Forms, "slider", "Slider", Framing.Demos, Static),
        new(VisualGroup.Forms, "select", "Select", Framing.Demos, Static),
        new(VisualGroup.Forms, "combobox", "Combobox", Framing.Demos, StaticAndServer),
        new(VisualGroup.Forms, "file-drop-zone", "File drop zone", Framing.Demos, StaticAndServer),
        new(VisualGroup.Forms, "choices", "Checkbox, radio and switch", Framing.Demos, Static),
        new(VisualGroup.Forms, "checkbox-grid", "Checkbox grid", Framing.Demos, Static),
        new(VisualGroup.Forms, "segmented", "Segmented", Framing.Demos, Static),
        new(VisualGroup.Forms, "date-time", "Date and time", Framing.Demos, Static),
        new(VisualGroup.Forms, "form-post", "Form submission", Framing.Demos, Static),
        new(VisualGroup.Forms, "problem-summary", "Problem summary", Framing.Demos, Static),
        new(VisualGroup.Screens, "dashboard", "Good morning, Elena", Framing.Screen, ServerAndStatic),
        new(VisualGroup.Screens, "content-list", "Articles", Framing.Screen, ServerAndStatic),
        new(VisualGroup.Screens, "content-list/entry", "What's new in the spring release", Framing.Screen, ServerAndStatic),
        new(VisualGroup.Screens, "settings", "Site settings", Framing.Screen, ServerAndStatic),
        new(VisualGroup.Screens, "search", "Search", Framing.Screen, ServerAndStatic),
        new(VisualGroup.Foundations, "tokens", "Tokens", Framing.Main, Static),
        new(VisualGroup.Foundations, "theme-provider", "Theme provider", Framing.Demos, Static),
        new(VisualGroup.Foundations, "patterns", "CSS patterns", Framing.Demos, Static),
        new(VisualGroup.Foundations, "render-modes", "Render modes", Framing.Demos, Static),
        new(VisualGroup.Overlays, "overlays", "Overlays", Framing.Demos, Static),
        new(VisualGroup.Overlays, "drawer", "Drawer", Framing.Demos, Static),
        new(VisualGroup.Overlays, "popover", "Popover", Framing.Demos, Static),
        new(VisualGroup.Overlays, "tooltip", "Tooltip", Framing.Demos, Static),
        new(VisualGroup.Foundations, "script", "Script", Framing.Demos, Static),
    ];

    public static readonly IReadOnlyDictionary<string, string> LeftOut = new Dictionary<string, string>
    {
        [""] = "The start page is prose and links, with no specimen.",
        ["texts"] = "The texts page is a table of words, with no specimen.",
        ["editing-culture"] = "The editing-culture page is a recipe for parsing; its fields are drawn on the field and text input pages.",
        ["focus"] = "The focus page shows where a host moves focus; its controls are drawn on their own pages.",
    };

    public static VisualRoute Route(string path) => Routes.Single(route => route.Path == path);

    public static IEnumerable<(VisualRoute Route, RenderMode Mode, Appearance Appearance)> Captures(VisualGroup captured) =>
        from route in Routes
        where route.Group == captured
        from mode in route.Modes
        from appearance in mode != route.Modes[0] ? [Appearance.Light]
            : route.Framing == Framing.Demos ? [.. Appearance.All, Appearance.ForcedStates]
            : Appearance.All
        select (route, mode, appearance);
}
