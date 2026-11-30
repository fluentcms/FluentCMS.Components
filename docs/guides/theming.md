# Theme a host application

The library has one look. A host adjusts it in six places: the theme, the density, the reading direction, the accent colour, the radius and the typeface. This guide shows each, for the whole application and for one region of a page. It assumes the stylesheet is loaded as [Set up a host application](setting-up-a-host.md) describes.

Everything here is CSS and HTML attributes. It works in every render mode and where no script runs, and none of it needs a service.

## Theme, density and direction for the whole application

Three attributes on the `<html>` element set them, in `Components/App.razor`:

```razor
<html lang="en" dir="ltr" data-fl-theme="dark" data-fl-density="compact">
```

| Attribute | Values | Without it |
| --- | --- | --- |
| `data-fl-theme` | `light`, `dark` | The page follows the system setting (`prefers-color-scheme`). |
| `data-fl-density` | `comfortable`, `compact` | Comfortable. |
| `dir` | `ltr`, `rtl` | The direction of the document, left to right by default. |

- **Theme.** Leave the attribute out to follow the system. Each colour of the library holds its light and its dark value in one token, so nothing else changes with the theme and no second stylesheet is loaded.
- **Density** changes heights, paddings and gaps. The sizes of text stay the same.
- **Direction** is the ordinary HTML attribute. The library is written with logical properties, so right to left mirrors the layout with no further setting.

The library has no switch for these and stores no choice. A host that lets its user choose keeps the choice where it keeps other preferences, and renders the attributes from it. The gallery keeps them in the query string and writes them in its [App.razor](../../gallery/Gallery/Components/App.razor), so that its switches are plain links.

The system settings for reduced motion and for forced colours are followed with nothing to set.

## One region of a page

The same attributes work on any element, and the nearest one wins. `FlThemeProvider` renders them for you on a `<div>`:

```razor
<FlThemeProvider class="panel" Theme="FlTheme.Dark" Density="FlDensity.Compact" Direction="FlDirection.Rtl">
    <FlButton Variant="FlButtonVariant.Primary">Save</FlButton>

    <FlThemeProvider class="panel" Theme="FlTheme.Light" Density="FlDensity.Comfortable" Direction="FlDirection.Ltr">
        <FlButton Variant="FlButtonVariant.Primary">Preview</FlButton>
    </FlThemeProvider>
</FlThemeProvider>
```

- Each of `Theme`, `Density` and `Direction` is optional. **A parameter that is left out, or set to `null`, inherits** from the scope around it, and from the page when there is none. An inner scope that must be light inside a dark one says `FlTheme.Light`.
- Other attributes, such as `id` and `class`, go on the `<div>`.
- **The provider paints nothing.** A theme changes what the colour tokens mean inside the element; it does not give the element a background. A dark region on a light page needs a surface of its own, from a component such as `FlCard` or from a rule of yours:

```css
.panel {
  padding: var(--fl-inset-m);
  border-radius: var(--fl-radius-l);
  background-color: var(--fl-color-surface);
  color: var(--fl-color-text);
}
```

Plain HTML does the same with no component, which is how a page outside Blazor uses the stylesheet:

```html
<section class="panel" data-fl-theme="dark" data-fl-density="compact">
  <button class="fl-button fl-button--primary" type="button">Save</button>
</section>
```

The Theme provider page of the gallery (`theme-provider`, [source](../../gallery/Gallery.Client/Pages/ThemeProvider.razor)) shows two nested scopes and lets you switch the inner one to inherit.

## The accent of the host

One token carries the brand. Set it on `:root` in your own stylesheet, with the colour of the text that stands on it:

```css
:root {
  --fl-color-accent: #1B756A;
  --fl-color-on-accent: #F7FFFD;
}
```

The library computes the rest from it: the hover and pressed steps, the soft background, the border, the accent text and the focus ring.

- The built-in accent has a value for each theme, written as `light-dark(#154EF2, #2F64F5)`. One colour for both themes is allowed, and so is a `light-dark()` pair of your own.
- `--fl-color-on-accent` defaults to white. Set it whenever white is not readable on your accent.
- **Contrast is the host's to check.** The library's own colours are tested against WCAG AA; a colour that a host brings is not. Check the text on the accent, and the accent as text and as a focus ring on the canvas, in each theme you offer.

### A second accent below the root

An accent for one region needs one more thing: the attribute `data-fl-accent` on the element that sets the token. The colours computed from the accent are worked out where they are declared, which is the root, so a new accent further down would not reach them. The attribute tells the library to compute them again on that element.

```razor
<FlThemeProvider class="panel brand-plum" data-fl-accent="plum" Theme="FlTheme.Light">
    <FlButton Variant="FlButtonVariant.Primary">Preview</FlButton>
</FlThemeProvider>
```

```css
.brand-plum[data-fl-accent] {
  --fl-color-accent: #763A90;
  --fl-color-on-accent: #FCF5FF;
}
```

The value of the attribute is a name for your own use, not a colour: the stylesheet supplies both tokens. The attribute works on any element, with or without `FlThemeProvider`.

## Radius and typeface

Two more tokens are a host's to set, on `:root`. The radius has to be set there: the tokens that follow from it are worked out on the root, so a value set further down does not reach every component. The typeface is set there so that the whole application has one.

```css
:root {
  --fl-radius-m: 0.5rem;
  --fl-font-family: "Inter", system-ui, sans-serif;
}
```

- `--fl-radius-m` is the radius of a control. The small, large and extra-large steps are computed from it.
- `--fl-font-family` is the typeface of text, and `--fl-font-family-mono` that of code and of values set in a fixed width. The library loads no font file: a host that names a web font loads it.
- The medium weight of the library is 600, because the system typefaces of Windows have no true medium. A host that serves a typeface with one, such as Inter, also sets `--fl-font-weight-medium: 500`.

## Your own rules and the cascade layers

Every rule of the library is in one of three cascade layers: `fl.base`, `fl.tokens` and `fl.components`.

- **A rule of yours that is in no layer always wins** over the library, whatever its specificity. This is the ordinary case, and the reason the accent above needs no `!important`.
- **A host that puts its own rules in layers** must have its layers come after the library's. Linking the library's stylesheet before your own does that, as the setup guide has it. A stylesheet that cannot be sure of the order states it on its first line: `@layer fl, app;`.

A host changes the look through the tokens above and through its own layout around the components. The rules inside a component are not an extension point: the library keeps one look on purpose, and [decision record 0002](../decisions/0002-styling-architecture.md) says why. The class names themselves are public, so plain HTML with the same classes looks the same as the components; [Composing screens with CSS patterns](css-patterns.md) lists the classes that are meant to be written by hand.

The Tokens page of the gallery (`tokens`, [source](../../gallery/Gallery.Client/Pages/Tokens.razor)) shows every token in the theme, density and direction that its switches select.
