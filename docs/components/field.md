# Field

Wraps a control with its label, error, help text and counter, and wires them to it. A field posts with its form in static rendering and shows the validation of an `EditForm` in every mode.

- **Components:** `FlField`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** In static mode the counter shows the value that was rendered; in an interactive mode it follows typing.

## Examples

### Anatomy

The label names the control. The error, the help and the counter describe it, in that order, and the asterisk is hidden from assistive technology because the control is `required`.

```razor
<FlField Label="Project name" Required Help="Shown in lists and in the address of the project.">
    <FlTextInput @bind-Value="name" MaxLength="60" />
</FlField>

@code {
    private string? name = "Northwind";
}
```

### Invalid

Outside a form, set `Error`. The error comes first in the description and carries an icon, so colour is not its only sign. A counter past its limit turns to the danger tone.

```razor
<FlField Label="Email" Error="@EmailError" Help="Used for sign-in and for notifications.">
    <FlTextInput Type="FlTextInputType.Email" @bind-Value="email" />
</FlField>

@code {
    private string? email = "name@example";

    private string? EmailError => email?.Split('@') is [_, var domain] && domain.Contains('.')
        ? null : "Enter an address with a domain, such as name@example.com.";
}
```

### A mark in the label

An icon after the text of the label says one thing more about the value, such as that it has a value per locale. What it means is a text that only a screen reader meets, read with the label as the name of the control.

```razor
<FlField Label="Title" Required Mark="FlIcons.Globe" MarkText="(a value per locale)">
    <FlTextInput @bind-Value="title" />
</FlField>

@code {
    private string? title = "Spring launch";
}
```

### Actions

Buttons that act on the value come after the help and before the counter, such as one that formats JSON. A button says what it does to which field, since “Format” alone could be any field's. What it does is the host's: here it needs an interactive mode.

```razor
@using System.Text.Json
@using System.Text.Json.Nodes

<FlField Label="Details" Help="A JSON object.">
    <ChildContent>
        <FlTextArea @bind-Value="details" Rows="4" Mono MaxLength="500" dir="ltr" spellcheck="false" />
    </ChildContent>
    <Actions>
        <FlButton Size="FlSize.Small" Icon="FlIcons.Code" OnClick="Format">Format<span class="fl-visually-hidden"> the JSON of Details</span></FlButton>
    </Actions>
</FlField>

@code {
    private string? details = "{\"venue\": \"LX Factory\", \"floor\": 2}";

    // Text that is not JSON stays as it is.
    private void Format()
    {
        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" };
            details = JsonNode.Parse(details ?? "")?.ToJsonString(options) ?? details;
        }
        catch (JsonException)
        {
        }
    }
}
```

### Binding

Bind with `@bind-Value`, with or without an `EditForm`. The value reaches .NET on change, when the control loses focus or Enter is pressed, unless the control [updates while typing](field.md). In static mode nothing runs until the form is posted.

A one-way value needs its expression too. Without `ValueExpression` the framework throws, naming the missing parameter.

```razor
<FlTextInput @bind-Value="title" aria-label="Title" />
<FlTextInput Value="@id" ValueExpression="() => id" ReadOnly aria-label="ID" />
<p>Bound value: @title</p>

@code {
    private string? title = "First draft";
    private readonly string id = "ws-1042";
}
```

### A group of controls of your own

`Group` frames controls that are not the library's, such as native check boxes, with the field's label, required mark, error and help. The parts are named after `For`. An `id` and `tabindex="-1"` on the field make it the target of a link in a [summary of the problems](problem-summary.md). The field has no `fieldset`: a group of the library's controls is a `div` with `role="group"` too.

```razor
<FlField Label="Send the report on" Group For="report-days" id="report-days" tabindex="-1" Required
         Error="@daysError" Help="At eight in the morning, in the time zone of the site.">
    <div class="fl-cluster">
        @foreach (var day in Days)
        {
            <div class="fl-checkbox">
                <input class="fl-checkbox__control" type="checkbox" id="day-@day" name="day" value="@day" />
                <label class="fl-checkbox__label" for="day-@day">@day</label>
            </div>
        }
    </div>
</FlField>

@code {
    private static readonly string[] Days = ["Monday", "Wednesday", "Friday"];
    private string? daysError = "Choose at least one day.";
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string` | `required` | The visible name of the control, or of the group. |
| `Help` | `string?` | `null` | Help text under the control. |
| `Error` | `string?` | `null` | An error to show. When it is not set, the field shows the `EditContext` messages of its control. |
| `Required` | `bool` | `false` | Shows the mark and makes the control `required`. |
| `Hint` | `string?` | `null` | Short text at the end of the label row, such as Optional. A counter takes its place. |
| `Horizontal` | `bool` | `false` | The layout for settings. |
| `Group` | `bool` | `false` | Makes the field a group even around one control or around controls of your own, which do not report to it. Set `For` too when the controls are your own: the parts are named after it. |
| `Mark` | `FlIconDefinition?` | `null` | An icon after the text of the label, and after its asterisk. It needs `MarkText`. |
| `MarkText` | `string?` | `null` | What the mark means, for a screen reader, read after the label: “(a value per locale)”. |
| `For` | `string?` | `null` | The id of the one control of the field, or of a native control of your own. An `id` on the control does the same and wins when both are set; the label always names the id the control has. A group of controls takes an id on each control instead. |
| `ChildContent` | `RenderFragment?` | `null` | The control, or the controls of a group. |
| `Actions` | `RenderFragment?` | `null` | Buttons that act on the value, after the help and before the counter. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the field's `div`; your classes are added to its own. |

## Keyboard and ARIA

- **ARIA and keys.** The control lists the error, the help and the counter in `aria-describedby`, the error first, followed by any references of your own. Invalid sets `aria-invalid="true"` on the control. A group carries `aria-labelledby` and `aria-describedby`. The hidden text of a mark is in the label, so it is part of the name. The actions are not in the description. No keys of its own.

## Spec

- **Element.** A `div`. Around one control its label is a `label for`. Around several, or with `Group`, the field has `role="group"` and its label is a `div` with an `id`. The order is label, control, error, help, actions, counter. A mark is an icon in the label with a hidden text after it.
- **Ids.** The control takes its own `id`, else `For`, else a generated id, checked again on every update so the label, the parts and the control move together. A generated id, such as `fl-name_0dw6s8l`, comes from the model type, the bound member and the label, so every renderer and every render root computes the same one. Controls identical in all three get `_2`, `_3` in render order within one render root; identical controls in different roots, such as a static part and an interactive island, cannot be told apart and need an `id` each. The parts are the control id with `__label`, `__error`, `__help` or `__meta`. Ids of your own must be unique in the document, must not start with `fl-` and must not end with those suffixes.
- **Classes.** `fl-field`, `--horizontal`; parts `fl-field__label`, `__required`, `__mark`, `__meta` with `--over`, `__error`, `__help`, `__actions`.
- **Tokens.** Text, subtle text and danger text colours; the space and gap scale; the small and extra-small font sizes and the medium weight.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlField requires a nonblank Label.
- A FlField with a Mark needs a MarkText: the icon alone says nothing to a screen reader.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
