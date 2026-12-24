# Combobox

Search a list and choose one option, or several. Without an interactive mode the same value is edited in a native select or a group of checkboxes, and posts under the same name.

- **Components:** `FlCombobox`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** The script of the package opens the list and moves the active option; the options, the filter and the selection are in .NET. In static rendering one choice is a native select, and several are a group of checkboxes under one name, which holds the chosen values that are no option, so a post keeps them. A new value in several choices needs an interactive mode; one choice with typed text is a text input with a `datalist`, whose value posts under the name.

## Examples

### One choice

Type to filter the list. The arrow keys open the list and move through it, Enter chooses, and Escape closes the list; a second Escape clears the text. Focus stays in the input. Tomas is shown but cannot be chosen.

The value is the option's `Value`; the input shows its label. A member that leaves the options stays chosen, with the label it was chosen under, until another one is chosen.

```razor
<FlField Label="Assignee">
    <FlCombobox Options="Members" @bind-Value="_assignee" Placeholder="Choose a member" Clearable />
</FlField>

@code {
    private string? _assignee = "jonas";
    private static readonly FlComboboxOption[] Members =
    [
        new("ada", "Ada Lindqvist") { Note = "Owner" },
        new("jonas", "Jonas Weber") { Note = "Member" },
        new("tomas", "Tomas Berg") { Note = "Member", Disabled = true },
    ];
}
```

### Several choices

Bind an array or a list of strings. The chosen options sit in the box as tags, the list stays open while you choose, and Backspace in the empty input removes the last tag. Each tag has a button named after it.

```razor
<FlField Label="Teams">
    <FlCombobox Options="Teams" @bind-Value="_teams" Placeholder="Add a team" />
</FlField>

@code {
    private string[] _teams = ["design"];
    private static readonly FlComboboxOption[] Teams =
    [
        new("design", "Design") { Group = "Product" },
        new("research", "Research") { Group = "Product" },
        new("support", "Support") { Group = "Operations" },
    ];
}
```

### A new value

With `AllowNew`, several choices also take a text that is no option. The list ends with an option that adds the typed text, after the options that match: Enter still takes the first match, and the arrow keys reach Add as the last option. With no match it is the only option, and Enter adds the text. It is not offered for a text that is chosen already, or that is the value or the label of an option.

The new value is the trimmed text, as it was typed, and arrives in the bound value like any other; the host stores it, folds its case or refuses it. A comma is part of the text: to take a pasted list, bind with `@bind-Value:get` and `@bind-Value:set` and split each new value in the setter. The length of one value is the `maxlength` of the input; the number of values is the host's validation.

A new value needs an interactive mode. In static rendering this is the group of checkboxes, which also lists the chosen values that are no option (here Launch), so a post keeps them and can remove them.

```razor
<FlField Label="Labels">
    <FlCombobox Options="Labels" @bind-Value="_labels" Placeholder="Add a label" AllowNew maxlength="40" />
</FlField>

@code {
    private List<string> _labels = ["Urgent", "Launch"];
    private static readonly FlComboboxOption[] Labels =
    [
        new("Urgent", "Urgent"),
        new("Billing", "Billing"),
        new("Customer", "Customer"),
    ];
}
```

### Typed text

With `AllowNew`, one choice also takes typed text: the text is the value, and the options are suggestions. The value follows the text as it is typed, so a help line can answer it. A text that is the value or the label of an option is that option's value. No suggestion is active until an arrow key moves to one, so Enter with the list open closes it and keeps the text; Enter on a suggestion takes it. Leaving the input keeps the text, and an empty text is no value.

In a modal dialog the list opens in the top layer above the dialog, under the box or above it where there is no room below, and may reach past the dialog's edge. Escape closes the list, then clears the text, and only then closes the dialog. A press elsewhere in the dialog closes the list; a press on the backdrop closes the list and the dialog.

In static rendering this is a text input whose value posts under the name, with the options as the native suggestions of a `datalist`.

```razor
<FlField Label="Permission" Help="@Help">
    <FlCombobox Options="Permissions" @bind-Value="_scope" Placeholder="A name or a pattern" AllowNew />
</FlField>

@code {
    private string? _scope = "media.*";
    private string Help => $"Permissions that match: {Matching(_scope)}";
    private static readonly FlComboboxOption[] Permissions =
    [
        new("media.read", "media.read") { Note = "See files" },
        new("media.write", "media.write") { Note = "Upload and edit files" },
        new("pages.read", "pages.read") { Note = "See pages" },
    ];

    private static int Matching(string? scope) => Permissions.Count(permission => scope is not null
        && (scope.EndsWith('*') ? permission.Value.StartsWith(scope[..^1], StringComparison.Ordinal) : permission.Value == scope));
}
```

### Search

With `Search`, the list for a typed text comes from the host. `Options` are what the list offers before anything is typed, and what the static form offers. This sample answers a text of one letter slowly and ignores cancellation, so type `p` `r` quickly: the answer for “p” arrives last and is dropped.

