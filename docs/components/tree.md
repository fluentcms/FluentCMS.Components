# Tree

Things that hold other things: folders and files, categories, the parts of an organisation. A branch opens and closes, one item is selected, and an item with an address goes there. Where no code runs it is a nested list of links.

- **Components:** `FlTree`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** Static fallback: nested lists of links with every listed level open, and `aria-current="page"` on the row of the page in view.

## Examples

### A tree of files

```razor
<FlTree Label="Files" Items="items" @bind-Selected="selected" @bind-Expanded="open" />

@code {
    private readonly IReadOnlyList<FlTreeItem> items =
    [
        new("projects", "Projects")
        {
            Icon = FlIcons.Folder, IconOpen = FlIcons.FolderOpen, Count = 2,
            Children =
            [
                new("brief", "Brief.pdf") { Icon = FlIcons.FileText },
                new("budget", "Budget.xlsx") { Icon = FlIcons.File },
            ],
        },
        new("restricted", "Restricted") { Icon = FlIcons.Lock, Disabled = true },
    ];

    private string? selected = "brief";
    private IReadOnlyList<string> open = ["projects"];
}
```

### Branches that load

A branch with `Branch` set and no `Children` asks `LoadChildren` for them when it opens, and shows a spinner in the place of its toggle until they arrive. One load runs for a branch at a time, however often it is asked for. A branch that is closed gives its load up, and an answer that comes late is dropped. A branch with nothing in it says so. A load fails when `LoadChildren` throws or returns children the tree cannot hold, such as an id it already has: the branch then shows a row that tries again, focus goes back to the branch while it does, and `OnLoadError` gives the host the item and the exception. The tree draws that row and says in its status region that the load failed; anything more, such as a toast or a log entry, is the host's to add from `OnLoadError`.

A held load ignores that it was given up, so its answer comes late; it waits for at most 30 seconds.

```razor
<FlTree Label="Shares" Items="shares" LoadChildren="LoadAsync" OnLoadError="Report" />
<p>Last failure: @failure</p>

@code {
    private readonly IReadOnlyList<FlTreeItem> shares =
    [
        new("archive", "Archive") { Icon = FlIcons.Folder, IconOpen = FlIcons.FolderOpen, Branch = true },
        new("offline", "Offline") { Icon = FlIcons.Folder, IconOpen = FlIcons.FolderOpen, Branch = true },
    ];

    private string failure = "none";

    // Each id is unique in the whole tree. What this throws, and children with an id the tree already holds,
    // are a failed load: the branch offers to try again, and OnLoadError hears of it.
    private async Task<IReadOnlyList<FlTreeItem>> LoadAsync(FlTreeItem branch, CancellationToken cancellation)
    {
        await Task.Delay(300, cancellation);
        if (branch.Id == "offline")
        {
            throw new InvalidOperationException("The share did not answer.");
        }
        return [new($"{branch.Id}-summary", "Summary.pdf") { Icon = FlIcons.FileText }];
    }

    private void Report(FlTreeLoadError error) => failure = $"{error.Item.Text}: {error.Exception.Message}";
}
```

### A tree of pages

An item with an `Href` is a destination: its row is a link, a press or Enter follows it, and it is never selected. `Current` names the page in view. These are pages of this gallery, and since every item has an address the tree only navigates: no item has `aria-selected`. Layout is a branch with an address and children that load: where code runs it opens in place, and where none runs it is the link to its page, with no toggle. Forms is disabled.

```razor
<FlTree Label="Site" Items="pages" Current="@current" Expanded="open" />

@code {
    // Every item has an address, and every child is listed, so the tree works with no code.
    private readonly IReadOnlyList<FlTreeItem> pages =
    [
        new("docs", "Documentation")
        {
            Href = "docs",
            Children =
            [
                new("install", "Install") { Href = "docs/install" },
                new("theming", "Theming") { Href = "docs/theming" },
            ],
        },
        new("blog", "Blog") { Href = "blog" },
    ];

    private readonly IReadOnlyList<string> open = ["docs"];
    private readonly string current = "theming";
}
```

## Parameters

