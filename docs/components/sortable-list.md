# Sortable list

Items that a user puts in order: one list, on one level. Every item has two buttons that move it by one place, so the order never depends on dragging; the handle lifts an item for the arrow keys or for a drag, which is a faster way to the same result. Without an interactive mode each button sends the host's form.

- **Components:** `FlSortableList`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** .NET owns the order and the lifted item; the script of the package turns the keys of a lifted handle and the path of a pointer into requests, and keeps focus on the button that had it. In static rendering there is no handle, and each move is a named submit button of the host's form.

## Examples

### A list in order

The buttons move an item by one place and keep focus; the first item cannot move up and the last cannot move down, and focus then goes to the other button. On the handle, Space or Enter lifts the item, Arrow up and Arrow down move it, Space or Enter drops it and Escape puts it back where it was. Focus on another control, as after Tab, or a press elsewhere drops it where it is. A pointer drags the handle: the item follows it, and a dashed place shows where it would drop. Every move is said by a status.

The host hears of a move once, when it is done: `ItemsChanged` with the list in its new order, then `OnReorder` with the id of the item, the index it had and the index it has now, both counted from zero. A lift is provisional. An item that is carried over three places and dropped is one move; one that is dropped where it was, or put back with Escape, is none.

```razor
<FlSortableList id="columns" Label="Order of the columns" @bind-Items="_columns"
                ItemId="column => column.Key" ItemLabel="column => column.Title" OnReorder="Moved" />
<p>Last move: @_last</p>

@code {
    private IReadOnlyList<Column> _columns =
        [new("project", "Project"), new("status", "Status"), new("owner", "Owner"), new("budget", "Budget")];
    private string _last = "none";

    // Once for each move that is done: the item, the index it had and the index it has now.
    private void Moved(FlSortableMove move) => _last = $"{move.ItemId} from {move.OldIndex} to {move.NewIndex}";

    private sealed record Column(string Key, string Title);
}
```

### In a form

Give the list a `Name` and put it in a form of the page. Where no code runs the list has no handle, and each button is a submit button of that form with the name and a value that says which item goes where. Here the page keeps the order in its address: the form posts the move, the page applies it and answers with the address of the new order, so the order survives a reload. In an interactive mode the same list tells .NET, and this page writes the same address.

```razor
<form method="post" @formname="fields" @onsubmit="ApplyPosted">
    <AntiforgeryToken />
    <FlSortableList id="fields" Label="Order of the fields" Name="move" Items="_fields"
                    ItemId="field => field.Key" ItemLabel="field => field.Title" OnReorder="Save" />
</form>
<p>Saved order: @string.Join(", ", _fields.Select(field => field.Title))</p>

@code {
    private IReadOnlyList<Field> _fields = [new("title", "Title"), new("status", "Status"), new("author", "Author")];

    [SupplyParameterFromForm(FormName = "fields", Name = "move")] private string? Move { get; set; }

    private void ApplyPosted()
    {
        if (FlSortableMove.TryParse(Move, out FlSortableMove? move))
        {
            Save(move);
        }
    }

    // The page that posted may be older than the order held here, so a move that does not fit is dropped.
    // A field lasts for one answer where no code runs: a real page keeps the order in a store or in its address.
    private void Save(FlSortableMove move) =>
        _fields = move.TryApply(_fields, field => field.Key, out var moved) ? moved : _fields;

    private sealed record Field(string Key, string Title);
}
```

### Actions of an item

`ItemActions` puts buttons of the host after the two move buttons of an item, such as Remove for the chosen entries of a relation. A button there acts as the host makes it: here it is a callback in an interactive mode and a submit button of a form where no code runs, and the address holds what was removed. When a press takes the item away, focus goes to the same button of the item now in its place, or of the last item.

```razor
<FlSortableList id="tags" Label="Tags" @bind-Items="_tags" ItemId="tag => tag.Id" ItemLabel="tag => tag.Name">
    <ItemActions Context="tag">
        <FlButton Variant="FlButtonVariant.Subtle" Size="FlSize.Small" IconOnly Icon="FlIcons.X"
                  Label="@($"Remove {tag.Name}")" OnClick="() => Remove(tag)" />
    </ItemActions>
</FlSortableList>

<FlSortableList Label="Tags" ReadOnly Items="_tags" ItemId="tag => tag.Id" ItemLabel="tag => tag.Name" />

@code {
    private IReadOnlyList<Tag> _tags = [new("releases", "Releases"), new("product", "Product"), new("guides", "Guides")];

    private void Remove(Tag tag) => _tags = [.. _tags.Where(each => each != tag)];

    private sealed record Tag(string Id, string Name);
}
```

### Items with content

An item holds whatever `ItemTemplate` renders. An item that opens holds a `FlDisclosure`: its summary is the header row of the item, and the handle and the two buttons stay on that row when it is open instead of moving to the middle of a tall item. A closed item is as high as any other. Here each block of an entry is a disclosure: its summary opens the block with no script, and the keys of the handle and of the two buttons are theirs alone. A block stays open when it moves, since an item keeps its identity. This list has the class `fl-sortable-list--wrap` of the next section, so on a narrow row its buttons leave the row of the summary and the block keeps the whole row but the handle.

