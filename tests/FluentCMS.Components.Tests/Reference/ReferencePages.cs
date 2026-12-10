namespace FluentCMS.Components.Tests.Reference;

// A page of the gallery that documents components: the file of the reference it becomes, the components it covers and
// the guides that go with it, and how many of its examples it keeps. A page that documents no component, such as a reference screen, is not listed.
internal sealed record ReferencePage(string Route, string File, string[] Components, string[]? Sources = null, string[]? Guides = null, int Examples = 3);

internal static class ReferencePages
{
    private static readonly string[] Forms = ["forms"];

    public static readonly IReadOnlyList<ReferencePage> All =
    [
        new("button", "button", ["FlButton"]),
        new("split-button", "split-button", ["FlSplitButton"]),
        new("menu", "menu", ["FlMenu", "FlMenuItem", "FlMenuGroup", "FlMenuSeparator"]),
        new("icon", "icon", ["FlIcon"]),
        new("badge", "badge", ["FlBadge"]),
        new("tag", "tag", ["FlTag"]),
        new("avatar", "avatar", ["FlAvatar"]),
        new("card", "card", ["FlCard"], Examples: 5),
        new("alert", "alert", ["FlAlert"]),
        new("dialog", "dialog", ["FlDialog"]),
        new("drawer", "drawer", ["FlDrawer"]),
        new("popover", "popover", ["FlPopover"]),
        new("tooltip", "tooltip", ["FlTooltip"]),
        new("toast", "toast", ["FlToastRegion"], Sources: ["FlToastService"], Examples: 4),
        new("command-palette", "command-palette", ["FlCommandPalette"]),
        new("empty-state", "empty-state", ["FlEmptyState"], Examples: 5),
        new("progress", "progress", ["FlProgress"]),
        new("app-shell", "app-shell", ["FlAppShell"]),
        new("navigation", "navigation", ["FlNavigation", "FlNavigationSection", "FlNavigationLink"]),
        new("breadcrumb", "breadcrumb", ["FlBreadcrumb"]),
        new("disclosure", "disclosure", ["FlDisclosure"]),
        new("tabs", "tabs", ["FlTabs", "FlTab"], Examples: 5),
        new("table", "table", ["FlTable"], Examples: 5),
        new("pagination", "pagination", ["FlPagination"]),
        new("tree", "tree", ["FlTree"]),
        new("sortable-list", "sortable-list", ["FlSortableList"], Examples: 5),
        new("field", "field", ["FlField"], Guides: Forms, Examples: 6),
        new("text-input", "text-input", ["FlTextInput"], Guides: Forms, Examples: 4),
        new("text-area", "text-area", ["FlTextArea"], Guides: Forms),
        new("number-input", "number-input", ["FlNumberInput"], Guides: Forms),
        new("slider", "slider", ["FlSlider"], Guides: Forms),
        new("select", "select", ["FlSelect"], Guides: Forms),
        new("combobox", "combobox", ["FlCombobox"], Guides: Forms, Examples: 5),
        new("file-drop-zone", "file-drop-zone", ["FlFileDropZone", "FlFileList"], Guides: Forms, Examples: 4),
        new("choices", "checkbox-radio-switch", ["FlCheckbox", "FlRadioGroup", "FlSwitch"], Guides: Forms),
        new("checkbox-grid", "checkbox-grid", ["FlCheckboxGrid"], Guides: Forms),
        new("segmented", "segmented", ["FlSegmented"], Guides: Forms, Examples: 4),
        new("date-time", "date-time", ["FlDateInput", "FlTimeInput"], Guides: Forms),
        new("problem-summary", "problem-summary", ["FlProblemSummary"], Guides: Forms),
        new("theme-provider", "theme-provider", ["FlThemeProvider"], Guides: ["theming"]),
    ];
}
