# Checkbox grid

A matrix of choices, such as permissions by type and action or notifications by event and channel: a table of checkboxes, with a checkbox on each row and each column that ticks all of it.

- **Components:** `FlCheckboxGrid`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Each box posts in a plain form with no script. The script ticks a row or a column and shows its mixed state; without script the boxes of rows and columns stay hidden, with the lock and the reason of one that has them, and each box is ticked alone. A host must still refuse a locked box on the server, since a page with no script cannot stop it from changing.

## Examples

### Permissions

Tick a box, or the box of a row or a column to tick all of it; it is mixed while some are ticked. The column of types stays in view when the table scrolls sideways. A dot says that a wider rule gives the right: “Given by the Readers role”. A lock says that you may see it but not grant it; the box still takes focus, so a screen reader reads the reason, and it does not change. A ticked box has a small action beside it that opens its limits.

```razor
<form method="post" @formname="roles" @onsubmit="Save">
    <AntiforgeryToken />
    <FlCheckboxGrid Label="Permissions of the Editors role" RowTitle="Type" Rows="types" Columns="actions"
                    name="grants" @bind-Value="granted" Cells="marks">
        <CellAction>
            <FlButton IconOnly Icon="FlIcons.SlidersHorizontal" Variant="FlButtonVariant.Subtle" Size="FlSize.Small"
                      Label="@($"Limits of {context.Row} {context.Column}")" popovertarget="limits" />
        </CellAction>
    </FlCheckboxGrid>
    <FlButton Type="FlButtonType.Submit">Save permissions</FlButton>
</form>
<FlPopover id="limits" Title="Limits">The limits of a permission, such as the folders it reaches, are set here.</FlPopover>
<p role="status">@saved</p>

@code {
    [SupplyParameterFromForm(FormName = "roles", Name = "grants")] private string[]? Posted { get; set; }
    private IReadOnlyList<string> granted = ["articles:read", "articles:edit"];
    private string? saved;
    private readonly FlCheckboxGridItem[] types = [new("articles", "Articles"), new("pages", "Pages")];
    private readonly FlCheckboxGridItem[] actions = [new("read", "Read"), new("edit", "Edit"), new("delete", "Delete")];
    private readonly FlCheckboxGridCell[] marks =
        [new("articles", "read") { Note = "Given by the Readers role" }, new("pages", "delete") { Locked = "Only an owner can grant this" }];

    private void Save()
    {
        granted = RendererInfo.IsInteractive ? granted : Posted ?? [];
        saved = $"Saved: {string.Join(", ", granted)}";
    }
}
```

### Notifications

With no `ValueChanged`, the boxes are plain form fields: the browser keeps what is ticked, the script ticks a row or a column, and the form posts each ticked box as `event:channel`.

```razor
<form method="post" action="/settings/notifications">
    <FlCheckboxGrid Label="Notifications" RowTitle="Event" Rows="events" Columns="channels"
                    name="notify" Value="saved" ValueExpression="() => saved" />
</form>

@code {
    private readonly IReadOnlyList<string> saved = ["mention:email", "mention:app"];
    private readonly FlCheckboxGridItem[] events = [new("comment", "New comment"), new("mention", "Mention"), new("review", "Review requested")];
    private readonly FlCheckboxGridItem[] channels = [new("email", "Email"), new("app", "In the app"), new("digest", "Weekly digest")];
}
```

### Patterns and answers of the server

A row, a column or the corner can hold a value of its own, a pattern such as `articles:*`, in place of the box that ticks all: it posts that value and ticks nothing else, so a role that holds only the pattern shows it ticked. A cell can show text in place of its box, such as “2 grants”. A lock can leave its box tickable, so that a grant the user lacks can still be cleared. A cell the server refused is marked invalid with its reason.

