# Disclosure

Show or hide a section without leaving the page. The summary and named groups work even when JavaScript is off.

- **Components:** `FlDisclosure`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** In static SSR the browser owns the state; binding needs Server or WebAssembly interactivity. On older browsers without named groups each item still opens independently.

## Examples

### Plain

```razor
<FlDisclosure>
    <Summary>Advanced options</Summary>
    <ChildContent>Options that most projects leave as they are.</ChildContent>
</FlDisclosure>
```

### Binding

`Open` sets the initial state. Add `@bind-Open` in an interactive mode to keep a model in step with the browser, including when a named sibling closes this item. With an explicit `OpenChanged` callback the caller can decline the change by keeping its previous value. When changing a group from code, set all its bound values so that only the intended member is open. An initial render or a host write does not call `OpenChanged` for that state.

```razor
<FlDisclosure Bordered @bind-Open="_open">
    <Summary>Project access</Summary>
    <ChildContent>Manage who can see this project.</ChildContent>
</FlDisclosure>

@code {
    private bool _open = true;
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Summary` | `RenderFragment` | `Required` | Text or phrasing content that names the disclosure. Keep controls in Actions. The text may be clipped visually, but its full name remains available to assistive technology. |
| `Open` | `bool` | `false` | Renders the native open state. Use with OpenChanged to control it interactively. |
| `OpenChanged` | `EventCallback<bool>` | `None` | Notifies the interactive caller of a native state change. Keep Open unchanged to reject the request. |
| `Bordered` | `bool` | `false` | Draws a bordered surface and full-width body. |
| `Name` | `string?` | `null` | The native exclusive group. Leave it empty for an independent disclosure. |
| `Actions` | `RenderFragment?` | `null` | Independent controls after the summary. Give them accessible names that describe what they do. |
| `ChildContent` | `RenderFragment?` | `null` | The content shown when open. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the details element. Your classes are added to its own. |

## Keyboard and ARIA

- **Keyboard.** Tab reaches the summary. Enter or Space opens or closes it and focus stays there. Tab then reaches any header actions, even when closed. The browser announces the native state.

## Spec

- **Element.** `details` with a first-child `summary`, optional actions, then the content. The decorative chevron is hidden from assistive technology.
- **Classes.** `fl-disclosure`, `--bordered`; parts `__summary`, `__chevron`, `__label`, `__actions`, `__content`.
- **Tokens.** Surface, border, text, hover and pressed colours; control and row height, radius, space, typography, focus ring and motion tokens.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A disclosure needs a Summary with text.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
