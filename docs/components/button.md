# Button

Use a button for an action and a link for a destination. Links and form submissions work without JavaScript. Click callbacks need an interactive render mode.

- **Components:** `FlButton`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** A native link or form needs no script; a click callback requires interactivity.

## Examples

### Variants

Give the main action the primary weight. Use danger for destructive actions at any weight.

```razor
<FlButton>Secondary</FlButton>
<FlButton Variant="FlButtonVariant.Primary">Primary</FlButton>
<FlButton Variant="FlButtonVariant.Subtle" Danger>Delete</FlButton>
```

### With an icon

Place a drawing before or after a label. On the link, the drawing follows the label and the link opens the Icon page.

#### Icon only

Give a square button a name even though it has no visible text. The last two controls show how the same name stays in place when a toggle changes state.

```razor
<FlButton Icon="FlIcons.Funnel">Filter</FlButton>
<FlButton IconEnd="FlIcons.ChevronDown">Options</FlButton>
<FlButton IconOnly Label="Edit" Icon="FlIcons.Pencil" />
```

#### A directional icon

An icon that points along the reading direction, such as an arrow or the side of a panel, turns in right to left with `DirectionalIcon`. It applies to `Icon` and `IconEnd`, not to the spinner.

```razor
<FlButton Variant="FlButtonVariant.Subtle" IconOnly Label="Back" Icon="FlIcons.ArrowLeft" DirectionalIcon Href="/articles" />
<FlButton IconEnd="FlIcons.ArrowRight" DirectionalIcon>Next</FlButton>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Variant` | `FlButtonVariant` | `Secondary` | Secondary, Primary or Subtle. |
| `Danger` | `bool` | `false` | Use the destructive tone. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `Icon` | `FlIconDefinition?` | `null` | Drawing before the label. |
| `IconEnd` | `FlIconDefinition?` | `null` | Drawing after the label. |
| `DirectionalIcon` | `bool` | `false` | The icons point along the reading direction and turn in right to left. |
| `IconOnly` | `bool` | `false` | Show a square with one drawing. Supply `Icon` and `Label`, without `IconEnd` or child content. |
| `Label` | `string?` | `null` | Required accessible name for an icon-only button. For other buttons, use visible child content instead. |
| `Href` | `string?` | `null` | Use a link to this destination. |
| `Type` | `FlButtonType` | `Button` | Button, Submit or Reset. Only applies to buttons. |
| `Pressed` | `bool?` | `null` | Set to true or false for a toggle button. The caller owns its state. Not used on links. |
| `Busy` | `bool` | `false` | Show a spinner and prevent the action without dropping focus. |
| `Disabled` | `bool` | `false` | Prevent activation and remove the control from the tab order. |
| `Block` | `bool` | `false` | Fill the width of the container. |
| `OnClick` | `EventCallback<MouseEventArgs>` | `None` | Run a callback in an interactive mode. |
| `ChildContent` | `RenderFragment?` | `null` | The visible label. Required unless the button is icon only. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the native button, or the link of a button with `Href`. It answers `false` where nothing took focus: the page is not interactive, or the button is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the native element. Your classes are added to its own; its action and ARIA state cannot be overridden. |

## Keyboard and ARIA

- **ARIA and keys.** Enter or Space activates a button; Enter follows a link. Icon-only buttons use `aria-label`. Toggles expose `aria-pressed`.

## Spec

- **Element.** A native `button`, or an `a` for a destination. Other attributes go on that element.
- **Unavailable.** Busy controls expose `aria-busy` and `aria-disabled`. Disabled buttons use `disabled`. Unavailable links keep their link role but have no `href`.
- **Classes.** `fl-button` with `--primary`, `--subtle`, `--danger`, `--s`, `--l`, `--icon` or `--block`. Spinner: `fl-button__spinner`. A directional icon carries `fl-icon--directional`.
- **Tokens.** Control height, padding and radius; the surface, text, accent, danger and disabled colours; and the shared focus ring and halo. The button exposes `--fl-button-height`, `--fl-button-bg`, `--fl-button-fg` and the other button tokens.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- IconOnly requires a nonblank Label.
- IconOnly requires Icon, without IconEnd or ChildContent.
- Label is for IconOnly; use ChildContent for a visible label.
- Supply ChildContent for a visible label, or use IconOnly with Icon and Label.
- A link cannot set Pressed or use a submit/reset Type.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
