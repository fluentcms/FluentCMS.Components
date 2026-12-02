# Progress

How far a task is: an upload, an import, a quota. With a value it shows the part that is done; without one it shows only that the task runs. It is a native `progress`, so the value and the maximum come from its attributes.

- **Components:** `FlProgress`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The component renders the same markup in every render mode; a host that changes the value needs an interactive mode.

## Examples

### With a value, and without

0, 25, 60 and 100 percent, then without a value: a part of the track travels along it, and stands still as a dashed track under reduced motion. Zero is a value: the bar is empty but it is a bar with a known end. With no `Value` the end is not known, and the bar has no value for assistive technology to read.

```razor
<FlProgress Label="Import" Value="25" />
<FlProgress Label="Import" Value="0" />
<FlProgress Label="Working" />
```

### With a label and a figure

The label, the figure and the help are those of a field: the label names the bar, and the figure stands at the end of the label row. A figure that is not a percentage is also the `ValueText`, so it is read as it is shown. The component does not draw the label; give the bar an `id` and point a `label` at it, or give it a `Label`.

```razor
<div class="fl-field">
    <label class="fl-field__label" for="storage">Storage</label>
    <FlProgress id="storage" Tone="FlBadgeTone.Warning" Value="17.2" Max="20" ValueText="17.2 of 20 GB" />
    <span class="fl-field__meta">17.2 of 20 GB</span>
</div>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `double?` | `null` | The part that is done, from 0 to `Max`. Without it the end is not known. |
| `Max` | `double` | `100` | The whole task. Greater than 0. |
| `Label` | `string?` | `null` | The name of the bar, as `aria-label`. Omit it where a `label` points at the id, or `aria-labelledby` names the bar. |
| `ValueText` | `string?` | `the percentage` | The figure as it is shown and read, such as "17.2 of 20 GB". Also `aria-valuetext`. |
| `ShowValue` | `bool` | `false` | Draw the figure beside the bar. With no value it says Loading. |
| `Tone` | `FlBadgeTone` | `Accent` | Accent, Neutral, Success, Warning, Danger, Info or Pending. |
| `Size` | `FlSize` | `Medium` | Medium or Small. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `progress`; your classes are added. |

## Spec

- **Element.** `progress.fl-progress` with `value` and `max`; with no value, no `value` attribute. Its content is the figure, for a browser that does not draw it.
- **Name and value.** The native progress bar role. It is named by a `label`, `aria-labelledby` or `aria-label`. A figure that is not a percentage is the `aria-valuetext`. There are no keys and no focus.
- **Motion.** The bar without a value moves along its track, and under reduced motion it is a still, dashed track.
- **Culture.** The percentage is library text, so it is written in the UI culture, with that culture's own convention (`40%` in en-US, `40 %` in de-DE, `%40` in tr-TR). The numeric `value` and `max` never follow a culture. A host that renders on a server and in a client gives both the same culture, as this gallery does in its two `Program.cs` files; otherwise the figure changes when the page becomes interactive. A `ValueText` you pass is shown as it is.
- **Not here.** No toast, no service and no upload. The component draws a number the host gives it.
- **Classes.** `fl-progress` with `--neutral`, `--success`, `--warning`, `--danger`, `--info`, `--pending`, `--s`. Own: `--fl-progress-height`, `-track`, `-fill`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Max must be a number greater than 0.
- Value must be from 0 to Max (…); omit it when the end of the task is not known.
- A progress bar is Medium or Small.
- Give the bar a Label or an aria-label, not both.
- A progress bar needs a Label, an aria-label, aria-labelledby or an id that a <label for> points at, to have a name.
- Label must contain text, or be omitted.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
