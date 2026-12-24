# Number input

A quantity that is typed or stepped. It is the box of the text input around a native number input, with two step buttons of its own. A number that is a name, such as a code or a phone number, is a text input.

- **Components:** `FlNumberInput`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The input types, steps with the arrow keys and posts. The step buttons use the library's script and are left out where scripting is off.

## Examples

### Parts

With the step buttons; with a unit as an affix; with a prefix and the digits at the end, for amounts compared down a column; without step buttons. The step buttons stay out of the tab order: the arrow keys do their work.

```razor
<FlNumberInput @bind-Value="quantity" Min="0" Max="99" aria-label="Quantity" />
<FlNumberInput @bind-Value="weight" Min="0" Step="0.5m" Suffix="kg" aria-label="Weight" />
<FlNumberInput @bind-Value="price" Step="0.01m" Prefix="USD" AlignEnd aria-label="Price" />

@code {
    private int quantity = 12;
    private decimal weight = 12.5m;
    private decimal price = 240.00m;
}
```

### Updating while typing

With `UpdateOnInput` the value reaches .NET on every input event instead of on change, as on `FlTextInput`, so a guard for unsaved changes sees a number that is typed and not yet left. A text that is not a number yet, such as `-` or `1e`, sends nothing and stays in the box as typed; the parsing error waits for change. Blank is a cleared value: `null` for a nullable type. In static mode nothing runs until the form is posted, and the form posts the native value.

```razor
<FlField Label="Requests per minute" Help="Leave blank for no limit.">
    <FlNumberInput @bind-Value="rate" Min="1" UpdateOnInput />
</FlField>
<p>Value in .NET: @(rate?.ToString() ?? "none")</p>

@code {
    private int? rate = 60;
}
```

### In a form

This `EditForm` posts as an ordinary form in static mode. The browser shows a number in its own locale and posts it with a dot, so .NET reads it the same in every culture. Blank is no value; 0 is zero. Your plan allows 20 seats, so the server refuses more even where the input allows 50.

```razor
@using System.ComponentModel.DataAnnotations

<EditForm EditContext="editContext" FormName="plan" OnValidSubmit="Save">
    <DataAnnotationsValidator />
    <FlField Label="Seats" Required Help="Up to 20 on your plan.">
        <FlNumberInput @bind-Value="Plan!.Seats" Min="1" Max="50" />
    </FlField>
    <FlField Label="Daily limit" Help="Leave blank for no limit.">
        <FlNumberInput @bind-Value="Plan!.Limit" Min="0" />
    </FlField>
    <FlButton Type="FlButtonType.Submit">Save</FlButton>
</EditForm>
<p role="status">@saved</p>

@code {
    [SupplyParameterFromForm(FormName = "plan")] private PlanSettings? Plan { get; set; }
    private EditContext editContext = default!;
    private string? saved;

    protected override void OnInitialized() =>
        editContext = new EditContext(Plan ??= new()) { ShouldUseFieldIdentifiers = true };

    private void Save() => saved = $"Saved {Plan!.Seats} seats, daily limit {Plan.Limit?.ToString() ?? "none"}.";

    public sealed class PlanSettings
    {
        [Range(1, 20, ErrorMessage = "Your plan allows from 1 to 20 seats.")] public int Seats { get; set; } = 5;
        public int? Limit { get; set; }
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `TValue` | `default` | Bind with `@bind-Value`. `TValue` is `int`, `long`, `short`, `float`, `double` or `decimal`, or one of them nullable; any other type throws. Blank is `null` for a nullable type and a parsing error otherwise. |
| `Min` | `decimal?` | `null` | The native `min`. |
| `Max` | `decimal?` | `null` | The native `max`. |
| `Step` | `decimal?` | `null` | The native `step`. Without it a whole-number type steps by 1, and a fractional type accepts any value and has no step buttons. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `Prefix` | `string?` | `null` | Fixed text before the value, such as a currency. |
| `Suffix` | `string?` | `null` | Fixed text after the value, such as a unit. |
| `ShowSteps` | `bool` | `true` | The two step buttons. |
| `AlignEnd` | `bool` | `false` | The digits at the end. |
| `ReadOnly` | `bool` | `false` | Focusable and posted, but not editable; the steps are off. |
| `Disabled` | `bool` | `false` | Not focusable and not posted. |
| `UpdateOnInput` | `bool` | `false` | Sends the value to .NET on every input event instead of on change. A text that is not a number yet sends nothing and stays as typed; the parsing error waits for change. |
| `ParsingErrorMessage` | `string` | `The {0} field must be a number.` | As on the framework's `InputNumber`: the message for text that is not a number. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the input, not its step buttons. It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | `class` goes on the box; the rest on the input. A `name` of your own, in any case, replaces the one from the expression. A `form` names the form the value posts with. |

## Keyboard and ARIA

- **ARIA and keys.** A native spin button with `min`, `max` and `step`. Arrow up and down step the value. The step buttons are named Decrease and Increase, have `tabindex="-1"` and are `disabled` at a limit. In a field the affix is in `aria-describedby`, after the help.

## Spec

- **Element.** A `span` box around a native `input type="number"`, an optional affix, then two step `button`s: decrease, increase.
- **Ids.** In a field the affixes are `<control id>__prefix` and `__suffix`, beside the field's own parts.
- **Classes.** `fl-number-input` beside `fl-input`, `--end`; `fl-input--short` for a short value; parts `fl-number-input__control`, `__step`. Sizes and affixes are those of `fl-input`.
- **Tokens.** The box's tokens, and `--fl-number-input-step-size` and `-align` of its own.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- The type '…' is not a supported numeric type.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
