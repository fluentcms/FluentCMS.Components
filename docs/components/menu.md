# Menu

A list of actions that opens from a button. An item runs an action, goes somewhere, turns an option on or off, or picks one option of a group. The browser opens, places and closes the menu; the script of the library adds the keys of the menu pattern.

- **Components:** `FlMenu`, `FlMenuItem`, `FlMenuGroup`, `FlMenuSeparator`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** The browser opens the menu, places it, closes it on Escape and on a press outside, and gives focus back; links and submit buttons work with no script. Without the script every item is a tab stop and there are no arrow keys. Callbacks need an interactive mode.

## Examples

### Actions

The button names its menu in `popovertarget`, so the browser opens it with no script. An action closes the menu and focus goes back to the button. The item that cannot be used keeps its place under the arrow keys. Delete opens a dialog; when the dialog closes, focus goes to the button of the menu. The last button is at the end of the row, and its menu lies along its end edge.

```razor
<FlButton IconEnd="FlIcons.ChevronDown" popovertarget="project-actions" aria-haspopup="menu">Actions</FlButton>
<FlMenu id="project-actions" Label="Actions">
    <FlMenuItem Icon="FlIcons.Pencil" Shortcut="F2" OnClick="Rename">Rename</FlMenuItem>
    <FlMenuItem Icon="FlIcons.Folder" Disabled>Move to a folder</FlMenuItem>
    <FlMenuSeparator />
    <FlMenuItem Icon="FlIcons.Trash2" Danger command="show-modal" commandfor="confirm-delete">Delete…</FlMenuItem>
</FlMenu>
<p role="status">Last action: @_last</p>

<FlDialog id="confirm-delete" Alert Size="FlSize.Small" Title="Delete this project?" Description="This sample deletes nothing.">
    <Footer>
        <FlButton autofocus command="close" commandfor="confirm-delete">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" Danger command="close" commandfor="confirm-delete">Delete</FlButton>
    </Footer>
</FlDialog>

@code {
    private string _last = "none";

    private void Rename() => _last = "Rename";
}
```

### Checked items and choices

The host owns what is checked. An item tells the host and draws what the host passes back, and the menu stays open for the next choice. The first item is checked and cannot be changed: it still takes focus first, so that it can be found, and Enter and Space leave it as it is. In static mode each item of this menu is a link that asks the server for the new state, so a choice loads the page again and the menu closes. With *Refuse changes* set, the host hears a choice and keeps its state.

```razor
<FlButton popovertarget="view" aria-haspopup="menu">View</FlButton>
<FlMenu id="view" Label="View">
    <FlMenuGroup Label="Columns">
        <FlMenuItem Checked="true" Disabled>Name</FlMenuItem>
        <FlMenuItem @bind-Checked="_owner">Owner</FlMenuItem>
    </FlMenuGroup>
    <FlMenuSeparator />
    <FlMenuGroup Label="Density" @bind-Value="_density">
        <FlMenuItem Choice="comfortable">Comfortable</FlMenuItem>
        <FlMenuItem Choice="compact">Compact</FlMenuItem>
    </FlMenuGroup>
</FlMenu>

@code {
    private bool _owner = true;
    private string? _density = "comfortable";
}
```

### A badge at the end

`Badge` puts a short code after the text of an item, such as the code of a locale, as a neutral badge. It is part of the name of the item.

```razor
<FlButton popovertarget="locale" aria-haspopup="menu">Locale</FlButton>
<FlMenu id="locale" Label="Locale">
    <FlMenuGroup Label="Locale" @bind-Value="_locale">
        <FlMenuItem Choice="en" Badge="EN">English</FlMenuItem>
        <FlMenuItem Choice="fr" Badge="FR">Français</FlMenuItem>
    </FlMenuGroup>
</FlMenu>

@code {
    private string? _locale = "en";
}
```

## Parameters

### FlMenu

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `attribute` | `Required` | The button opens the menu by naming this id in `popovertarget`. Give the button `aria-haspopup="menu"` as well. |
| `Label` | `string?` | `null` | The name of the menu. Without it, pass `aria-labelledby` with the id of the button. |
| `Align` | `FlAlign` | `Start` | The edge of the button that the menu lies along: `End` for a button at the end of a row. |
| `ChildContent` | `RenderFragment?` | `null` | The items, groups and separators. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the menu. Your classes are added to its own. |

