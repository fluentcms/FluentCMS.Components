# Badge

The state of a record, in a word and a tone. The word says the state; the tone and the dot repeat it, so a badge is never read by its colour alone. A badge is text: it is not pressed and takes no focus.

- **Components:** `FlBadge`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** It renders the same markup in every render mode.

## Examples

### Tones

With a dot, in the solid step of the tone, for a state that is live such as the status of a record in a table.

```razor
<FlBadge>Draft</FlBadge>
<FlBadge Tone="FlBadgeTone.Success" Dot>Active</FlBadge>
<FlBadge Tone="FlBadgeTone.Danger" Icon="FlIcons.CircleAlert">Failed</FlBadge>
```

### Square and counts

Small and square, for a short code or a count. A count that stands alone needs hidden text that says what it counts: pass it in the content with `fl-visually-hidden`. The badge does not add that text for you.

```razor
<FlBadge Square>128<span class="fl-visually-hidden"> invoices</span></FlBadge>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Tone` | `FlBadgeTone` | `Neutral` | Neutral, Accent, Success, Warning, Danger, Info or Pending. |
| `Dot` | `bool` | `false` | A mark before the text. |
| `Icon` | `FlIconDefinition?` | `null` | A drawing before the text, in place of the dot. |
| `Square` | `bool` | `false` | The small form for a code or a count. |
| `ChildContent` | `RenderFragment?` | `required` | The text. Your words; the component does not check them. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the span. Your classes are added to its own. |

## Keyboard and ARIA

- **ARIA and keys.** Text. It takes no focus and has no keys. The text names the state; the tone adds nothing a screen reader needs.

## Spec

- **Element.** A `span` around its text.
- **Classes.** `fl-badge`; `--accent`, `--success`, `--warning`, `--danger`, `--info`, `--pending`; `--dot`, `--square`.
- **Tokens.** The soft, border, text and solid steps of each tone, and `--fl-badge-height`, `-padding`, `-radius`, `-font-size`, `-bg`, `-border`, `-fg` and `-mark`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Supply ChildContent: a badge says its state in text.
- Dot and Icon are alternatives; the icon takes the place of the dot.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
