# Command palette

A search over the page that finds a place or a command by name. It is a second way to something the page already reaches, for people who keep their hands on the keyboard. Without an interactive mode it is a search form that sends its text to a page of results.

- **Components:** `FlCommandPalette`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** The script of the package opens the palette on its shortcut, moves the active result and keeps focus in the box; the items, the filter and the results of a search are in .NET. In static rendering it is a search form in the same dialog.

## Examples

### Palette

Press `Ctrl` `K` anywhere on this page, or the button. The palette opens as a modal dialog with focus in its search box and the first result active. Type to filter; the arrow keys move the active result, around the ends, while focus stays in the box; Enter runs it. Escape, the shortcut again, or a press outside closes the palette, and focus goes back to where it was. A result is a link to a real page, or a command that this page hears. One result cannot run and says why: the arrow keys pass over it.

The keys at the end of a row are shown for a host that has such shortcuts. The palette draws them and does not listen for them, and this page has none.

```razor
<FlButton command="show-modal" commandfor="command-palette" aria-keyshortcuts="Control+K">Search</FlButton>

<FlCommandPalette id="command-palette" Items="_items" OnRun="Run" Placeholder="Find anything" SearchAction="search" />
<p role="status">Notes: @_notes</p>

@code {
    private readonly FlCommandPaletteItem[] _items =
    [
        new("articles", "Articles") { Group = "Go to", Icon = FlIcons.FileText, Href = "content-list" },
        new("note", "Add a note") { Group = "Commands", Icon = FlIcons.Plus },
        new("export", "Export the members") { Group = "Commands", Note = "Needs the owner role", Disabled = true },
    ];

    private int _notes;

    // Called for a link too, before the browser follows it.
    private void Run(FlCommandPaletteItem item)
    {
        if (item.Id == "note")
        {
            _notes++;
        }
    }
}
```

### Results from a search

With `Search`, the results for a typed text come from the host; `Items` are what the palette offers before anything is typed. While the host answers, the palette says that it is searching, and a text with no result is said back. This sample answers a text of one letter slowly and ignores cancellation, so type `p` `r` quickly: the answer for “p” arrives last and is dropped. This palette has no shortcut, and its state is bound: the second button opens it from .NET.

```razor
<FlButton command="show-modal" commandfor="find">Search the articles</FlButton>
<FlButton OnClick="@(() => _open = true)">Open from .NET</FlButton>
<FlCommandPalette id="find" Label="Search the articles" Shortcut="@null" Items="_suggested" Search="FindAsync"
                  OnRun="Open" @bind-Open="_open" SearchAction="search" />
<p role="status">Last opened: @_opened</p>

@code {
    private static readonly FlCommandPaletteItem[] Articles =
    [
        new("pricing", "Pricing for teams") { Href = "articles/pricing" },
        new("webhooks", "Set up webhooks") { Href = "articles/webhooks" },
        new("roles", "Roles and permissions") { Href = "articles/roles" },
    ];

    private readonly FlCommandPaletteItem[] _suggested = [.. Articles.Take(2)];
    private bool _open;
    private string _opened = "none";

    private void Open(FlCommandPaletteItem item) => _opened = item.Label;

    // An answer to an older text is dropped, whether or not this observes the token.
    private async ValueTask<IReadOnlyList<FlCommandPaletteItem>> FindAsync(string text, CancellationToken cancellation)
    {
        await Task.Delay(500, cancellation);   // stands for the call to the host's search
        return [.. Articles.Where(article => article.Label.Contains(text, StringComparison.OrdinalIgnoreCase))];
    }
}
```

### Without an interactive mode

Filtering the results is .NET's, so where no code runs there is nothing to filter with. With `SearchAction` the palette is then a search form in the same dialog: the shortcut and the button open it, and Enter sends the text to the host's page of results with GET, under `SearchName`. Without `SearchAction` it renders nothing. The search form of a header is the other half of the fallback, and needs no palette at all: this one sends its text to the same sample page of results.

