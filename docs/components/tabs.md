# Tabs

Views of one subject, one shown at a time: the parts of an item, or saved views of a list. The selected tab is in the accent text with a line under it. When each tab is a page of its own, the same row is a list of links.

- **Components:** `FlTabs`, `FlTab`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** The script makes the tabs in static rendering, in the interactive modes and on a plain page. Without a script, the tabs are links to panels that are all in the page. Pages are links and need no script.

## Examples

### Tabs and panels

Tab enters on the selected tab, the arrow keys move along the list and select, and they pass over the disabled Billing. Home and End go to the first and the last tab, and Tab goes on to the panel. In right to left the arrow keys follow the reading direction.

```razor
<FlTabs Label="Project" @bind-Value="view">
    <FlTab Value="overview" Text="Overview">The overview of the project</FlTab>
    <FlTab Value="members" Text="Members">The members of the project</FlTab>
    <FlTab Value="billing" Text="Billing" Disabled>Billing</FlTab>
</FlTabs>

@code {
    private string? view = "overview";
}
```

### Icon, count and status dot

An icon before the text; a count after it, which takes the accent with the selected tab; a dot in a tone before both, as on a badge. What the dot means is read with the name of the tab, after a comma: “Access, 2 problems”.

```razor
<FlTabs Label="Workspace">
    <FlTab Value="overview" Text="Overview" Icon="FlIcons.LayoutDashboard">The overview of the workspace</FlTab>
    <FlTab Value="all" Text="All" Count="128">All 128 projects</FlTab>
    <FlTab Value="access" Text="Access" Status="FlTabStatus.Danger" StatusText="2 problems">Two members have no role</FlTab>
</FlTabs>
```

### As pages

When each tab has an address of its own, give every tab an `Href`. The list is then a navigation of plain links, the current one carries `aria-current="page"`, and it needs no script. A disabled page has no address. These are pages of this gallery.

```razor
<FlTabs Label="Site settings" Value="general">
    <FlTab Value="general" Text="General" Href="settings" />
    <FlTab Value="domains" Text="Domains" Href="settings/domains" />
    <FlTab Value="keys" Text="API keys" Count="3" Href="settings/keys" />
</FlTabs>
```

### Actions at the end

`Actions` puts buttons at the end of the row of tabs, such as Save view. They stand beside the list, on its line, and not in it: a list of tabs holds tabs alone. Where the tabs are too many, the list scrolls and the actions stay.

```razor
<FlTabs Label="Views of articles" Value="all">
    <ChildContent>
        <FlTab Value="all" Text="All" Count="128" Href="/articles" />
        <FlTab Value="drafts" Text="Drafts" Count="7" Href="/articles?view=drafts" />
    </ChildContent>
    <Actions>
        <FlButton Variant="FlButtonVariant.Subtle" Size="FlSize.Small" Icon="FlIcons.Plus">Save view</FlButton>
    </Actions>
</FlTabs>
```

### An inset for a panel

A contained panel has no padding, which suits a flush table. For a list or a form, put the content in an element with `fl-tabs__inset`.

```razor
<FlTabs Label="Checks" Contained>
    <FlTab Value="open" Text="Open"><div class="fl-tabs__inset">Two checks need a look.</div></FlTab>
</FlTabs>
```

## Parameters

