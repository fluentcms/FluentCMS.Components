# Text input

One line of text in a bordered box, with an optional icon, fixed text before or after the value, and actions. It posts as a form field in static rendering.

- **Components:** `FlTextInput`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The value posts with its form. The clear and show actions use the library's script and are hidden where scripting is off; the input still works without them. The host's actions are its own and stay.

## Examples

### Parts

Outside a field, give the input a name with `aria-label`. The actions are buttons after the input in the tab order. They need the library's script, and are left out where scripting is off.

```razor
<FlTextInput @bind-Value="query" Icon="FlIcons.Search" placeholder="Search" aria-label="Search" />
<FlTextInput @bind-Value="site" Prefix="https://" aria-label="Web address" />
<FlTextInput @bind-Value="title" Clearable aria-label="Title" />
<FlTextInput @bind-Value="password" Type="FlTextInputType.Password" aria-label="Password" />
```

### An action of the host

The `Actions` slot puts buttons of the host in the box, after the value and after the box's own actions. A button there takes the class `fl-input__action`, which gives it the height of the box, its hover, its focus ring and the accent of a pressed toggle. It has a name of its own, and acts as the host makes it: by a callback, or as a submit button of a form where no code runs. Unlike Clear, it stays where scripting is off and on a read-only input, as a Copy beside an identifier would.

Here the slug follows the title while it is locked. The lock is a toggle with `aria-pressed` and a tooltip. In an interactive mode .NET hears the press; without one the lock is a submit button of a form, and the address holds the state.

```razor
<FlTextInput @bind-Value="slug" Mono ReadOnly="locked" aria-label="Slug">
    <Actions>
        <FlTooltip Text="Lock to the title" RepeatsName Context="trigger">
            <button class="fl-input__action" type="button" aria-label="Lock the slug to the title"
                    aria-pressed="@(locked ? "true" : "false")" @attributes="trigger.Attributes" @onclick="ToggleLock">
                <FlIcon Icon="@(locked ? FlIcons.Lock : FlIcons.LockOpen)" />
            </button>
        </FlTooltip>
    </Actions>
</FlTextInput>

@code {
    private void ToggleLock()
    {
        locked = !locked;
        if (locked) slug = Slugs.From(title);
    }
}
```

### Search field

Search is a pattern, not a component of its own: a `search` input in a form with the search role. The list and how it filters belong to the page. Enter submits the form; the clear action shows when there is something to clear.

```razor
<form role="search" aria-label="Projects" method="get" action="projects">
    <FlTextInput Type="FlTextInputType.Search" Icon="FlIcons.Search" Clearable @bind-Value="Query" name="q"
                 placeholder="Search projects" aria-label="Search projects" />
    <FlButton Type="FlButtonType.Submit">Search</FlButton>
</form>

@code {
    [SupplyParameterFromQuery(Name = "q")] private string? Query { get; set; }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `string?` | `null` | Bind with `@bind-Value`. A one-way value also needs `ValueExpression`. |
| `Type` | `FlTextInputType` | `Text` | Text, Email, Url, Tel, Password or Search. A password gets its show action; Search uses the search field pattern. |
| `Size` | `FlSize` | `Medium` | Small, Medium or Large. |
| `Icon` | `FlIconDefinition?` | `null` | A decorative drawing at the start. Not with `Prefix`. |
| `Prefix` | `string?` | `null` | Fixed text before the value. |
| `Suffix` | `string?` | `null` | Fixed text after the value. |
| `Clearable` | `bool` | `false` | Adds a Clear action. It is left out while read-only. |
| `Mono` | `bool` | `false` | For a value that is code: a path, a key, an identifier. |
| `ReadOnly` | `bool` | `false` | Focusable and posted, but not editable. |
| `Disabled` | `bool` | `false` | Not focusable and not posted. |
| `MaxLength` | `int?` | `null` | The native limit. In a field it also shows the counter. |
| `AdvisoryMaxLength` | `int?` | `null` | A limit the field's counter counts against without enforcing it, so a longer paste stays whole. Not larger than `MaxLength`. See [Updating while typing](field.md). |
| `Actions` | `RenderFragment?` | `null` | Buttons of the host, in the box after the value and its own actions. Each takes the class `fl-input__action` and a name of its own; a toggle carries `aria-pressed`. They stay where scripting is off and on a read-only input. |
| `UpdateOnInput` | `bool` | `false` | Sends the value to .NET on every input event instead of on change. An unfinished composition is held back until it ends. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | `class` goes on the box. Other attributes, such as `name`, `placeholder`, `autocomplete` and `aria-label`, go on the input; a `name` of your own replaces the one from the expression. |

## Keyboard and ARIA

- **ARIA and keys.** A native text box, named by its field's label or by `aria-label`. Invalid: `aria-invalid="true"`. An action is a `button` with its own name; Show password and a toggle of the host carry `aria-pressed`. After Clear, focus returns to the input.

## Spec

- **Element.** A `span` box around a native `input`, with `type` text, email, url, tel, password or search.
- **Classes.** `fl-input` with `--s`, `--l`, `--mono`, `--short` (a box of 12 rem for a short value); parts `fl-input__control`, `__icon`, `__affix`, `__action` (also on a button of the host). Search adds `fl-search-field` and its parts.
- **Tokens.** Control height, padding and radius; the surface, border, text, accent, danger and disabled colours; the focus ring on the border of the box. The input exposes `--fl-input-height`, `-padding`, `-font-size` and `-inner-radius`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlTextInput takes an Icon or a Prefix at its start, not both.
- FlTextInput needs an AdvisoryMaxLength of 0 or more, and no larger than MaxLength.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