### FlTree

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string` | `required` | The name of the tree. |
| `Items` | `IReadOnlyList<FlTreeItem>` | `required` | The items of the first level. Pass the same instance until the data changes: another instance is a refresh, which drops what the tree loaded and loads the open branches again. |
| `Selected` | `string?` | `null` | The id of the selected item. Bind with `@bind-Selected`. |
| `SelectedChanged` | `EventCallback<string?>` | `none` | The id of an item that was chosen, when it is not the selected one. With it the host owns the value and may keep the old one. Without it the tree keeps the choice itself. |
| `Expanded` | `IReadOnlyList<string>` | `[]` | The ids of the open branches. Bind with `@bind-Expanded`. An id that the tree does not hold yet is kept. |
| `ExpandedChanged` | `EventCallback<IReadOnlyList<string>>` | `none` | The list as it would be with one branch opened or closed. With it the host owns the list and may keep the old one. Without it the tree keeps what the user opened. |
| `Current` | `string?` | `null` | The id of the item for the page in view. It gets `aria-current="page"`. |
| `LoadChildren` | `Func<FlTreeItem, CancellationToken, Task<IReadOnlyList<FlTreeItem>>>?` | `null` | Returns the children of a branch that loads, when it opens. The token is cancelled when the load is given up. What it throws, and children the tree cannot hold, are a failed load, which the branch shows with a row that tries again. Without it such a branch has no toggle. |
| `OnLoadError` | `EventCallback<FlTreeLoadError>` | `none` | A load that failed, while its branch still waits for it: the item and the exception. A load that was given up is not reported. |
| `MaxDepth` | `int` | `64` | The most levels the tree holds. Items deeper than that are refused, and loaded ones fail their branch. |
| `MaxItems` | `int` | `10000` | The most items the tree holds, loaded children included. Items past that are refused, and loaded ones fail their branch. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the list. |

### FlTreeItem

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Id` | `string` | `required` | The identity of the item: unique in the whole tree, loaded children included, and the same for as long as the item means the same thing. |
| `Text` | `string` | `required` | The name of the item. |
| `Icon, IconOpen` | `FlIconDefinition?` | `null` | An icon before the text, and the one of a branch that is open. |
| `Count` | `int?` | `null` | A count after the text, read with what it counts: "3 items". |
| `Href` | `string?` | `null` | The address of the item. With one it is a link and is not selected. |
| `Disabled` | `bool` | `false` | The item takes focus and can be read, and cannot be selected or followed. A disabled branch still opens. |
| `Children` | `IReadOnlyList<FlTreeItem>?` | `null` | The items inside it. |
| `Branch` | `bool` | `false` | A branch whose children are not listed: with no `Children` they load when it opens, and with an empty list it holds nothing. |

## Keyboard and ARIA

- **ARIA and keys.**
  - The tree view pattern, with one selection. The tree has a name; every item has `aria-level`; a branch has `aria-expanded`; an item that can be selected has `aria-selected`, and a link has none; the page in view has `aria-current="page"`.
  - Roving focus: one item is in the tab order, the one that last had focus, or else the selected one, the current one or the first. A row that is a link is not a Tab stop of its own.
  - Down and Up move through the items in view. Right opens a closed branch, then goes to its first child; Left closes an open branch, then goes to its parent; in right to left the two swap. Home and End go to the first and the last item in view.
  - Enter or Space selects the item in focus, or follows its link. A letter goes to the next item that starts with it; `*` opens the branches of the level.
  - A branch that loads has `aria-busy="true"` until its items arrive, and a status region says that it loads and when it failed. A disabled item has `aria-disabled="true"` and still takes focus.
  - A count is followed by a text that says what it counts.

## Spec

- **Element.** A `ul class="fl-tree" role="tree"`. An item is a `li class="fl-tree__item" role="treeitem"` around its row, a `span class="fl-tree__row"` or, with an address, an `a`, and the `ul class="fl-tree__group" role="group"` of its children. The toggle is a `span` in the row: a target for the pointer, hidden from a screen reader. Static: the same lists with no roles and no toggles.
- **Ownership.** .NET renders every role and state, and holds the branches, what is open, what is selected and what is loading. The script owns `tabindex` and focus: it moves focus with the keys at once, and asks .NET for each change of state with one event that names what is wanted, so a key pressed twice before the answer never toggles back. A row that is a link is followed by the browser.
- **Focus.** When a render takes away the item that has focus, because its branch closed or the items were refreshed, focus goes to the nearest item above it that is still there, and to the same item when a refresh made it again. Focus that the user put elsewhere is left alone.
- **Limits.**
  - The tree holds at most `MaxDepth` levels, counted from 1 for the first level, and `MaxItems` items, loaded children included: 64 and 10,000 unless the host sets them. It checks every item it is given, open or closed, and its renders go one level deeper for each level.
  - Items past a limit are a mistake in the parameters, and the tree throws. Loaded children past a limit are a failed load: none of them is kept, the branch offers to try again, and `OnLoadError` hears of it.
  - The check walks the tree without recursion and stops at the first item past a limit, however deep the hierarchy. A load checks only its own children against the ids the tree holds; another instance of `Items` checks the whole tree again.
  - A host that shows a hierarchy it does not control, such as an imported or user-edited one, should still bound its depth and size before it reaches the tree, and load a large one a branch at a time. Raise the limits only for data the host trusts.
- **Classes.** `fl-tree`; parts `fl-tree__item`, `__row`, `__toggle`, `__label`, `__count`, `__group`.
- **Tokens.** The item height and the smallest target; the text, muted and subtle text, border, hover, pressed, accent soft and its hover, accent text and disabled text; the focus ring inside the row. Own: `--fl-tree-row-padding`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A tree needs a Label, which is its name, and its Items.
- Each item of a tree needs a nonblank Text and an Id that no other item of the tree has; check '…'.
- '…' is deeper than the MaxDepth of the tree, … levels.
- '…' is one more than the MaxItems of the tree, … items, loaded ones included.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
