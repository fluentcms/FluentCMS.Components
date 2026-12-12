# Date and time

Pick a day, a time, or a day and time with the browser's own controls. The browser chooses the display format; the form sends standard HTML values.

- **Components:** `FlDateInput`, `FlTimeInput`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Static: names, constraints and values are in the document and post without JavaScript.

## Examples

### In a form

Set a period with two labelled inputs and two form names. Save uses the browser's required and range checks. Check on server lets you see the application's validation separately.

```razor
@using FluentCMS.Components

<FlField Label="Start date">
    <FlDateInput @bind-Value="_start" name="start" />
</FlField>
<FlField Label="End date">
    <FlDateInput @bind-Value="_end" name="end" />
</FlField>
<FlField Label="Local reminder">
    <FlDateInput @bind-Value="_reminder" WithTime name="reminder" />
</FlField>
<FlField Label="Quiet time">
    <FlTimeInput @bind-Value="_quiet" Step="1" name="quiet" />
</FlField>

@code {
    private DateOnly? _start;
    private DateOnly? _end;
    private DateTime? _reminder;
    private TimeOnly? _quiet;
}
```

## Parameters

### Parameters and spec

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value / ValueChanged / ValueExpression` | `TValue` | | Bind to a date, local date-time, or time with the type pair above. Give the expression explicitly for a one-way value. |
| `WithTime` | `bool` | `false` | Date input only. Use with DateTime to edit a local date and time. |
| `Min / Max` | `DateTime? or TimeOnly?` | | Inclusive limits, unset by default. The date input takes `DateTime?` for both of its types and renders only the date when `WithTime` is off; the time input takes `TimeOnly?`. Validate application rules on the server as well. |
| `Step` | `int?` | `null` | Time input only: positive seconds. The browser uses one minute when omitted. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `ReadOnly / Disabled` | `bool` | `false` | Read-only values submit normally; disabled controls do not submit. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the input of the date or time (`FlDateInput` and `FlTimeInput`). It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | | Your id or name goes to the input. Give it a field label or a label of its own. A `form` names the form the value posts with. |

## Keyboard and ARIA

- **ARIA and keys.** The field supplies the label and error. The browser owns its editable segments, keyboard commands and picker. A browser without a picker still renders the native input it supports.

## Spec

- **Element.** A native date, datetime-local, or time input in the text-input box.
- **Precision.** The wire values contain hours and minutes, plus seconds and up to milliseconds when present. No offset or time zone is sent.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlDateInput requires … or …? when WithTime is ….
- FlTimeInput requires TimeOnly or TimeOnly?.
- FlTimeInput Step must be a positive number of seconds.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
