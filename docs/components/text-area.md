# Text area

Several lines of text. It has the border, the padding and the states of the text input, and a field gives it its label and its counter. It posts as a form field in static rendering.

- **Components:** `FlTextArea`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Posts as a form field. The counter shows the rendered length in static mode and follows typing in an interactive one.

## Examples

### In a field

The number of rows comes from `Rows`. With `MaxLength` in a field, the counter is part of the field's description. Enter starts a new line; Tab leaves the control.

```razor
<FlField Label="Description" Help="Shown under the name in lists.">
    <FlTextArea @bind-Value="project.Description" Rows="4" MaxLength="500" />
</FlField>
```

### In a form

This `EditForm` posts as an ordinary form in static mode. The lines you type arrive as they are; the browser sends each line break as CR LF.

```razor
<EditForm EditContext="editContext" FormName="notes" OnValidSubmit="Save">
    <DataAnnotationsValidator />
    <FlField Label="Release notes" Required>
        <FlTextArea @bind-Value="Notes!.Body" Rows="4" MaxLength="200" />
    </FlField>
    <FlButton Type="FlButtonType.Submit">Save</FlButton>
</EditForm>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `string?` | `null` | Bind with `@bind-Value`. A one-way value also needs `ValueExpression`. |
| `Rows` | `int` | `3` | The height at rest, in lines. 1 or more. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `AutoGrow` | `bool` | `false` | Grows with its content and has no handle. |
| `Mono` | `bool` | `false` | For a value that is code. |
| `ReadOnly` | `bool` | `false` | Focusable and posted, but not editable. |
| `Disabled` | `bool` | `false` | Not focusable and not posted. |
| `MaxLength` | `int?` | `null` | The native limit. In a field it also shows the counter. |
| `AdvisoryMaxLength` | `int?` | `null` | A limit the field's counter counts against without enforcing it, so a longer paste stays whole. Not larger than `MaxLength`. See [Updating while typing](field.md). |
| `UpdateOnInput` | `bool` | `false` | Sends the value to .NET on every input event instead of on change. An unfinished composition is held back until it ends. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `textarea`; your `class` joins its own and a `name` of your own, in any case, replaces the one from the expression. |

## Keyboard and ARIA

- **ARIA and keys.** A native multi-line text box, named by its field's label or by `aria-label`. Enter starts a new line; Tab leaves. Invalid: `aria-invalid="true"`. The counter is the field's meta, listed in `aria-describedby`.

## Spec

- **Element.** A native `textarea` with the class itself: it needs no box, since it holds no icon, affix or action.
- **Classes.** `fl-textarea` with `--s`, `--l`, `--mono`, `--auto`.
- **Tokens.** Control height, padding and radius; the surface, border, text, danger and disabled colours; the focus ring on the border. Own: `--fl-textarea-height`, `-padding`, `-padding-block`, `-font-size`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlTextArea needs Rows of 1 or more.
- FlTextArea needs an AdvisoryMaxLength of 0 or more, and no larger than MaxLength.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
