# Segmented

Two to five exclusive choices in one bordered box. It is a group of native radios, so it posts in a form and the arrow keys move through it. It switches what is shown in place; a change of page is a tab or a link.

- **Components:** `FlSegmented`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** Posts as a form field; showing another part of the page on a change needs an interactive mode, or a form that is sent. It never navigates.

## Examples

### Text

Two, three and five choices. Past five, or with long labels, use a select.

```razor
<FlSegmented @bind-Value="period" Options="periods" aria-label="Period" />

@code {
    private string? period = "week";
    private static readonly FlSegmentedOption[] periods =
        [new("day", "Day"), new("week", "Week"), new("month", "Month")];
}
```

### Icon only

With `IconOnly` each option's label, and its count, becomes the name of its radio.

```razor
<FlSegmented @bind-Value="view" IconOnly aria-label="View" Options="@([
    new("list", "List") { Icon = FlIcons.Rows3 },
    new("grid", "Grid") { Icon = FlIcons.LayoutGrid, Count = 12 },
])" />

@code {
    private string? view = "list";
}
```

### A hidden part of a label

`HiddenText` adds to the name of an option what the eye does not need, after its label and before its count: here the width of each preview, read as “Phone (390 pixels)”.

```razor
<FlSegmented @bind-Value="width" Options="widths" Size="FlSize.Small" aria-label="Width" />

@code {
    private string? width = "phone";
    private static readonly FlSegmentedOption[] widths =
    [
        new("phone", "Phone") { HiddenText = "(390 pixels)" },
        new("tablet", "Tablet") { HiddenText = "(820 pixels)" },
        new("full", "Full width"),
    ];
}
```

### In a form

This `EditForm` posts one value as an ordinary form in static mode. The choice is required, so the first post without one is refused.

```razor
@using System.ComponentModel.DataAnnotations

<EditForm EditContext="editContext" FormName="report" OnValidSubmit="Save">
    <DataAnnotationsValidator />
    <FlField Label="Report period" Required>
        <FlSegmented @bind-Value="Report!.Period" Options="periods" />
    </FlField>
    <FlButton Type="FlButtonType.Submit">Save</FlButton>
</EditForm>
<p role="status">@saved</p>

@code {
    [SupplyParameterFromForm(FormName = "report")] private ReportSettings? Report { get; set; }
    private static readonly FlSegmentedOption[] periods = [new("4", "4 weeks"), new("12", "12 weeks"), new("52", "52 weeks")];
    private EditContext editContext = default!;
    private string? saved;

    protected override void OnInitialized() =>
        editContext = new EditContext(Report ??= new()) { ShouldUseFieldIdentifiers = true };

    private void Save() => saved = $"Saved: {Report!.Period} weeks.";

    public sealed class ReportSettings
    {
        [Required(ErrorMessage = "Choose a report period.")]
        public string? Period { get; set; }
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `string?` | `null` | The chosen option's value. Bind with `@bind-Value`. `null` leaves every option unchosen. |
| `Options` | `IReadOnlyList<FlSegmentedOption>` | `required` | Each with a unique nonempty `Value`, a `Label`, an optional `Icon`, `Count`, `HiddenText` (a part of its name that is not shown) and `Disabled`. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `IconOnly` | `bool` | `false` | Shows only the icons; each label, with its count, becomes the name of its radio. Every option needs an icon. |
| `Block` | `bool` | `false` | Fills its container with items of one width. |
| `Disabled` | `bool` | `false` | Disables every choice. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the checked choice, else the first enabled one. It answers `false` where nothing took focus: the page is not interactive, or every choice is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the group. Outside a field it needs `aria-label` or `aria-labelledby`. A `name` of your own, in any case, goes on every radio, and so does a `form`. |

## Keyboard and ARIA

- **ARIA and keys.** The native radio group: Tab enters on the chosen item, or the first when none is chosen; the arrow keys move and choose, skipping disabled items. At the first or the last item the browser decides whether they wrap round, as it does for any radios: Chromium and Firefox wrap, WebKit stops. Required puts `required` on the first enabled radio and `aria-required` on the group.

## Spec

- **Element.** A `div` with `role="radiogroup"`, or in a field the field takes the role. For each option a `label` around a native radio, an optional icon, the label with an optional hidden part, and an optional count.
- **Names and ids.** The radios post under the framework's name or yours. Where the framework gives none (WebAssembly, outside a form that asks for field names) they share one made from the group id, so they stay exclusive. Each radio's id is the group id with `__choice-` and its value, so it survives a reorder.
- **Classes.** `fl-segmented` with `--s`, `--l`, `--icon`, `--block`; parts `fl-segmented__item`, `__control`, `__label`, `__count`.
- **Tokens.** Control height, padding and radius; the surface, border, text, hover, pressed, accent and disabled colours; the focus ring around the item. Own: `--fl-segmented-height`, `-padding`, `-font-size`, `-inset`, `-reach`, `-item-flex`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlSegmented requires unique, nonempty option values and nonblank labels.
- FlSegmented with IconOnly requires an Icon on every option.
- A FlSegmented outside a FlField needs a nonblank aria-label or aria-labelledby.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
