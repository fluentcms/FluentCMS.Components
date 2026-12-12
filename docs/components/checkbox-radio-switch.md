# Checkbox, radio and switch

Check several independent choices, choose one from a short list, or turn a setting on and off.

- **Components:** `FlCheckbox`, `FlRadioGroup`, `FlSwitch`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Static: a checked boolean posts true and a checked radio posts its option value. Unchecked and disabled controls do not post. The checkbox's mixed state needs the initializer.

## Examples

### In a form

Save the signup and notification settings. The signup choice is required. Check on server lets you see the server's validation if no signup option was selected.

```razor
@using FluentCMS.Components

<FlField Label="Who can sign up" Required Help="This applies to new accounts.">
    <FlRadioGroup Options="Options" @bind-Value="_signup" />
</FlField>
<FlCheckbox Label="Email me about new accounts" @bind-Value="_notify" />
<FlSwitch Label="Schedule daily invitations" @bind-Value="_schedule" LabelStart />

@code {
    private string? _signup;
    private bool _notify;
    private bool _schedule;
    private static readonly FlRadioOption[] Options =
    [
        new("invited", "Invited people only"),
        new("domain", "Verified domain") { Description = "Verify a work address." },
    ];
}
```

## Parameters

### Parameters and spec

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value / ValueChanged / ValueExpression` | `bool or string?` | | Checkbox and switch take booleans. A radio group takes a nullable string. Bind with `@bind-Value`, or give the expression explicitly for a one-way value. |
| `Label / Description` | `string?` | | Visible checkbox or switch text and its own description. For a single control in a field, the field supplies the label. An unlabelled standalone input needs `aria-label` or `aria-labelledby`. |
| `Disabled` | `bool` | `false` | Disable the control, or every radio in a group. |
| `Indeterminate` | `bool` | `false` | Checkbox only. Toggle the mixed appearance without changing what the boolean submits. |
| `LabelStart` | `bool` | `false` | Switch only. Put the label first and the switch at the end of the row. |
| `Required` | `bool` | `false` | Switch only. Draws the required mark after the label and sets `aria-required`. The switch may still be off. Needs the `Label` of the switch. |
| `Mark / MarkText` | `FlIconDefinition? / string?` | `null` | Switch only. An icon after the label and its required mark, and what it means for a screen reader, read after the label: “(a value per locale)”. Needs the `Label` of the switch. |
| `Options / Horizontal` | `IReadOnlyList<FlRadioOption> / bool` | | Radio group only. Supply choices in order, and optionally lay them out in a wrapping row. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the checkbox or the switch. A radio group takes it to the checked radio, else to the first enabled one. It answers `false` where nothing took focus: the page is not interactive, or the control or group is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | | Use `name` to set the form name. A radio group's `aria-describedby` is kept on the element with the group role, and `required` marks an enabled choice as required even inside a field. A `form` goes on the checkbox, the switch or every radio. |

## Keyboard and ARIA

- **Keyboard.** Space toggles checkbox and switch. Tab enters a radio group and the platform's arrow keys choose an enabled option. Labels activate their own inputs.

## Spec

- **Element.** Native checkbox, or native radios with one shared name and separate option IDs. A switch adds the switch role. A field with radios owns one radiogroup; there is no nested group role or legend.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlCheckbox binds to Boolean values, not strings. (`NotSupportedException`)
- FlRadioGroup requires unique, nonempty option values and nonblank labels.
- A standalone FlRadioGroup needs a nonblank aria-label or aria-labelledby.
- A FlSwitch with a Mark needs a MarkText: the icon alone says nothing to a screen reader.
- Required and Mark are drawn in the Label of the switch; for a switch alone in a field, set them on the FlField.
- FlSwitch binds to Boolean values, not strings. (`NotSupportedException`)

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