### FlMenuItem

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `ChildContent` | `RenderFragment` | `Required` | The words of the item. A typed letter moves to the next item that starts with it. |
| `Icon, IconEnd` | `FlIconDefinition?` | `null` | An icon before the words, and one after them. |
| `Description` | `string?` | `null` | A second, quieter line. |
| `Badge` | `string?` | `null` | A short code at the end of the item, such as the code of a locale, as a neutral badge. It is part of the name of the item. |
| `Shortcut` | `string?` | `null` | The keys shown at the end. The host handles the keys; pass `aria-keyshortcuts` with their names as ARIA spells them. |
| `Danger` | `bool` | `false` | The tone of an action that destroys something. |
| `Disabled` | `bool` | `false` | The item keeps its place and takes focus, and cannot be pressed: it has `aria-disabled`, no link, no submit and no callback. |
| `Busy` | `bool` | `false` | As disabled, with a spinner and `aria-busy`, while the host works. |
| `Href` | `string?` | `null` | Makes the item a link. |
| `Type` | `FlButtonType` | `Button` | `Submit` posts the form around the menu, or the form named in a `form` attribute, with the `name` and `value` of the item. |
| `OnClick` | `EventCallback<MouseEventArgs>` | `None` | The action, in an interactive mode. The menu closes as the item is pressed. |
| `Checked` | `bool?` | `null` | With a value the item is a `menuitemcheckbox` in that state. |
| `CheckedChanged` | `EventCallback<bool>` | `None` | Tells the host the state that a press asks for. The host sets `Checked`, or leaves it to refuse. Works with `@bind-Checked`. |
| `Choice` | `string?` | `null` | Inside a `FlMenuGroup`: the item is a `menuitemradio`, checked when the `Value` of the group is this text. It is not named `Value`, since a submit item needs the native `value` attribute for what it posts. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the button or the link, such as `name`, `value`, `form`, `command` and `commandfor`. |

### FlMenuGroup and FlMenuSeparator

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string?` | `null` | The words over the group, which also name it. |
| `Value` | `string?` | `null` | The `Choice` of the item that is picked, for a group of items with a `Choice`. |
| `ValueChanged` | `EventCallback<string?>` | `None` | Tells the host the value that a press asks for. Works with `@bind-Value`. |
| `ChildContent` | `RenderFragment?` | `null` | The items of the group. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the group. `FlMenuSeparator` has no parameter. |

## Keyboard and ARIA

- **Keyboard.** Enter, Space or Arrow down on the button opens the menu, and focus goes to the first item, also when that item is disabled. Arrow down and up move to the next and the previous item, around the ends; Home and End to the first and the last; a letter to the next item that starts with it. No key skips a disabled item. Enter or Space runs an item and closes the menu; on a checked item or a choice the menu stays open; on a disabled or busy item nothing happens. Escape closes and gives focus back to the button. Tab closes and moves on from the button.

## Spec

- **Element.** `<div class="fl-menu" role="menu" popover>` after its button, which has `popovertarget` and `aria-haspopup="menu"`. An item is a `<button type="button">`, a `<button type="submit">` or an `<a href>` with `role="menuitem"`. A group is a `<div role="group" aria-labelledby>` and a separator is an `<hr>`.
- **Checked state.** The host owns it. A `menuitemcheckbox` has `Checked` and reports through `CheckedChanged`; a `menuitemradio` has a `Choice` in a group that reports through `ValueChanged`. The script never writes `aria-checked`. In static rendering such an item is a link or a submit button, and the server renders the new state.
- **Classes.** `fl-menu`, `--end`; parts `fl-menu__group`, `__label`, `__separator`, `__item` (with `--danger`), `__mark`, `__text`, `__description`, `__badge` (on an `fl-badge`), `__shortcut`.
- **Tokens.** Raised surface, border, text, hover, pressed, danger and disabled colours; item height, space, radius, shadow, type and motion tokens; the focus ring, drawn inside the item. Own: `--fl-menu-area`, `--fl-menu-max-width`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlMenu needs an id: its button opens it by naming that id in popovertarget.
- FlMenu needs a Label, or an aria-labelledby that names its button.
- A FlMenuItem needs ChildContent: the words of the item.
- A FlMenuItem is checked on its own with Checked, or picked in its group with Choice, not both.
- A FlMenuItem with a Choice belongs inside a FlMenuGroup, which holds the value that is picked.
- A FlMenuItem with an Href is a link and cannot use a submit or reset Type.
- A FlMenuGroup belongs inside a FlMenu.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
