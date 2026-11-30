namespace Gallery.Client;

// Bare: the page draws its own frame, with its header and main region, in place of the header and main region of the gallery.
public sealed record GalleryPageInfo(string Path, string Title, bool Bare = false);

// The list of pages in the header. A new page adds its line here; the path is its @page route without the slash.
public static class GalleryPages
{
    public static readonly IReadOnlyList<GalleryPageInfo> All =
    [
        new("", "Start"),
        new("icon", "Icon"),
        new("button", "Button"),
        new("split-button", "Split button"),
        new("menu", "Menu"),
        new("badge", "Badge"),
        new("tag", "Tag"),
        new("avatar", "Avatar"),
        new("card", "Card"),
        new("alert", "Alert"),
        new("dialog", "Dialog"),
        new("toast", "Toast"),
        new("command-palette", "Command palette"),
        new("empty-state", "Empty state"),
        new("progress", "Progress"),
        new("navigation", "Navigation"),
        new("app-shell", "App shell", Bare: true),
        new("breadcrumb", "Breadcrumb"),
        new("disclosure", "Disclosure"),
        new("table", "Table"),
        new("pagination", "Pagination"),
        new("tree", "Tree"),
        new("sortable-list", "Sortable list"),
        new("tabs", "Tabs"),
        new("field", "Field"),
        new("text-input", "Text input"),
        new("text-area", "Text area"),
        new("number-input", "Number input"),
        new("select", "Select"),
        new("combobox", "Combobox"),
        new("file-drop-zone", "File drop zone"),
        new("choices", "Checkbox, radio and switch"),
        new("segmented", "Segmented"),
        new("date-time", "Date and time"),
        new("form-post", "Form submission"),
        new("focus", "Focus"),
        new("editing-culture", "Editing culture"),
        new("dashboard", "Dashboard", Bare: true),
        new("content-list", "Content list", Bare: true),
        new("content-list/entry", "Entry editor", Bare: true),
        new("settings", "Site settings", Bare: true),
        new("search", "Search results", Bare: true),
        new("tokens", "Tokens"),
        new("theme-provider", "Theme provider"),
        new("patterns", "Patterns"),
        new("texts", "Texts"),
        new("render-modes", "Render modes"),
        new("overlays", "Overlays"),
        new("drawer", "Drawer"),
        new("popover", "Popover"),
        new("tooltip", "Tooltip"),
        new("script", "Script"),
    ];
}
