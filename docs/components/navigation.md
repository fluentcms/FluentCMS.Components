# Navigation

The main navigation of an application: a brand, a place for the control that changes the workspace, sections of links and a footer. It is a navigation landmark of native links, not an application menu. Links, groups and the current page work in static rendering, and the script of the package opens a rail from its groups. A host that holds the state of the rail takes the request instead.

- **Components:** `FlNavigation`, `FlNavigationSection`, `FlNavigationLink`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Links, groups and the current page are native markup and render the same in every mode. A group opened in a rail is expanded by the script of the package where the page is not interactive, and in an interactive mode by the component: it raises `CollapsedChanged(false)` to a host that handles it, or expands itself when the host does not. A bubbling `fl-navigation-expand` event comes from the script for a shell around it. The collapse button, the layout and the narrow drawer are the host's. Without script a rail shows an open group as a panel beside it.

## Examples

### Anatomy

A `FlNavigation` holds `FlNavigationSection`s of `FlNavigationLink`s. A link with child links is a group, drawn as a native `details` whose summary looks like a link. Projects is the current page: it has `aria-current="page"`, the soft accent and a bar at its start. The group is open because the sample sets `Expanded`. The badge of Files shows New and is read "New since your last visit", from `BadgeHiddenText`.

```razor
<FlNavigation Label="Main" BrandHref="/">
    <Brand>
        <FlIcon Icon="FlIcons.Layers" Size="FlSize.Large" class="fl-navigation__logo" />
        <span class="fl-navigation__name" dir="auto">Northwind</span>
    </Brand>
    <ChildContent>
        <FlNavigationSection Title="Workspace" id="nav-work">
            <FlNavigationLink Text="Projects" Href="/projects" Icon="FlIcons.Folder" Count="128" />
            <FlNavigationLink Text="Settings" Icon="FlIcons.Settings">
                <FlNavigationLink Text="General" Href="/settings" />
                <FlNavigationLink Text="Roles" Href="/settings/roles" Match="FlNavigationMatch.Prefix" />
            </FlNavigationLink>
            <FlNavigationLink Text="Audit log" Disabled Icon="FlIcons.History" />
        </FlNavigationSection>
    </ChildContent>
</FlNavigation>
```

### Links that are never current

A link that is not a page of the navigation, such as a switch of the language that shows this page with another query, takes `Match="FlNavigationMatch.None"`. It is never current, even where it comes before the page's own link, and a group that holds it does not open for it. It keeps its address, icon, count and badge.

```razor
<FlNavigation Label="Language">
    <FlNavigationSection Title="Switch language" id="nav-locale">
        <FlNavigationLink Text="English" Href="/media?locale=en" Match="FlNavigationMatch.None" />
        <FlNavigationLink Text="Français" Href="/media?locale=fr" Match="FlNavigationMatch.None" />
    </FlNavigationSection>
</FlNavigation>
```

### A rail, driven by the host

The navigation draws a rail when `Collapsed` is true: icons only, each text kept in the page for a screen reader and shown in a `title`. The host owns the state, the layout around it and the button that collapses, which sits in the `Footer`. When a group is opened in the rail and the host binds `CollapsedChanged`, the navigation raises `CollapsedChanged(false)` and keeps the focus on the summary, so the host can expand the sidebar; the script of the package then leaves it alone. Everything here is the host's: this sample is a small stand-in for the shell of a later release. It needs an interactive render mode. In static rendering the button does nothing.

```razor
<FlNavigation Label="Main" Collapsed="collapsed" CollapsedChanged="value => collapsed = value">
    <ChildContent>
        <FlNavigationSection>
            <FlNavigationLink Text="Projects" Href="/projects" Icon="FlIcons.Folder" />
            <FlNavigationLink Text="Settings" Icon="FlIcons.Settings">
                <FlNavigationLink Text="General" Href="/settings" />
                <FlNavigationLink Text="Roles" Href="/settings/roles" />
            </FlNavigationLink>
        </FlNavigationSection>
    </ChildContent>
    <Footer>
        <FlButton Variant="FlButtonVariant.Subtle" IconOnly Icon="FlIcons.PanelLeft" DirectionalIcon
                  Label="Collapse sidebar" aria-expanded="@(collapsed ? "false" : "true")"
                  OnClick="() => collapsed = !collapsed" />
    </Footer>
</FlNavigation>

@code {
    private bool collapsed;
}
```

## Parameters

