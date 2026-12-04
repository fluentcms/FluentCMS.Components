# Tag

A value a user gave, such as a label or a recipient. It is plain text until you make it removable. A removable tag needs a way to remove: a form that posts, which works everywhere, or a click callback, which needs an interactive render mode. A removable tag with neither is rejected, so it never shows a button that does nothing.

- **Components:** `FlTag`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** A plain tag is text. Removal posts a form in static rendering and runs `OnRemove` in an interactive mode. No inert buttons: a removable tag must have one of the two.

## Examples

### Remove with a form

Without script, a removal is a form. `RemoveSubmit` makes the button a submit button, and `RemoveAttributes` gives it the name and value the server reads. Here a `GET` form adds the removed key to the address and carries the earlier ones in hidden fields, so each removal adds to the last. Focus then belongs to the new document.

```razor
<form method="post" action="/labels/remove">
    <ul class="fl-tag-list" aria-label="Labels">
        <FlTag InList Text="Design" Removable RemoveSubmit
               RemoveAttributes="@(new Dictionary<string, object> { ["name"] = "remove", ["value"] = "design" })" />
    </ul>
</form>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Text` | `string` | `required` | The value. Your data, never translated. Must have text. |
| `Icon` | `FlIconDefinition?` | `null` | A drawing before the text. |
| `InList` | `bool` | `false` | Render an `li` for your `ul.fl-tag-list`, in place of a `span`. |
| `Removable` | `bool` | `false` | Add the remove button. Needs `OnRemove` or `RemoveSubmit`. |
| `OnRemove` | `EventCallback` | `None` | Run when the button is activated. Needs an interactive mode. |
| `RemoveSubmit` | `bool` | `false` | Make the button submit the form it is in. The alternative to `OnRemove`, and the one that works in static rendering. |
| `RemoveAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Attributes for the button, such as `name`, `value` or `form`. Its type, name, class and disabled state stay the component's. |
| `RemoveLabel` | `string?` | `null` | The whole accessible name of the button, in place of the translated Remove {0}. |
| `Disabled` | `bool` | `false` | Disable the remove button and show the tag as disabled. Needs `Removable`. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the tag. Your classes are added to its own. |

`FocusRemoveAsync()` focuses the remove button of a tag you hold a reference to. Call it after your list has rendered and only in an interactive mode; without one the framework throws. It also throws for a tag that is not removable. Blazor adds its own marker attribute (`_bl_…`) to a button whose reference is captured; that is the only difference from the prerendered markup.

## Keyboard and ARIA

- **Keys and focus.** Enter and Space activate the button. After a removal the host decides where focus goes; `FocusRemoveAsync` and your own control are the tools. A disabled button is not a Tab stop.

## Spec

- **Element.** A `span`, or an `li` in a `ul.fl-tag-list` that you name. The text is in `fl-tag__label`, with `dir="auto"` so that a value in the other direction is cut at its own end; markup written by hand needs it too. Remove is a native `button`.
- **Name.** The remove button is named Remove and the value, from `FlText.Remove`, so a host can translate it. The value is not translated. The drawing inside is hidden from assistive technology, so the name is spoken once.
- **Not included.** A tooltip for a cut value, a tag that is itself a link, and the add control. The first needs the tooltip of a later release.
- **Classes.** `fl-tag`; parts `fl-tag__label` and `fl-tag__remove`; `fl-tag-list`.
- **Tokens.** Surface, border, text, hover, pressed and disabled colours, the shared focus ring, and `--fl-tag-height` and `--fl-tag-padding`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- This tag has no remove button to focus.
- Text must contain the value of the tag.
- … is for a removable tag; set Removable.
- RemoveLabel must contain text, or be omitted.
- Choose OnRemove or RemoveSubmit, not both.
- A removable tag needs OnRemove (interactive) or RemoveSubmit inside a form (static); otherwise its button does nothing.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
