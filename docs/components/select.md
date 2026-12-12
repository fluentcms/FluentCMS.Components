# Select

Pick one value from a short list. The browser opens its own picker, and the control works in a form without JavaScript.

- **Components:** `FlSelect`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Static: options and selected value are in the document and post without JavaScript.

## Examples

### In a form

Save the workspace language. Native validation requires a language before Save; Check on server lets the form reach its validator even with an empty choice. The fallback uses a host-supplied name; the disabled billing field is not submitted.

```razor
@using FluentCMS.Components

<FlField Label="Default language" Required>
    <FlSelect Options="Languages" @bind-Value="_language" Placeholder="Choose a language" />
</FlField>

@code {
    private string? _language = "en";
    private static readonly FlSelectOption[] Languages =
    [
        new("en", "English (EN)"),
        new("fr", "French (FR)"),
        new("de", "German (DE)"),
    ];
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Options` | `IReadOnlyList<FlSelectOption>` | | The single source of choices. Give each option a unique nonempty string value and a label, with optional Group and Disabled settings. No child option markup. |
| `Value / ValueChanged / ValueExpression` | `string?` | | Use `@bind-Value`, or give the expression explicitly for a one-way value. |
| `Placeholder` | `string?` | `null` | Text for the empty choice. Providing it keeps a way to clear an optional choice. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `Disabled` | `bool` | `false` | Disable the whole select. Disabled options are shown but cannot be chosen. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the native select. It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Pass an `id`, `name`, or label and description references to the native select. A host `name` wins in any case; your class goes on the box. A `form` names the form the value posts with. |

## Keyboard and ARIA

- **ARIA and keys.** The browser owns the picker and its keys. The field connects the label, messages and required state; the select has no custom popup or keyboard handling.

## Spec

- **Element.** One native select with options, optional optgroups, and a decorative chevron that takes no pointer or keyboard input.
- **Classes.** fl-select, fl-select--s, fl-select--l; parts fl-select__control and fl-select__chevron.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlSelect reserves the empty value for its placeholder.
- FlSelect option values must be unique.
- FlSelect option and group labels must not be blank.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