```razor
<FlSortableList id="blocks" class="fl-sortable-list--wrap" Label="Blocks, in their order" @bind-Items="_blocks"
                ItemId="block => block.Key" ItemLabel="block => block.Title">
    <ItemTemplate Context="block">
        <FlDisclosure>
            <Summary>@block.Title</Summary>
            <ChildContent><p>@block.Text</p></ChildContent>
        </FlDisclosure>
    </ItemTemplate>
</FlSortableList>

@code {
    private IReadOnlyList<Block> _blocks =
    [
        new("hero", "Hero", "A wide image with the title of the entry over it."),
        new("quote", "Quote", "One sentence set apart, with the name of who said it."),
        new("gallery", "Gallery", "Six images in a grid that opens each one larger."),
    ];

    private sealed record Block(string Key, string Title, string Text);
}
```

### Narrow rows and long values

Add the class `fl-sortable-list--wrap` where a row may be narrow, as at 320 pixels, or an item holds a long value with no spaces, such as a host name. When the content and the actions of an item do not fit on one row, the move buttons and the host's actions go on a line of their own under the content, at the end, and the content takes the width of the row less the handle; a long value breaks anywhere. The buttons keep their names and their place after the content in the order of Tab, so every move is still a key away. On a wide row nothing changes.

```razor
<FlSortableList id="hosts" class="fl-sortable-list--wrap" Label="Host names" @bind-Items="_hosts"
                ItemId="host => host" ItemLabel="host => host">
    <ItemTemplate Context="host"><span dir="ltr">@host</span></ItemTemplate>
    <ItemActions Context="host">
        <FlButton Variant="FlButtonVariant.Subtle" Size="FlSize.Small" OnClick="() => MakePrimary(host)">
            Make primary <span class="fl-visually-hidden">@host</span>
        </FlButton>
    </ItemActions>
</FlSortableList>

@code {
    private IReadOnlyList<string> _hosts = ["northwind-journal-preview-environment.example.com", "journal.example"];

    // The primary host is the first of the list.
    private void MakePrimary(string host) => _hosts = [host, .. _hosts.Where(each => each != host)];
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `attribute` | `Required` | The hidden help and the status of the list take their ids from it. A read-only list needs none. |
| `Label` | `string` | `Required` | The name of the list. |
| `Items / ItemsChanged` | `IReadOnlyList<TItem>` | `Required` | The items in their order. Use `@bind-Items`: the list then shows what the host holds, and a host that keeps its list refuses a move. With no binding the list keeps the order its user made until the host passes another one. Moves are told one at a time: `ItemsChanged` may await a save, and the list shows the new order meanwhile. A move made before the host answers waits for that answer and is taken from the order the host then holds. |
| `ItemId` | `Func<TItem, string>` | `Required` | The identity of an item: unique, not empty, and the same after a move. |
| `ItemLabel` | `Func<TItem, string>` | `Required` | The name of an item, for its buttons and for the status. It is also the content of the item when there is no template. |
| `ItemTemplate` | `RenderFragment<TItem>?` | `null` | The content of an item. A `FlDisclosure` makes an item that opens, with its summary as the header row. |
| `ItemActions` | `RenderFragment<TItem>?` | `null` | Buttons of the host after the move buttons of an item, such as Remove, in every mode and in a read-only list. |
| `OnReorder` | `EventCallback<FlSortableMove>` | `None` | Called once for a move that is done, with `ItemId`, `OldIndex` and `NewIndex`, after `ItemsChanged`. |
| `Draggable` | `bool` | `true` | Off leaves the two buttons and no handle. |
| `Disabled` | `bool` | `false` | Takes every control out of use. |
| `ReadOnly` | `bool` | `false` | Shows the order alone: no handle, no move buttons, no help and no status. The items and their actions are drawn as before. |
| `Name` | `string?` | `null` | The name of the submit buttons in static rendering. Without it a static list has no buttons. Read the posted value with `FlSortableMove.TryParse` and apply it with `TryApply`, which refuses a move that was made in another order. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `ol`; your class is added to the block. |

## Keyboard and ARIA

- **ARIA and keys.** The list has a name, and each button is named after its item: “Move Status up”, “Reorder Status”. The handle is a toggle with `aria-pressed`: Space or Enter lifts and drops, Arrow up and Arrow down move, Escape puts the item back, and Tab drops it and moves on. At an end of the list the button that cannot move the item is `disabled`. An action of the host that takes its item away leaves focus on the same action of the item in its place. The status says “Status lifted, place 2 of 5”, “Status, place 3 of 5”, “Status dropped, place 3 of 5” and “Status put back, place 2 of 5”.

## Spec

- **Element.** An `ol` of `li`: the order is the content. The handle is a `button`, and move up and move down are icon buttons. While a pointer drags an item, an empty `li` with `aria-hidden` marks the place it would drop at. A hidden sentence describes the keys of the handle, and a `status` says each move. When the content of an item is a disclosure, the handle and the buttons line up with its summary, and the summary takes the height of a row.
- **Classes.** fl-sortable-list; parts fl-sortable-list__item, \_\_handle, \_\_content, \_\_actions and \_\_place. The move buttons are fl-button, and the actions of the host follow them in \_\_actions. The modifier fl-sortable-list--wrap puts \_\_actions on a line under the content when both do not fit on one row.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A sortable list needs a Label, which is its name, its Items, and ItemId and ItemLabel to tell and to name them.
- A sortable list needs an id: its help and its status are named after it.
- The ids of the items of a sortable list must be unique and not empty.
- Every item of a sortable list needs a label: its buttons are named after it.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