```razor
<FlCombobox Options="Suggested" Search="FindAsync" @bind-Value="_reviewer" aria-label="Reviewer" />

@code {
    private string? _reviewer;
    private static readonly FlComboboxOption[] Suggested = [new("ada", "Ada Lindqvist"), new("jonas", "Jonas Weber")];
    private static readonly Member[] Workspace =
    [
        new("ada", "Ada Lindqvist"), new("jonas", "Jonas Weber"), new("priya", "Priya Nair"),
        new("pavel", "Pavel Novak"), new("pia", "Pia Strand"),
    ];

    // Stands in for a slow server. One letter is answered late and ignores the cancellation: its answer is dropped.
    private static async ValueTask<IReadOnlyList<FlComboboxOption>> FindAsync(string text, CancellationToken cancellation)
    {
        await Task.Delay(text.Length == 1 ? 2000 : 300, text.Length == 1 ? CancellationToken.None : cancellation);
        return [.. Workspace.Where(member => member.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            .Select(member => new FlComboboxOption(member.Id, member.Name))];
    }

    private sealed record Member(string Id, string Name);
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value / ValueChanged / ValueExpression` | `TValue` | | Use `@bind-Value`. A `string` is one choice; `string[]`, `List<string>` or an interface of it, such as `IReadOnlyList<string>`, is several. The values are option values. |
| `Options` | `IReadOnlyList<FlComboboxOption>` | `empty` | The choices: a unique nonempty `Value`, a `Label`, and optional `Note`, `Group` and `Disabled`. Consecutive options of one group are listed under its name. They are also the choices of the static form. |
| `Search` | `Func<string, CancellationToken, ValueTask<IReadOnlyList<FlComboboxOption>>>?` | `null` | Returns the options for a typed text. Without it the text filters the labels of `Options`. Only the answer to the latest text is shown; the token is cancelled when a newer text replaces it. What it throws for the latest text is a failed search. |
| `OnSearchError` | `EventCallback<Exception>` | `none` | A search of the latest text that failed: it threw, or returned options that cannot be told apart. The list says that the search failed, and the next text searches again; what more to do with the exception, such as a log entry, is the host's. The failure of a search that a newer text replaced is not reported. |
| `Placeholder` | `string?` | `null` | Shown in the empty input. In the static select it is the text of the empty choice. |
| `EmptyText` | `string?` | `No option matches.` | What the list says when it has no option. With `AllowNew` and no `Options` the list says it before anything is typed, so a host may say there what to type. |
| `LoadingText` | `string?` | `Searching…` | What the list says while a search is running. |
| `Clearable` | `bool` | `false` | Adds the clear action of one choice, and keeps the empty choice in the static select. |
| `AllowNew` | `bool` | `false` | With several choices, offers a typed text that is no option as the last option, and adds the trimmed text to the value when it is chosen; this needs an interactive mode. With one choice, the trimmed text is the value and the options are suggestions; in static rendering it is a text input with a `datalist`. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `ReadOnly` | `bool` | `false` | The value is shown and posted, and cannot be changed. |
| `Disabled` | `bool` | `false` | The value is shown, and is not posted. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the input of the combobox. It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | An `id`, a `name`, and label and description references go to the input, the select or the group of checkboxes. A host `name` wins; your class goes on the box. Outside a field, give an `id` or an `aria-label`. A `form` goes on every input that posts the value, the hidden ones too. |

## Keyboard and ARIA

- **ARIA and keys.** The combobox pattern with a list box popup and list autocomplete: `aria-expanded`, `aria-controls`, `aria-autocomplete="list"` and `aria-activedescendant` on the input; `aria-selected` on each option; `aria-multiselectable` on the list of several choices; `aria-busy` while a search runs. Arrow down and up open the list and move, skipping options that are off; Enter chooses; Escape closes, then clears the text; Backspace in the empty input removes the last tag. With `AllowNew`, the option that adds the typed text is one more `role="option"`, the last of the list, named Add and the text, which stands in a `bdi`; the keys reach it as any option. One choice with `AllowNew` is list autocomplete with manual selection: no option is active after typing, and Enter with no active option closes the list and keeps the text.

## Spec

- **Element.** A box around the tags and an `input` with `role="combobox"`, one or two buttons, and a manual popover that holds the `listbox`, its options and groups, and a status. One hidden input per chosen value carries the name. The label of a tag has `dir="auto"`, so that a value in the other direction is cut at its own end.
- **Classes.** fl-combobox, fl-combobox--s, fl-combobox--l; parts fl-combobox__box, \_\_values, \_\_input, \_\_tag, \_\_tag-label, \_\_remove, \_\_action, \_\_popover, \_\_list, \_\_group, \_\_group-label, \_\_option, \_\_option--new, \_\_option-label, \_\_option-note, \_\_check and \_\_status. The static forms use fl-select, fl-input and fl-checkbox.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlCombobox binds a string for one choice, or string[] or a list of strings for several.
- Clearable is for one choice; several choices are removed by their tags.
- A FlCombobox outside a FlField needs an id, or a nonblank aria-label or aria-labelledby.
- FlCombobox option values must be unique and not empty.
- FlCombobox option and group labels must not be blank.
- FlCombobox sets its value from its options, not from text. (`NotSupportedException`)

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
