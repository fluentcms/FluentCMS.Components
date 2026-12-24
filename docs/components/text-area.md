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
    <FlTextArea @bind-Value="description" Rows="4" MaxLength="500" />
</FlField>

@code {
    private string? description = "Figures and notes for the first quarter, with the plan for the next one.";
}
```

### A value to copy, and a secret

`Copyable` and `Secret` work as on the [text input](text-input.md). The buttons lie inside the text area at the end of its first line, and a hidden secret keeps the height of its rows under the mask.

```razor
<FlField Label="Recovery codes" Help="Each code works once.">
    <FlTextArea Value="@codes" ValueExpression="() => codes" Rows="4" ReadOnly Mono Secret Copyable />
</FlField>

@* Once on the page or in its layout: it announces the result of Copy in an interactive mode. *@
<FlToastRegion />

@code {
    private readonly string codes = "4F7K-Q2MZ\n9XTR-8C3D\nH6WB-1PLE\nZ5NV-7GYA";
}
```

### In a form

This `EditForm` posts as an ordinary form in static mode. The lines you type arrive as they are; the browser sends each line break as CR LF.

```razor
@using System.ComponentModel.DataAnnotations

<EditForm EditContext="editContext" FormName="notes" OnValidSubmit="Save">
    <DataAnnotationsValidator />
    <FlField Label="Release notes" Required>
        <FlTextArea @bind-Value="Notes!.Body" Rows="4" MaxLength="200" />
    </FlField>
    <FlButton Type="FlButtonType.Submit">Save</FlButton>
</EditForm>
<p role="status">@saved</p>

@code {
    [SupplyParameterFromForm(FormName = "notes")] private ReleaseNotes? Notes { get; set; }
    private EditContext editContext = default!;
    private string? saved;

    protected override void OnInitialized()
    {
        Notes ??= new() { Body = "Faster search\nA new theme" };
        editContext = new EditContext(Notes) { ShouldUseFieldIdentifiers = true };
    }

    private void Save() => saved = $"Saved {Notes!.Body?.Split('\n').Length ?? 0} lines.";

    public sealed class ReleaseNotes
    {
        [Required(ErrorMessage = "Write at least one change.")] public string? Body { get; set; }
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `string?` | `null` | Bind with `@bind-Value`. A one-way value also needs `ValueExpression`. |
| `Rows` | `int` | `3` | The height at rest, in lines. 1 or more. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `AutoGrow` | `bool` | `false` | Grows with its content and has no handle. |
| `Mono` | `bool` | `false` | For a value that is code. |
| `Copyable` | `bool` | `false` | Adds Copy, which writes the value to the clipboard and announces the result. Left out where scripting is off. |
| `Secret` | `bool` | `false` | Hides the value behind a mask until Show value is pressed. Needs `ReadOnly`. The value shows where scripting is off. |
| `ReadOnly` | `bool` | `false` | Focusable and posted, but not editable. |
| `Disabled` | `bool` | `false` | Not focusable and not posted. |
| `MaxLength` | `int?` | `null` | The native limit. In a field it also shows the counter. |
| `AdvisoryMaxLength` | `int?` | `null` | A limit the field's counter counts against without enforcing it, so a longer paste stays whole. Not larger than `MaxLength`. See [Updating while typing](field.md). |
| `UpdateOnInput` | `bool` | `false` | Sends the value to .NET on every input event instead of on change. An unfinished composition is held back until it ends. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the textarea. It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `textarea`; your `class` joins its own and a `name` of your own, in any case, replaces the one from the expression. A `form` names the form the value posts with. |

## Keyboard and ARIA

- **ARIA and keys.** A native multi-line text box, named by its field's label or by `aria-label`. Enter starts a new line; Tab leaves. Invalid: `aria-invalid="true"`. The counter is the field's meta, listed in `aria-describedby`.

## Spec

- **Element.** A native `textarea` with the class itself: it needs no box, since it holds no icon or affix. With Copy or Secret it lies in a `div.fl-textarea-box` with its mask and its buttons.
- **Classes.** `fl-textarea` with `--s`, `--l`, `--mono`, `--auto`; `fl-textarea-box` with `__mask`, `__actions` and `__action`.
- **Tokens.** Control height, padding and radius; the surface, border, text, danger and disabled colours; the focus ring on the border. Own: `--fl-textarea-height`, `-padding`, `-padding-block`, `-font-size`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlTextArea needs Rows of 1 or more.
- FlTextArea hides a Secret that is ReadOnly.
- FlTextArea needs an AdvisoryMaxLength of 0 or more, and no larger than MaxLength.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
