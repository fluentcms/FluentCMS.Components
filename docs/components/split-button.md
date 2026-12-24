# Split button

A main action, and beside it a toggle that opens a menu of actions of the same kind. They are two buttons with two names: the action never opens the menu, and the toggle never runs the action.

- **Components:** `FlSplitButton`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** The browser opens, closes and places the menu, and a link or a submit action works with no script. `OnClick` needs an interactive mode.

## Examples

### Variants

Each half is a tab stop. Enter and Space on the action run it. Enter, Space and Arrow down on the toggle open the menu, which lies along the end edge of the whole button. The line under the buttons counts what .NET heard in an interactive mode. Publish stays busy until its work is finished: the action keeps focus, and the toggle is disabled for that time.

```razor
<FlSplitButton ToggleLabel="More ways to save" OnClick="Save">
    <ChildContent>Save</ChildContent>
    <Menu>
        <FlMenuItem Icon="FlIcons.Copy" OnClick="SaveCopy">Save as a copy</FlMenuItem>
        <FlMenuSeparator />
        <FlMenuItem Icon="FlIcons.Undo2" Danger OnClick="Discard">Discard changes</FlMenuItem>
    </Menu>
</FlSplitButton>
<p role="status">Saved: @_saves · Menu action: @_chosen</p>

@code {
    private int _saves;
    private string _chosen = "none";

    private void Save() => _saves++;
    private void SaveCopy() => _chosen = "Save as a copy";
    private void Discard() => _chosen = "Discard changes";
}
```

### A link or a post, with no script

With an `Href` the action is a link, and with `Type="Submit"` it posts its form, so neither needs an interactive mode or JavaScript. The items of the menu do the same. The submit action below carries a name and a value through `ActionAttributes`, so the server can tell it from the items. The action comes before the items in the page, so it is also the button that Enter in a field of the form presses. In an interactive mode Blazor takes the submit of a form, and the name of the pressed button does not reach .NET; use `OnClick` there.

```razor
<form method="post" @formname="entry" @onsubmit="Save">
    <AntiforgeryToken />
    <FlSplitButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit" ActionAttributes="SaveAttributes" ToggleLabel="More ways to save the entry">
        <ChildContent>Save entry</ChildContent>
        <Menu>
            <FlMenuItem Type="FlButtonType.Submit" name="do" value="save-and-close">Save and close</FlMenuItem>
        </Menu>
    </FlSplitButton>
</form>
<p role="status">Posted: @_posted</p>

@code {
    private static readonly IReadOnlyDictionary<string, object> SaveAttributes =
        new Dictionary<string, object> { ["name"] = "do", ["value"] = "save" };

    [SupplyParameterFromForm(FormName = "entry", Name = "do")]
    private string? Do { get; set; }

    private string _posted = "nothing yet";

    // Do is null in an interactive mode: the name of the pressed button reaches .NET only with a post.
    private void Save() => _posted = Do ?? "no name";
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `ChildContent` | `RenderFragment` | `Required` | The words of the action. They also name the group. |
| `ToggleLabel` | `string` | `Required` | The name of the toggle and of its menu. It must say what the menu holds, not repeat the action. |
| `Menu` | `RenderFragment` | `Required` | The items of the menu: `FlMenuItem`, `FlMenuGroup` and `FlMenuSeparator`. |
| `Variant` | `FlButtonVariant` | `Secondary` | `Secondary` or `Primary`, for both halves. |
| `Size` | `FlSize` | `Medium` | The size of both halves. |
| `Icon` | `FlIconDefinition?` | `null` | An icon before the words of the action. |
| `OnClick` | `EventCallback<MouseEventArgs>` | `None` | The action, in an interactive mode. The toggle never calls it. |
| `Href` | `string?` | `null` | Makes the action a link. |
| `Type` | `FlButtonType` | `Button` | `Submit` makes the action post its form. |
| `Disabled` | `bool` | `false` | Disables both halves. |
| `Busy` | `bool` | `false` | The action is busy as a button is, and the toggle is disabled. |
| `ActionAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes for the action, such as `name`, `value` and `form`. It cannot be given a `popovertarget`, or a `commandfor` that names the menu. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the group. An `id` also names the parts: `id__action`, `id__toggle` and `id__menu`. |

## Keyboard and ARIA

- **Keyboard.** Two tab stops. Enter and Space on the action run it and leave the menu closed. Enter, Space and Arrow down on the toggle open the menu and leave the action alone; focus moves to the first item. Escape, or a choice in the menu, closes it and gives focus back to the toggle. The keys inside the menu are those of the menu.

## Spec

- **Element.** `<div class="fl-split-button" role="group">` around two `FlButton`: the action, and the toggle with `popovertarget` and `aria-haspopup="menu"`. The `FlMenu` follows the group.
- **Names.** The group is named by its action. The toggle has no text, so `ToggleLabel` is its name and the name of the menu.
- **Classes.** `fl-split-button`, `--primary`; parts `fl-split-button__action` and `fl-split-button__toggle`, each on an `fl-button` with its own variant and size.
- **Tokens.** `--fl-border-width`, `--fl-color-pressed`, `--fl-z-raised`. Own: `--fl-split-button-seam`, `--fl-split-button-open`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlSplitButton needs a ToggleLabel: the toggle has no text, and its name must differ from that of the action.
- FlSplitButton needs ChildContent, the words of its action, and a Menu with its items.
- A split button is Secondary or Primary.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