### FlTabs

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Label` | `string?` | `null` | The name of the list of tabs. Without it, an `aria-labelledby` of your own names it. |
| `Value` | `string?` | `null` | The value of the selected tab, or of the current page. Bind with `@bind-Value`. When no tab has the value, tabs with panels show the first enabled tab, in the order the host gives; pages have no current page then. |
| `ValueChanged` | `EventCallback<string?>` | `none` | The value of a tab that was chosen, in an interactive mode, once for each change of the tab the page shows and in order, including a turn back to the current tab while an earlier choice is still being decided; a press on the tab already shown is not a change. With it the host owns the value and may refuse a change, or await its decision; the page shows the user's latest choice until every decision is in, and then the host's value. Without it the tabs keep the choice themselves. |
| `Actions` | `RenderFragment?` | `null` | Buttons at the end of the row of tabs, beside the list and not in it. |
| `Contained` | `bool` | `false` | At the top of a card or a panel: the list takes the inset of the region, and the panel starts under the line. |
| `ChildContent` | `RenderFragment?` | `null` | The `FlTab` components, in order. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the outer element. An `id` of your own is the stem of the ids of the tabs and panels. Without one, the stem comes from the name; a second set with the same name in the same render root gets `_2`. Two sets with the same name in different render roots, such as two interactive islands of one page, cannot tell each other apart: give each an `id`. |

### FlTab

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `string` | `required` | Unique in its set. The ids of the tab and its panel are made from it, so they survive a reorder. |
| `Text` | `string` | `required` | The name of the tab. |
| `Icon` | `FlIconDefinition?` | `null` | An icon before the text. |
| `Count` | `int?` | `null` | A count after the text, read as part of the name. |
| `Status` | `FlTabStatus?` | `null` | A dot before the icon and the text: Accent, Success, Warning or Danger. It needs `StatusText`. |
| `StatusText` | `string?` | `null` | What the dot means, for a screen reader: “2 problems”. The tab is then named in full with `aria-label`, the text and the count, a comma and this text: “Access, 2 problems”. The comma is the library's text `TabStatus`, so a host can translate it. |
| `Disabled` | `bool` | `false` | The tab cannot be chosen and is passed over. Its panel is not rendered unless the host selected it. |
| `Href` | `string?` | `null` | The address of the page. Every tab of a set has one, or none does. |
| `ChildContent` | `RenderFragment?` | `null` | The panel. A page has none. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the tab's link. |

## Keyboard and ARIA

- **ARIA and keys.**
  - The tabs pattern, with automatic activation. The list has a name; a tab has `aria-selected` and `aria-controls`; a panel has `aria-labelledby` and `tabindex="0"`.
  - Roving focus: only the selected tab is in the tab order. Left and Right move to the tab before and after, in the reading direction, and wrap around; Home and End go to the first and the last; Space chooses the tab in focus. The tab that takes focus is selected.
  - Tab leaves the list for the panel.
  - A disabled tab has `aria-disabled="true"` and no `href`, and is passed over. A disabled page also keeps `role="link"`.
  - A tab with a status dot is named by `aria-label`, with what the dot means at the end, after a comma. A hidden text inside the tab would be read with a space before that comma, since a browser puts one around a box that is out of the line.
  - As pages: native links, and `aria-current="page"` on the current one.

## Spec

- **Element.** A `div class="fl-tabs"` around a `nav class="fl-tabs__list"` of `a class="fl-tabs__tab"`, and one `div class="fl-tabs__panel"` for each tab. The script gives the list `role="tablist"`, each link `role="tab"`, and each panel `role="tabpanel"` with its tab as its name. As pages: the same list of links, with no panels and no roles.
- **Order.** The host's children are rendered twice, once in the list, where each `FlTab` draws its tab, and once after it, where each draws its panel, so tabs and panels keep the host's order and keys. Put only `FlTab` components in a `FlTabs`.
- **Ownership.** The component renders the ids, the links, `aria-controls`, `aria-disabled`, the selected panel's `data-fl-selected` and `data-fl-tabs`, which counts the presses .NET has answered. The script owns `role`, `aria-selected`, `tabindex`, `hidden` and the panel's `aria-labelledby`. It shows a press at once; in an interactive mode, once the host has decided every press, it shows the tab .NET rendered, so a host that refuses a change wins without a race, and focus that is still in the list moves with it. When the tabs become pages, the script takes its roles back.
- **Forms.** A form can spread its fields over the panels. A hidden panel stays in the form, so a post carries its fields. When the browser refuses a submit, the script shows the panel of the first invalid control, as a press on its tab would, before the browser focuses it and shows its message. Do not disable the controls of hidden panels to skip their checks: a disabled control is not posted.
- **Classes.** `fl-tabs`; `--contained`; parts `fl-tabs__list`, `__actions`, `__tab` (with `__count`, `__dot` and its tones `--success`, `--warning`, `--danger`), `__panel`, `__inset` for the content of a contained panel.
- **Tokens.** Row height, inset and gap; the text, muted text, border, hover, pressed, accent, accent soft, accent text, neutral soft and text, the solids of success, warning and danger, and the disabled colours; the focus ring inside the tab. Own: `--fl-tabs-height`, `-inset`, `-gap`, `-fg`, `-fg-hover`, `-wash`, `-wash-pressed`, `-indicator`, `-count-bg`, `-count-fg`, `-dot`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlTabs needs a Label, or an aria-labelledby, to name its list of tabs.
- Each FlTab in a FlTabs needs its own Value; '…' is used twice.
- The tabs of one FlTabs are either all pages, each with an Href, or all panels, with none.
- A FlTab belongs inside a FlTabs.
- A FlTab needs a nonempty Value and a nonblank Text.
- A FlTab with a Status needs a StatusText: the dot alone says nothing to a screen reader.
- A FlTab with an Href is a page and has no panel; remove its ChildContent.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