### FlNavigation

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string` | `required` | The name of the navigation landmark, for a screen reader. Your words, in the language of the page. |
| `Brand` | `RenderFragment?` | `null` | The logo and the name, in a bar as high as the header of the shell. Put `fl-navigation__logo` on the icon and `fl-navigation__name` on the name, with `dir="auto"` when the name is a value, such as the name a person gave the site, so that a name in the other direction is cut at its own end. |
| `BrandHref` | `string?` | `null` | Makes the brand a link, to the start page. Without it the brand is plain content. |
| `Switcher` | `RenderFragment?` | `null` | A place for the control that changes the workspace. |
| `ChildContent` | `RenderFragment?` | `null` | The sections, in the scrolling body. |
| `Footer` | `RenderFragment?` | `null` | Links and the button that collapses the sidebar, below the body. |
| `Collapsed` | `bool` | `false` | Draw the rail. The host owns this state; the navigation only reflects it. |
| `CollapsedChanged` | `EventCallback<bool>` | | Raised with `false` when a group is opened in the rail, so a host that binds `Collapsed` expands the sidebar. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the `nav`. Your classes are added to its own. It keeps its own name. |

### FlNavigationSection

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Title` | `string?` | `null` | A heading for the list. In the rail it becomes a line between groups of icons. The list is named by it through `aria-labelledby` when you give the section an `id`, and by `aria-label` when you do not; the component never makes up an id. |
| `ChildContent` | `RenderFragment?` | `null` | The links. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the list. |

### FlNavigationLink

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Text` | `string` | `required` | The visible name. In the rail it stays in the page and is the `title`. |
| `Href` | `string?` | `null` | The destination, relative to the base of the page. Required unless the link is disabled or a group. |
| `Match` | `FlNavigationMatch` | `All` | How the address makes the link current: `All` for the same path, `Prefix` for the path and what is below it, `None` for a link that is never current. |
| `Icon` | `FlIconDefinition?` | `null` | A drawing before the name. Keep it for the top level; the rail shows nothing else. |
| `Count` | `int?` | `null` | A number at the end, formatted for the culture of the page. |
| `Badge` | `string?` | `null` | A short word after the name, such as New. |
| `BadgeHiddenText` | `string?` | `null` | A part of the badge that is read and not shown, joined to it with a space, such as "since your last visit" after New. Needs a `Badge`. |
| `Disabled` | `bool` | `false` | No destination: the link has no `href`, is not a Tab stop and is never current. A group cannot be disabled. |
| `ChildContent` | `RenderFragment?` | `null` | Child links. They make the link a group, drawn as a `details`. A group has no `Href` and does not nest. |
| `Expanded` | `bool` | `false` | Whether a group is open. A group also opens while it holds the current link. |
| `ExpandedChanged` | `EventCallback<bool>` | | Raised when the user or the address opens or closes the group. Needs an interactive parent. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the anchor, or on the `details` of a group. Your classes are added to its own. |

## Keyboard and ARIA

- **ARIA and keys.** A list of links, not a tree or a menu. Tab moves through the links and Enter follows one. `aria-current="page"` is on one link and never on a group or its summary, so a current link is not announced twice. A group is the native disclosure: Enter and Space open and close it. A disabled link has `aria-disabled="true"`, `role="link"` and no `href`. Count and badge are text in the name. The rail keeps every text in the page.

## Spec

- **Element.** A `nav` with a name. The brand is an `a`. A section is an optional heading and a `ul`; a link is an `a` in an `li`; a group is a `details` whose `summary` is drawn as a link, with a `ul` of links.
- **Classes.** `fl-navigation` with `--collapsed`. Parts: `__brand` with `__logo` and `__name`, `__switcher`, `__body`, `__heading`, `__list`, `__link` with `__label`, `__count`, `__badge` and `__chevron`, `__group`, `__children` and `__footer`.
- **Tokens.** Text, border, hover, pressed, accent and neutral colours, the item height, spacing and focus ring. Own: `--fl-navigation-padding`, `-brand-size`, `-link-padding`, `-link-bg`, `-link-bg-hover`, `-link-bg-pressed`, `-link-fg`, `-link-fg-hover`, `-link-icon` and `-link-bar`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Label must contain text: a navigation landmark needs a name.
- FlNavigationSection belongs inside an FlNavigation.
- Title must contain text; omit it for a list with no heading.
- FlNavigationLink belongs inside an FlNavigation.
- Text must contain the visible name of the link.
- BadgeHiddenText is read after the Badge; give a Badge or remove it.
- A group opens and closes; it has no Href. Remove Href or the child links.
- A group cannot be Disabled; disable its child links.
- A group cannot nest in another group; keep its child links in one level.
- A link needs an Href; give child links to make a group, or set Disabled.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
