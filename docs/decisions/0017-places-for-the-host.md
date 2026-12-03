# 0017. Places for the host in a text input, a sortable list and a table

Status: accepted, 3 December 2026.

## Context

The admin of FluentCMS needs places of its own in three parts (issue 235). A text input holds an action of the host after its value: a button that locks a slug to its title, or one that copies a read-only id. An item of a sortable list holds an action after its move buttons, such as Remove, and the tags of a published entry are a list in the same look that does not move. A table chooses rows without one checkbox for the whole page, names the control of each row itself, and holds a radio in a narrow column. The issue left open whether the input takes parameters or a slot, and whether the list takes a parameter or a pattern of the CSS guide.

### What was seen

- **The box of an input already has actions.** Clear and Show password are `button.fl-input__action` in the box, after the value and the suffix. An `FlButton` there brings a border and a padding of its own.
- **The script of the sortable list took any button of the item for a move button.** It finds the focused button again after a render by its place in the actions of its item, so a button of the host there was taken for Move down. When the host's action removes its item, focus fell to the body.
- **The script of the table undid a refused choice only where the page checkbox is.** It looked for that checkbox first and gave up without it, so a box the host refused stayed checked.
- **The colour of a chosen row already follows a radio.** The rule that colours a row whose select cell holds a checked input is not tied to a checkbox.

## Decision

- **Text input: a slot, `Actions`.** Parameters (a name, an icon, a pressed state and a callback) would give one button that cannot submit a static form or carry a tooltip. The slot has the name of the actions of `FlField` and `FlCard`. The host renders a `button` with the class `fl-input__action`, the class of the box's own actions, its own `aria-label`, and `aria-pressed` when it toggles. It comes last in the box, after Clear and Show password. Unlike Clear, it shows on a read-only input and in a static page.
- **Sortable list: `ItemActions`, a template of the item.** It renders in the span of the move buttons, after them. A pattern of the CSS guide would leave every host to rebuild the markup of the item and to keep it in step with the library. The move buttons carry `data-fl-sortable-move`, by which the script tells them from the host's. When the host's action takes its item away, focus goes to the same action of the item now in that place, or of the last item.
- **Sortable list: `ReadOnly`.** The same list with no handle, no move buttons, no help and no status. It needs no id and posts nothing, and the host's actions of an item still show.
- **Table: `SelectionTitle` and `SelectionLabel`.** A title in the header of the select column takes the place of the page checkbox, for a host that caps the choice or chooses across pages. It is hidden, as the title of the actions is. `SelectionLabel` gives the whole name of each row's checkbox, where the library's default is "Select" and the row's label. A selectable table needs one of `RowLabel` and `SelectionLabel`.
- **Table: `FlColumn.Choice`.** A column of the host that chooses its row takes the class of the select column: as narrow as its control, with its title hidden and no skeleton while loading. It is neither a row header nor a column of actions. The colour of the chosen row comes from the rule that is already there.
- **Segmented control: `FlSegmentedOption.HiddenText`.** A part of an option's label that is read and not shown, joined to it with a space, such as "Phone" and "(390 pixels)".
- **No new words of the library.** Every new name is the host's.

## Consequences

- The script of the table resets each row's checkbox to the state .NET rendered before it looks for the page checkbox, so a refused choice is undone with or without one.
- A host's button in the box of an input takes its room from the value, as Clear and Show password do.
- Each part has a demo in the gallery that works in a static page, bUnit tests of its markup, and browser tests in the three render modes, including focus after a removal and a refused third choice.
