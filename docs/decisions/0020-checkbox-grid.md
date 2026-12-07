# 0020. A grid of checkboxes with a row and a column that tick all

Status: accepted, 6 December 2026 ([issue 283](https://github.com/fluentcms/FluentCMS.Components/issues/283)). Amended on 7 December 2026 ([issue 306](https://github.com/fluentcms/FluentCMS.Components/issues/306)): the grid binds `Value` as an input and has `Disabled`; see the update at the end. Amended again on 7 December 2026 ([issue 310](https://github.com/fluentcms/FluentCMS.Components/issues/310)): a row, a column and the corner may hold a value of their own, and a cell may show text, keep a lock tickable or be invalid; see the second update.

## Context

A matrix of choices, such as the permissions of a role by type and action or the notifications of a user by event and channel, is a table of checkboxes. The admin met it in slice S4. Built from `FlTable` and `FlCheckbox`, a host has to name each box by its row and its column, write the script that ticks a row or a column and keeps its mixed state, and draw the marks of a box given by a wider rule and of one the user may see but not grant. The tick-all of `FlTable` covers one column of one table, and its mixed state is set by the script of the library ([record 0005](0005-table-scope.md)); nothing covers two axes.

The issue left open whether this is a component or a documented pattern on `FlTable` and `FlCheckbox`. Section 3 of the plan makes something a component when it owns behaviour, structure or accessibility wiring, and when leaving it out would make a host rebuild a hard accessibility pattern by hand.

## Decision

- **A component, `FlCheckboxGrid`.** The tick-all of each row and each column with its mixed state, the name of each box from its row and its column, and the descriptions of the marks are behaviour and wiring a host would otherwise write with its own script. A pattern on `FlTable` would need cell templates for the boxes and a second tick-all axis in the table, which is more API on a component that does not need it.
- **A table, not a grid widget.** It renders the markup and the look of `fl-table` in a named scroll region, with `th` headers that have a scope. Each box is a native checkbox and a Tab stop; Space ticks it. There are no arrow keys between cells: the ARIA grid pattern would make the matrix one Tab stop, which is more script for a form that a person fills by ticking boxes.
- **The names.** A box is named by its row and its column with `aria-labelledby` on the texts of the two headers: “Articles Edit”. A box of a row or a column is named with the library's text `CheckboxGridAll`, “All in {0}”, so a host can translate it.
- **Rows and columns are keys and labels; a box posts `row:column`.** `Rows` and `Columns` are `FlCheckboxGridItem` lists; a key is unique, nonblank and has no colon. Every box takes `Name`, so in a plain form each ticked box posts its value. `Checked` holds the same values; with `CheckedChanged`, a box, a row or a column proposes the whole new list, and the host passes back what it keeps, as the selection of the table does. The proposals are made in order, and after each one the script puts the boxes back as the host has them, also after a refusal.
- **Marks are data, not templates.** `Cells` lists the cells that have one: `Note` is the hidden text of a dot after the box (“Given by the Readers role”), and `Locked` is the reason for a lock after the box. Both are the description of the box.
- **A locked box keeps its focus.** It has `aria-disabled="true"`, not `disabled`, so it is a Tab stop and its reason is read; the script cancels its click, so it does not change. The boxes of its row and its column leave it as it is and do not count it for their state; a row or a column of locked boxes alone has a disabled box that ticks all. The look of a disabled checkbox now also applies to `aria-disabled="true"`.
- **One template, for the action beside a ticked box.** `CellAction` is rendered after each box that is not locked, such as an icon button that opens its limits. It is hidden while its box is not ticked and keeps its room, so the column does not move. It is the only template: no other cell content is offered.
- **The first column stays in view.** The row headers are sticky at the start edge, so the column mirrors in right-to-left, and the cells are opaque.
- **The level is Native.** In static rendering every box posts with no script. The script of the library ticks a row or a column, keeps the mixed state and cancels the click of a locked box in every mode. Without script, the boxes that tick all stay hidden, as the one of the table does, so a page shows no control that does nothing, and each box is ticked alone; a locked box can then change, so the host refuses a locked value on the server, as it must for any posted value.

## Consequences

A host renders a matrix of permissions with one component and its data, and gets the names, the mixed state and the marks in the three render modes. The script grows by a handful of functions beside those of the table.

Not included: a box that ticks the whole grid, a cell with no box, other content in a cell, and arrow keys between cells. Each needs a second screen that asks for it.

Not seen: what a screen reader says for the names and the descriptions, and the page in real Safari.

## Update: the grid binds `Value` and has `Disabled`

The API review before 1.0 found that the grid was the one form control that bound a name of its own, `Checked`, and that an `EditForm` did not see it. The owner accepted to bind it as every input binds, as [record 0009](0009-file-drop-zone.md) did for the file drop zone.

- **`FlCheckboxGrid` is an `InputBase<IReadOnlyList<string>>`.** `Value`, `ValueChanged` and `ValueExpression` take the place of `Checked` and `CheckedChanged`, so a host writes `@bind-Value`, and as for every input a `ValueExpression` is needed, which `@bind-Value` gives. The value is the same list of `row:column` values. A proposal still goes to `ValueChanged` in order and waits for the host's answer before the next is built, and the script still puts the boxes back as the host has them; then the grid tells the `EditContext` that the field changed. With messages for the field, each box has `aria-invalid` and the table has the framework's validation class.
- **`name` is an attribute, as on every input** ([record 0004](0004-forms-model.md)), not the parameter `Name`. In an `EditForm` it comes from `ValueExpression`, so the grid posts and binds in static rendering with no name written; a host's `Name="…"` still works, as the attribute. Each ticked box posts as before.
- **`Disabled`** disables every box, also those that tick a row or a column, and the grid proposes nothing. A disabled box posts nothing, as in HTML. A locked box of a disabled grid is disabled like the others, with its lock and its reason.
- `Dispose()` is no longer public: the grid releases its id in `Dispose(bool)` of the base.

Breaking for a host of the preview that set `Checked` or `CheckedChanged`, or that called `Dispose()`.

## Update: values of their own, text, a tickable lock and an invalid cell

The admin could not replace its grid of permissions with this one without showing some roles with loss ([FluentCMS issue 3893](https://github.com/fluentcms/FluentCMS/issues/3893)). There “Every content type”, “Every action” and the whole grid are grants of their own, patterns such as `content.*.edit`; two grants of one permission with different limits show “2 grants”; a permission the user lacks has a lock but can be cleared; and a grant the server refused is marked. That is the second screen the first version waited for. Each addition is data, as the marks are, and the default stays as it was.

- **A value of its own.** `FlCheckboxGridItem.Value` gives a row or a column a box that posts that value, in place of the box that ticks all of it; `CornerValue` puts such a box in the corner, beside the title of the rows. It is a native checkbox with `name`, named “All in …” with the text `CheckboxGridAll` (the corner with `Label`), visible with no script, and ticks nothing else: the script leaves it out of every tick-all, as it is in a header and not a cell. It proposes its value as a box does. A row or a column without a value keeps the box that ticks all. Not a mode of the grid: the admin has a pattern for every row, every column and the corner, but another host may have some, so it is set for each item.
- **Text in place of a box.** `FlCheckboxGridCell.Text` is shown in the cell instead of its box, with `CellAction` beside it, which is how a host opens the grants behind it. The cell posts nothing and counts for no tick-all; its value in `Value` is kept as the host gave it. A string and not a template, as the other marks; the action stays the one template.
- **A lock that stays tickable.** `Tickable` on a cell with `Locked` keeps the lock and its reason as the description of the box, but the box is a box like the others: no `aria-disabled`, it ticks, it counts for the tick-all of its row and its column, and it has `CellAction`. A modifier of `Locked` rather than a second reason, so a cell has one lock.
- **An invalid cell.** `Invalid` is the reason the server refused a cell. Its box has `aria-invalid="true"`, the red border of an invalid checkbox and an alert icon, and the reason is in its description after the note and the lock. It does not block a change: clearing the box is how the save is repaired.

Five properties are added and none is changed. Not seen: what a screen reader says for a box of its own in a header, beside the text of the header.
