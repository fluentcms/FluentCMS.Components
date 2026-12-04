# Breadcrumb

The way from the root of the application to this page. An ancestor is a link, or text where it is not a page of its own; the current page, the last level, need not be. It stays on one line. A long trail leaves out its middle behind a button that shows the levels in place.

- **Components:** `FlBreadcrumb`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** The server always renders every ancestor, as a link or as text, and the same markup in every render mode, with no ids. The library script shortens a long trail after the page loads and shows it again on request, on the page as it is, with no call to .NET and no new address. With no script the whole trail stays, and its levels truncate. The trail is shown in full for a moment before the script shortens it.

## Examples

### Trail

The separator is a chevron of the icon set, marked as directional, so it points along the reading direction and is not read aloud. The root may be an icon; its text is then its name.

```razor
<FlBreadcrumb Items="@([
    new("Northwind", "/"),
    new("Projects", "/projects"),
    new("Quarterly report"),
])" />
```

### A long trail

Past `MaxItems` levels the middle is left out: the root, a button for the levels between, the parent and the current page stay. The button shows the levels in place and focus moves to the first of them. This is the library script, with no call to .NET, so it works on a static page.

**Without the script** the whole trail is rendered: every ancestor is a link or text, the button is not shown, and the levels truncate instead. No ancestor is ever reachable only through the button.

```razor
<FlBreadcrumb Label="Path of the file" MaxItems="3" Items="levels" />

@code {
    private static readonly FlBreadcrumbItem[] levels =
    [
        new("Northwind", "/"),
        new("Files", "/files"),
        new("Marketing", "/files/marketing"),
        new("Campaigns", "/files/marketing/campaigns"),
        new("Spring launch", "/files/marketing/campaigns/spring"),
        new("Brand guidelines.pdf"),
    ];
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Items` | `IReadOnlyList<FlBreadcrumbItem>` | `required` | One `FlBreadcrumbItem(text, href)` for each level, the last being the current page. An ancestor with an `Href` is a link, and one without is text. The last level, the current page, is never a link and needs visible text. An `Icon` on a level shows only the icon, and its text names the link. |
| `MaxItems` | `int?` | `null` | The number of levels shown when the trail is longer: the root and the last `MaxItems - 1`. At least 3. Without it the whole trail is always shown. |
| `Label` | `string?` | `Breadcrumb` | The name of the navigation. Give each one on a page its own. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the `nav`. Your classes are added to its own. It is named by `Label`. |

## Keyboard and ARIA

- **Keys.** Native links: Tab and Enter. The button for the left-out levels is a native button, so Enter and Space activate it. It is named with their number and carries `aria-expanded`. The levels appear in place and focus moves to the first of them; a level that is text takes focus with `tabindex="-1"`, from the script, and is not a Tab stop.

## Spec

- **Element.** A `nav` around an `ol`. A level is an `li` with an `a`, or a `span` where it has no address; the last holds a `span aria-current="page"`. A level that shows text has `dir="auto"`, so that it is cut at the end of its own text; markup written by hand needs it too. The separator is an icon inside the `li` it comes before, hidden from a screen reader.
- **Classes.** `fl-breadcrumb`; parts `fl-breadcrumb__list`, `__item`, `__separator`, `__link`, `__text` (an ancestor that is not a page), `__current` and `__more`.
- **Tokens.** Colour: text, muted and subtle text, hover and pressed. Size: `--fl-target-min`, small icon and radius. Type: small size, medium weight, tight line height. The focus ring is drawn inside the level.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Items needs at least one level: the current page.
- MaxItems must be at least …: the root, the parent and the current page always stay.
- The level at position … of Items needs text; it names the link, or the current page.
- The current page "…" needs visible text, so it cannot have an Icon.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