```razor
<FlCheckboxGrid Label="Permissions of the Authors role" RowTitle="Type" Rows="types" Columns="actions"
                CornerValue="*:*" name="grants" @bind-Value="granted" Cells="marks" />

@code {
    private IReadOnlyList<string> granted = ["articles:*", "articles:delete", "pages:read"];
    private readonly FlCheckboxGridItem[] types = [new("articles", "Articles") { Value = "articles:*" }, new("pages", "Pages")];
    private readonly FlCheckboxGridItem[] actions = [new("read", "Read") { Value = "*:read" }, new("edit", "Edit"), new("delete", "Delete")];
    private readonly FlCheckboxGridCell[] marks =
    [
        new("articles", "delete") { Locked = "You do not hold this permission", Tickable = true },
        new("pages", "read") { Invalid = "The server refused this grant" },
        new("pages", "edit") { Text = "2 grants" },
    ];
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string` | `required` | Names the table and its scroll region. |
| `RowTitle` | `string` | `required` | The header of the first column, over the names of the rows. |
| `Rows, Columns` | `IReadOnlyList<FlCheckboxGridItem>` | `required` | A key and a label each. Keys are unique, nonblank and have no colon. An item with a `Value` has a box of its own, which posts that value, in place of the box that ticks all of it. `Locked` on an item says why the box that ticks all has nothing to tick, with a lock after it and as its description; the box then keeps its focus. It is ignored while a box of the row or the column can be ticked with the others, and on an item with a `Value`, whose box takes its marks from `Cells`. |
| `CornerValue` | `string?` | `null` | The value of a box in the corner, such as a pattern for the whole grid. Without it the corner has no box. |
| `Value / ValueChanged / ValueExpression` | `IReadOnlyList<string>?, callback, expression` | `null` | The ticked boxes, as `row:column`, bound as other inputs bind, with `@bind-Value`. Each change, of a box or of a row or column, proposes the whole new list and the host passes back what it keeps; in an `EditForm` it is then validated as a field. A form reset leaves the list the host holds. Without `ValueChanged`, the boxes are plain form fields. |
| `OnTickAll` | `EventCallback<FlCheckboxGridTickAll>` | `None` | Called when the box that ticks all of a row or a column was used, with `Row`, `Column` and `Ticked`; the key of the other axis is empty, as in `Cells`. It comes after the `ValueChanged` of that change has finished, also when the host refused it, and before the `ValueChanged` of the next change; not when `ValueChanged` threw. A click on one box, or on a box with a value of its own, does not call it. It needs `ValueChanged`, and code that runs. |
| `Disabled` | `bool` | `false` | Disables every box, also those of the rows and the columns. A disabled box posts nothing, as in HTML. |
| `Cells` | `IReadOnlyList<FlCheckboxGridCell>` | `[]` | Marks for some cells: `Note`, hidden text for a dot after the box, and `Locked`, the reason for a lock after a box that does not change, or that stays tickable with `Tickable`; `Invalid`, the reason a box is marked invalid; `Text`, shown in place of the box, with the other marks beside it; `Alone`, a box that is ticked one by one and left out of the tick-all of its row and its column. A cell with an empty column key gives the marks of the box of its own of a row, one with an empty row key those of a column, and one with two empty keys those of the corner. |
| `CellAction` | `RenderFragment<FlCheckboxGridCell>?` | `null` | A small action beside each ticked box that is not locked, also a box of its own in a header, such as an icon button that opens its limits. It keeps its room while the box is not ticked. For a box of its own, the `Value` of its cell is that value; to leave the action out there, render nothing for a cell with an empty key. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the table. An `id` is the stem of the ids of its parts. A `name` is the form name of every box, and a box posts `row:column`, the keys of its row and column; in an `EditForm` it comes from `ValueExpression`. A `form` also goes on every box. |

## Keyboard and ARIA

- **Keys.** Tab moves through the boxes of a row, then the next row; Space ticks the box in focus, also the box of a row or a column. A locked box takes focus and Space does nothing, also the box of a row or a column that has a reason. No arrow keys: each box is a checkbox of its own, not a cell of a grid widget.

## Spec

- **Markup.** A table in a named scroll region with a hidden caption, the look of `fl-table`. Row and column headers are `th` with a scope. Each box is a native checkbox named by its row and its column with `aria-labelledby`, “Articles Edit”; a note and a lock reason are its description.
- **Own values.** A box with a value of its own, of a row, a column or the corner, is named “All in …” and posts like the other boxes; the script leaves it out of every tick-all. It takes the marks of a cell, which are its description as for a cell. A cell with text has no box and counts for no tick-all; its marks follow the text, with their reasons as hidden text. A tickable lock is a box like the others, with the lock and its reason as its description. An invalid cell has `aria-invalid` and its reason in its description. A box ticked alone is a box like the others that no tick-all counts or ticks.
- **Not included.** Arrow keys between cells, a box that ticks the whole grid, and templates in place of a box.
- **Classes.** `fl-checkbox-grid` with `fl-table`; parts `fl-checkbox-grid__head`, `__cell`, `__note`, `__lock`, `__invalid`, `__text` and `__action`.
- **Tokens.** Those of the table and the checkbox, and `--fl-checkbox-grid-mark`, the size of the dot.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A checkbox grid needs a Label, a RowTitle, and at least one row and one column.
- The cell '…' names a row or a column the grid does not have.
- The cell '…' names a row, a column or the corner that has no value of its own.
- Each row and column of a checkbox grid needs a Label and a unique, nonblank Key with no colon.
- FlCheckboxGrid takes its value from its boxes, not from text. (`NotSupportedException`)

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
