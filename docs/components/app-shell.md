# App shell

The frame of an application: a skip link, a sidebar that holds the navigation, a header with a breadcrumb, a search and actions, and the one main region, which scrolls. This page is the example. Its navigation lists the pages of the gallery, and its search is a real form.

- **Components:** `FlAppShell`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** The drawer is an `FlDrawer`: a native dialog opened by an invoker command. The script of the package closes it when the shell grows wide, gives focus a place when the browser has none to give back, and closes it when a link in it is followed. The rail is held by the host.

## Examples

### Without navigation

A shell has no navigation while the application does not yet know what the user may open, and for a user who may open nothing, such as one whose first reads failed or who has no role anywhere. Leave `Navigation` out: the shell then has no sidebar, no drawer and no menu button, and the header and the main region take the width. Do not pass an empty fragment, since a fragment that renders nothing cannot be told from one that renders a list, and the shell would draw an empty sidebar and a button that opens an empty drawer. The skip link and the main region stay as they are.

The start of the header then shows at every width. Put the brand there in a link with the class `fl-app-shell__brand`, a logo and then the name in a `<span>` with `dir="auto"`. A long name is cut with an ellipsis at its own end, in either direction, and a screen reader still reads it whole. Keep the account at the end so that the user can sign out. The gallery has a page of such a shell: the app shell without navigation. When the navigation comes, pass it, and the sidebar, the drawer and the menu button come with it; the main region and the control that has focus stay as they are. A button on that page adds the navigation and takes it away again where the page is interactive.

```razor
<FlAppShell id="app">
    <HeaderStart>
        <a class="fl-app-shell__brand" href="/">
            <FlIcon Icon="FlIcons.Layers" Size="FlSize.Large" />
            <span dir="auto">Northwind</span>
        </a>
    </HeaderStart>
    <HeaderEnd>
        <FlButton Variant="FlButtonVariant.Subtle" IconOnly Icon="FlIcons.User" Label="Account" popovertarget="app-account" aria-haspopup="menu" />
        <FlMenu id="app-account" Label="Account" Align="FlMenuAlign.End">
            <FlMenuItem Href="/sign-out" Icon="FlIcons.LogOut">Sign out</FlMenuItem>
        </FlMenu>
    </HeaderEnd>
    <ChildContent>
        <FlEmptyState id="app-state" HeadingLevel="1" Icon="FlIcons.Users" Title="You are not in a workspace yet"
                      Text="An owner of a workspace can invite you. You can sign out and come back when they have." />
    </ChildContent>
</FlAppShell>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `string (attribute)` | `required` | The shell makes the ids of its main region and its drawer from it, so that they are the same when the page becomes interactive. |
| `Navigation` | `RenderFragment?` | `null` | The navigation of the sidebar and of the drawer, rendered once. Put one `FlNavigation` here. Left out, the shell has no sidebar, no drawer and no menu button. |
| `HeaderStart` | `RenderFragment?` | `null` | The breadcrumb. It is hidden while the shell is narrower than 64 rem. With no navigation it shows at every width and holds the brand. |
| `HeaderCenter` | `RenderFragment?` | `null` | The search: a real form with a search input. |
| `HeaderEnd` | `RenderFragment?` | `null` | Actions, the locale, the account. |
| `ChildContent` | `RenderFragment?` | `null` | The main region. |
| `Collapsed` | `bool` | `false` | Draw the sidebar as a rail. The host holds this state and passes the same value to the navigation. |
| `SkipLinkText` | `string?` | `null` | The text of the skip link. By default the text of `FlText.AppShellSkipToContent`. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the shell. Your classes are added to its own. |

## Keyboard and ARIA

- **ARIA and keys.** The first Tab stop is the skip link; Enter moves focus to the main region. The menu button is named "Open navigation" and carries `aria-haspopup="dialog"`. The dialog is named by its title, opens on its close button, holds focus while it is modal, and gives it back to the menu button when it closes. Following the focus after a resize, the control that had it keeps it. From the breakpoint the one dialog is the sidebar, so assistive technology reaches the navigation as a non-modal dialog named Navigation that holds it: one dialog and one navigation, not two. The breakpoint is the content width of the shell, to the fraction, in the stylesheet and in the script. With no script the drawer still opens by the menu button as a modal; if the window then grows, it stays a modal drawer with its close button and backdrop until it is dismissed.

## Spec

- **Element.** A `div` around, in this order: the skip link, an `aside` with the drawer whose dialog holds the navigation, the `header` and the `main` with `tabindex="-1"`. With no navigation there is no `aside` and no menu button.
- **Classes.** `fl-app-shell` with `--collapsed`. Parts: `__skip`, `__sidebar`, `__drawer` (on the dialog of the drawer, beside `fl-drawer` and its parts), `__header`, `__menu`, `__start`, `__center`, `__end` and `__main`. Put there by the host: `__brand`, `__detail` and `__search` in the header; `__page` with `--form`, `__band` with `--sticky`, `__bar` and `__repeated` in the main region.
- **Tokens.** Canvas, surface, border and text colours, the size steps of the sidebar and the drawer, and the header. Own: `--fl-app-shell-block-size`, `-sidebar-size`, `-drawer-size`, `-header-size`, `-inset` and `-inset-wide` (the padding of the main region below and from 48 rem), `-measure` and `-measure-form`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlAppShell needs an id: the skip link, the main region and the drawer take theirs from it.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