```razor
<!-- In a static page this is the same dialog with a search form in it: Enter sends "q" to the page of results. -->
<FlButton command="show-modal" commandfor="lookup">Search</FlButton>
<FlCommandPalette id="lookup" Shortcut="@null" Items="_items" OnRun="Run" SearchAction="search" />

<!-- The search of the header needs no code and no palette. -->
<form role="search" method="get" action="search">
    <FlTextInput Type="FlTextInputType.Search" Icon="FlIcons.Search" name="q" @bind-Value="_text"
                 aria-label="Search content, media and settings" />
</form>
<p role="status">Last command: @_ran</p>

@code {
    private readonly FlCommandPaletteItem[] _items = [new("articles", "Articles") { Href = "content-list" }, new("note", "Add a note")];
    private string? _text;
    private string _ran = "none";

    private void Run(FlCommandPaletteItem item) => _ran = item.Label;
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `attribute` | `Required` | The buttons that open the palette name it with `commandfor`, and its input, its list and its options take their ids from it. |
| `Items` | `IReadOnlyList<FlCommandPaletteItem>` | `empty` | What the palette offers before anything is typed. Without `Search` the typed text filters their labels. |
| `Search` | `Func<string, CancellationToken, ValueTask<IReadOnlyList<FlCommandPaletteItem>>>?` | `null` | Returns the results for a typed text. Only the answer to the latest text is shown; the token is cancelled when a newer text replaces it. It is not called for an empty text. What it throws for the latest text is a failed search. |
| `OnSearchError` | `EventCallback<Exception>` | `None` | A search of the latest text that failed: it threw, or returned results that cannot be told apart. The palette says that the search failed, and the next text searches again; what more to do with the exception, such as a log entry, is the host's. The failure of a search that a newer text replaced is not reported. |
| `OnRun` | `EventCallback<FlCommandPaletteItem>` | `None` | Called once for the result that was chosen, after the palette has closed. A result with an `Href` is also followed by the browser. |
| `Open / OpenChanged` | `bool` | `false` | Use `@bind-Open` to open or close the palette from .NET. A button that opens it stays an invoker. |
| `Shortcut` | `string?` | `Control+K` | The keys that open the palette and close it again, written as `aria-keyshortcuts` writes them; several are separated by spaces. Control also stands for the Command key of a Mac. `null` gives the palette no shortcut. One palette on a page has a given shortcut. |
| `Label` | `string?` | `Command palette` | The name of the dialog. |
| `InputLabel` | `string?` | `Search or run a command` | The name of the search box. |
| `Placeholder` | `string?` | `null` | Shown in the empty search box. |
| `EmptyHint` | `string?` | `null` | A sentence under “Nothing matches”, that says what to try. |
| `LoadingText` | `string?` | `Searching…` | What the palette says while a search runs. |
| `SearchAction` | `string?` | `null` | The address of the page of results. With it, static rendering draws the palette as a search form that goes there. |
| `SearchName` | `string` | `q` | The name the typed text is sent under. |
| `SearchFields` | `RenderFragment?` | `null` | More fields of that form, such as hidden inputs for what the address of the page keeps. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `dialog`; your class is added to the block. |

An item is a `FlCommandPaletteItem` with a unique `Id` and a `Label`, and optionally an `Icon`, a `Note` after the label, a `Group`, the `Keys` of a shortcut the host has, an `Href` and `Disabled`. Consecutive items of one group are listed under its name.

## Keyboard and ARIA

- **ARIA and keys.** The combobox pattern with a list box, in a modal dialog named with `aria-label`. The box has `aria-controls`, `aria-autocomplete="list"`, `aria-expanded`, which is false while there is no result to show, and `aria-activedescendant` on the active option, which has `aria-selected="true"`. A result that cannot run has `aria-disabled="true"`. Arrow down and up move the active result around the ends and pass over a result that cannot run; Enter runs it; Escape closes.

## Spec

- **Element.** A `dialog` opened as a modal. The search box is an `input` with `role="combobox"`; the results are a `listbox` with a `group` for each group and an `option` for each result, which is an `a` where the result has an address. A `status` stands in place of the list while a search runs and when nothing matches.
- **Classes.** fl-command-palette; parts fl-command-palette__search, \_\_input, \_\_list, \_\_group, \_\_label, \_\_option, \_\_text, \_\_meta, \_\_shortcut, \_\_empty and \_\_footer. Keys are fl-kbd.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A command palette needs an id: its list and its options are named after it, and a button opens it with commandfor.
- SearchName is the name the typed text is sent under; it must not be blank.
- FlCommandPalette item ids must be unique and not empty.
- FlCommandPalette item and group labels must not be blank.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
