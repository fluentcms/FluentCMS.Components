# Theme provider

Change the theme, density or reading direction in one part of a page without changing the rest.

- **Components:** `FlThemeProvider`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** A host can change the parameters in an interactive render mode.

## Examples

### Copy the example

Leave a setting unset, or pass `null`, to inherit it. Use explicit values such as `FlTheme.Light` to override a dark ancestor.

```razor
@using FluentCMS.Components

<FlThemeProvider Theme="FlTheme.Dark" Density="FlDensity.Compact"
                 Direction="FlDirection.Rtl" class="gallery-theme-teal" data-fl-accent="teal">
    <FlButton Variant="FlButtonVariant.Primary">Save</FlButton>
    <FlThemeProvider Theme="FlTheme.Light" Density="FlDensity.Comfortable"
                     Direction="FlDirection.Ltr" class="gallery-theme-plum" data-fl-accent="plum">
        <FlButton Variant="FlButtonVariant.Primary">Preview</FlButton>
    </FlThemeProvider>
</FlThemeProvider>
```

Put the CSS in an external stylesheet served by your app. `data-fl-accent` tells the library to recalculate the derived colours on that element. Its value is a name, not a colour; the stylesheet supplies both colour tokens. Choose colours that keep text and focus indicators readable in the themes you use.

```razor
.gallery-theme-teal[data-fl-accent] {
  --fl-color-accent: #1B756A;
  --fl-color-on-accent: #F7FFFD;
}

.gallery-theme-plum[data-fl-accent] {
  --fl-color-accent: #763A90;
  --fl-color-on-accent: #FCF5FF;
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Theme` | `FlTheme?` | `null` | Light, Dark or inherit. |
| `Density` | `FlDensity?` | `null` | Comfortable, Compact or inherit. |
| `Direction` | `FlDirection?` | `null` | Ltr, Rtl or inherit. |
| `ChildContent` | `RenderFragment?` | `null` | Content inside the scope. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Attributes such as id, class and data-fl-accent go on the wrapper. Set theme, density and direction with their parameters. |

## Keyboard and ARIA

- **ARIA and keys.** No added role, focus stop or key handling. Children keep their own behavior.

## Spec

- **Element.** One div.
- **Tokens.** Theme and density tokens inherit. Scoped accent tokens are set by host CSS.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Theming](../guides/theming.md)
