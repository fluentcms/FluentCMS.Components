# Icon

A Lucide drawing in the colour of the surrounding text. Use an icon beside a word, or give it a label when it stands alone.

- **Components:** `FlIcon`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Static

## Examples

### Sizes

```razor
<FlIcon Icon="FlIcons.Search" Size="FlSize.Small" />
<FlIcon Icon="FlIcons.Search" />
<FlIcon Icon="FlIcons.Search" Size="FlSize.Large" />
```

### Colour and labels

These drawings inherit their text colour. Their words give them meaning, so a screen reader skips the icons.

When the icon is the only content, give it a label. This one is announced as “Search”. It is an image, not a button.

```razor
<FlIcon Icon="FlIcons.Search" Label="Search" />
```

### Direction and motion

Mark an arrow as directional when it means “next”. It points along the reading direction. A spinner turns in either direction of text, but stays still when reduced motion is requested.

```razor
Next <FlIcon Icon="FlIcons.ArrowRight" Directional />
<FlIcon Icon="FlIcons.LoaderCircle" Spin /> Loading
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Icon` | `FlIconDefinition` | `Required` | The drawing, such as `FlIcons.Search`. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `Label` | `string?` | `null` | Accessible name for an icon that stands alone. |
| `Directional` | `bool` | `false` | Mirror the drawing in right-to-left text. |
| `Spin` | `bool` | `false` | Turn continuously unless the reader prefers reduced motion. |

## Keyboard and ARIA

- **ARIA and keys.** Decorative: `aria-hidden="true"`. With a label: `role="img"` and `aria-label`. The icon never takes focus.

## Spec

- **Element.** An inline `svg` with a `0 0 24 24` view box. Its drawing is embedded, with no external sprite. Host attributes go on the SVG.
- **Classes.** `fl-icon`, `fl-icon--s`, `fl-icon--l`, `fl-icon--directional`, `fl-icon--spin`
- **Tokens.** `--fl-icon-size-s`, `--fl-icon-size-m`, `--fl-icon-size-l`, `--fl-icon-stroke` and `--fl-duration-spin`. The component sets `--fl-icon-size` for the current size.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
