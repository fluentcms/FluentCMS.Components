# Choose render modes

A Blazor application renders a component in one of three ways, and the library works in all of them. This guide says how a host chooses, what each component does where no .NET code runs, and what happens at the moment a prerendered page becomes interactive. It assumes the host is set up as [Set up a host application](setting-up-a-host.md) describes.

## The three modes

| Mode | Where .NET code runs after the response | Set with |
| --- | --- | --- |
| Static server-side rendering (static SSR) | Nowhere. The server sends HTML; links and forms act. | No render mode. |
| Interactive server | On the server, over a circuit. | `InteractiveServer` |
| Interactive WebAssembly | In the browser. | `InteractiveWebAssembly` |

`InteractiveAuto` is a choice between the last two that the framework makes for each visit; a component under it is in one of them.

**The library never sets a render mode.** No component of it carries `@rendermode`, and none works in one mode only. The host decides, and may decide differently for each page and each component. [Decision record 0001](../decisions/0001-render-mode-contract.md) is the contract.

### One mode for the whole application

Set it on `Routes` and `HeadOutlet` in `Components/App.razor`. Every page is then interactive, and no page names a mode:

```razor
<HeadOutlet @rendermode="InteractiveServer" />
…
<Routes @rendermode="InteractiveServer" />
```

### One page

Leave `App.razor` without a mode and name one at the top of a page. Pages that name none are static:

```razor
@page "/projects/edit"
@rendermode InteractiveServer
```

### One component on a static page

A static page can hold an interactive component. The rest of the page stays plain HTML. Here `ProjectFilter` stands for a component of the host's own:

```razor
@page "/projects"

<h1>Projects</h1>
<FlButton Href="projects/new">New project</FlButton>

<ProjectFilter @rendermode="InteractiveServer" />
```

Three things follow from mixing modes on one page:

- A component that runs in WebAssembly lives in the `.Client` project, and the services it uses are registered in both programs. That includes `AddFluentCmsComponents()`.
- `FlToastRegion` draws toasts only where it is interactive itself, and an `FlCommandPalette` lists its items only there. With one mode for the whole application the layout is interactive, and both go in it. With a mode on a page or on a component the layout is static: a toast region in it renders nothing and raises no error, and a palette in it is only its search form. Put them inside the interactive page or component instead.
- A field gives its control an `id` computed from what it is bound to. Two identical controls, one in the static part and one in an interactive component, cannot be told apart and need an `id` each. The Field page of the gallery (`field`, [source](../../gallery/Gallery.Client/Pages/Field.razor)) has the rule in full.

## What works with no interactive mode

Each component declares one of three levels. Its gallery page shows the level under the title.

| Level | Meaning | Components |
| --- | --- | --- |
| **Static** | Markup and CSS. Complete with no code running. | `FlIcon`, `FlButton`, `FlBadge`, `FlTag`, `FlAvatar`, `FlCard`, `FlAlert`, `FlEmptyState`, `FlProgress`, `FlPagination`, `FlThemeProvider`, `FlField` and the inputs: `FlTextInput`, `FlTextArea`, `FlNumberInput`, `FlSelect`, `FlCheckbox`, `FlRadioGroup`, `FlSwitch`, `FlSegmented`, `FlDateInput`, `FlTimeInput` |
| **Native** | Behaviour from native HTML elements and the library's script. Complete in static SSR. | `FlAppShell`, `FlNavigation`, `FlBreadcrumb`, `FlTabs`, `FlDisclosure`, `FlDialog`, `FlDrawer`, `FlMenu`, `FlSplitButton`, `FlPopover`, `FlTooltip` |
| **Interactive** | Needs an interactive mode for its full function, and renders a fallback without one. | `FlTable`, `FlCombobox`, `FlFileDropZone`, `FlTree`, `FlSortableList`, `FlCommandPalette`, `FlToastRegion` with `IFlToastService` |

The rule behind the levels is short. **A link, a form and a native element work everywhere. A callback into your code needs an interactive mode.** `FlButton` with an `Href` or with `Type="FlButtonType.Submit"` works on a static page; its `OnClick` does not fire there. `FlDialog` opens and closes on a static page; its `OpenChanged` is heard only where the page is interactive. A parameter that binds, such as `@bind-Value` or `@bind-Open`, is a callback in this sense: on a static page the value travels with a form post instead, as [Build forms](forms.md) describes.

### The fallback of each Interactive component

| Component | In an interactive mode | With no interactive mode | Gallery page |
| --- | --- | --- | --- |
| `FlTable` | Sort and selection callbacks. | Each heading is a link to the address the host gives for that order (`SortHref`), and the rows are selected with native checkboxes in a form. | `table`, [source](../../gallery/Gallery.Client/Pages/Table.razor) |
| `FlCombobox` | An input with a filtered list. | A native `<select>` for one choice, and a group of checkboxes under one name for several. Both post with a form. | `combobox`, [source](../../gallery/Gallery.Client/Pages/Combobox.razor) |
| `FlFileDropZone` | An area that takes dropped or chosen files and lists them with their progress. The host reads and sends each file. | A plain `<input type="file">`, which posts its files with a form that has `enctype="multipart/form-data"`. | `file-drop-zone`, [source](../../gallery/Gallery.Client/Pages/FileDropZone.razor) |
| `FlTree` | A tree with arrow keys, selection, and branches that load when opened. | Nested lists of links with every listed level open, and the page in view marked with `aria-current="page"`. Give each item an `Href` and list its children: a branch that loads when it is opened has no code to load with. | `tree`, [source](../../gallery/Gallery.Client/Pages/Tree.razor) |
| `FlSortableList` | Two move buttons on each item and a handle for the keys and for dragging. The host hears each finished move. | No handle. With `Name`, each move is a named submit button of the form the host puts around the list. Without `Name`, a plain ordered list. | `sortable-list`, [source](../../gallery/Gallery.Client/Pages/SortableList.razor) |
| `FlCommandPalette` | Opens on its shortcut, filters its items or asks the host's search, and runs the chosen result. | With `SearchAction`, the same dialog with a search form that goes to the host's page of results. Without it, nothing. | `command-palette`, [source](../../gallery/Gallery.Client/Pages/CommandPalette.razor) |
| `FlToastRegion` | Draws the toasts raised through `IFlToastService`, and the words of `Announce`. | Renders nothing, and `Announce` returns false. Say the result in the page that comes back, with an `FlAlert`. | `toast`, [source](../../gallery/Gallery.Client/Pages/Toast.razor) |

The fallback is chosen by the component from where it renders. A host sets nothing for it, but some of them work only with something the host supplies: an address for each order of a table, a form around a file input or a sortable list, and a page of results for the palette. [Build forms](forms.md) has the two forms, under [Files](forms.md#files) and [An order that posts](forms.md#an-order-that-posts).

### Choosing in your own code

Where your code must tell the two cases apart, the framework says which one holds. This handler serves a form on a page that may or may not be interactive:

```razor
@inject IFlToastService Toasts

@if (_saved)
{
    <FlAlert Tone="FlBadgeTone.Success">Project saved.</FlAlert>
}

<form method="post" @formname="save-project" @onsubmit="Save">
    <AntiforgeryToken />
    <FlButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit">Save project</FlButton>
</form>

@code {
    private bool _saved;

    private void Save()
    {
        if (RendererInfo.IsInteractive)
        {
            Toasts.Show(new FlToastMessage { Title = "Project saved", Tone = FlBadgeTone.Success });
        }
        else
        {
            // No code runs in the browser: the page that comes back says it.
            _saved = true;
        }
    }
}
```

`RendererInfo.IsInteractive` is also false while an interactive page is prerendered. A toast raised then is dropped with the request.

The reference screens of the gallery wire their actions this way: a named submit button for each action in a form, an alert on a static page and a toast on an interactive one. The entry editor (`content-list/entry`, [source](../../gallery/Gallery.Client/Pages/EntryEditor.razor)) is the fullest example, with one form for every action of the screen, and [Reference screens](reference-screens.md) describes all four screens.

### With no script at all

Static SSR still runs the library's script. A browser with scripting turned off runs nothing, and the components still hold:

- A dialog, a drawer, a menu, a popover and the command palette open from their button, close with Escape and with a press outside, and give focus back. A disclosure opens and closes. This is the browser's own work. One gap is known: after an overlay was opened with a pointer, a WebKit build leaves focus on the page when it closes, and the script is what covers that.
- Every form posts, and every link goes somewhere.
- What is lost is what HTML does not have: the arrow keys of a menu, in which every item is then a Tab stop; the tabs as tabs, which are then links to panels that are all in the page; the step buttons of a number input and the clear button of a text input, which are left out; the shortened trail of a long breadcrumb, which shows in full; the shortcut of the command palette, whose button still opens it; and, in Firefox and Safari, the tooltip, whose text still describes its control to assistive technology.

A page whose script failed to load, in a browser that has scripting on, is a different case and a worse one. The stylesheet leaves out the buttons that need the script, and shows every panel of the tabs, only where the browser reports that scripting is off. With scripting on and no script, those buttons are drawn and do nothing, and the tabs show the selected panel and the one a link points to.

## When a prerendered page becomes interactive

By default the server renders an interactive page to HTML first, so that it shows at once. This is prerendering. When the code has started, Blazor renders the page again and takes over. The library makes one promise about that moment and declines another.

**The promise: nothing flashes.** The first interactive render of a component produces the markup that the prerender produced, with the same ids. The browser tests of the library compare the two.

**What is not kept: focus, and edits that .NET has not received.** Blazor replaces the prerendered elements of the interactive part with new ones. Anything the reader did to the old elements in the meantime goes with them, and the library restores none of it. Run against a host built from the packed library, in both interactive modes:

| What the reader did before the page was interactive | After the takeover |
| --- | --- |
| Typed into a text input and stayed in it | The input shows the value the server rendered. The typed text is gone, and focus is on the page, not in the input. |
| Submitted a prerendered `EditForm` | The browser posted it as an ordinary form. The response showed the posted values and the validation messages. When that page became interactive, the form started again from a new model, without the values or the messages. |
| Chose a file in a prerendered `FlFileDropZone` | The zone holds no file. |

Static parts of the page are not replaced: a form that is outside the interactive component keeps what was typed into it.

The time between the two renders is short on a fast connection, and long enough to type in on a slow one or while WebAssembly downloads. A host chooses one of three answers:

1. **Accept it** where the first thing a reader does is read: a dashboard, a list.
2. **Keep the form static.** A form on a page with no render mode is never taken over. It posts, and the server answers. Every input of the library works this way; see [Build forms](forms.md#a-form-that-posts-with-no-interactive-mode).
3. **Turn prerendering off**, as below. Nothing is shown until the page is interactive, so there is nothing to lose.

### Turning prerendering off

Prerendering is a setting of the render mode, and it is decided at the top-level interactive boundary: the outermost component that carries a render mode. **A component inside an interactive parent cannot change it.**

Where the whole application has one mode, the boundary is `Routes`:

```razor
<HeadOutlet @rendermode="new InteractiveServerRenderMode(prerender: false)" />
…
<Routes @rendermode="new InteractiveServerRenderMode(prerender: false)" />
```

Where pages choose, the boundary is the page:

```razor
@page "/projects/edit"
@rendermode @(new InteractiveServerRenderMode(prerender: false))
```

`InteractiveWebAssemblyRenderMode` and `InteractiveAutoRenderMode` take the same argument. The price is a page that is empty until the code runs, and no HTML at all for a reader without script. The framework's own account is in [Prerender ASP.NET Core Razor components](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/prerender?view=aspnetcore-10.0).

## Focus after an overlay closes

This is a different matter from the takeover, and here focus is looked after. When a dialog, a drawer, a menu, a popover or the command palette closes, focus goes back to the control that opened it, or that had focus when a shortcut opened it. The browser does this by itself in most cases, with or without script, and the library's script covers the cases where a browser leaves focus on the page. It works the same in the three render modes. [Decision record 0006](../decisions/0006-overlay-contract.md) has the rules; these are the ones a host meets:

- **Open an overlay from a real button that names it**, also when your code owns the open state. The browser then knows the opener in every engine:

```razor
<FlButton command="show-modal" commandfor="rename">Rename project</FlButton>

<FlDialog id="rename" Title="Rename project" Size="FlSize.Small">
    <ChildContent>
        <p>The project keeps its address.</p>
    </ChildContent>
    <Footer>
        <FlButton command="close" commandfor="rename">Cancel</FlButton>
    </Footer>
</FlDialog>
```

- **Focus moves only where it would be lost.** If the reader pressed another control while a popover was open, focus stays on that control.
- **When the opener is gone**, disabled or hidden by the time the overlay closes, focus goes to the nearest element around its place that can take focus. Give the region around such content `tabindex="-1"` so that there is one. The main region of `FlAppShell` has it.
- **An overlay that your code removes while it is open** counts as closed, and focus goes back by the same rules.

The two meet in one case. An overlay that is open at the moment of the takeover is prerendered markup like the rest: it is replaced with it, and the script treats the old one as an overlay that was removed.

| | Takeover of a prerendered page | An overlay closes |
| --- | --- | --- |
| Focus | Lost if it was inside the interactive part. | Back on the opener, or on the nearest fallback. |
| Edits not yet received by .NET | Lost. | Not affected: closing a dialog replaces nothing. |
| Who acts | Blazor replaces the markup. The library restores nothing. | The browser, and the library's script where the browser falls short. |
| What a host can do | Keep the form static, or turn prerendering off. | Open overlays from invoker buttons, and give a fallback region a `tabindex`. |

The gallery has a page for each overlay (`dialog`, `drawer`, `menu`, `popover`, `tooltip`, `command-palette`) and one for the rules they share (`overlays`, [source](../../gallery/Gallery.Client/Pages/Overlays.razor)).

## See the modes side by side

The gallery runs every page in the three modes, chosen by the first part of the address: `/static/render-modes`, `/server/render-modes` and `/wasm/render-modes` are one page ([source](../../gallery/Gallery.Client/Pages/RenderModes.razor)), and the first switch in its header moves the page in view from one mode to another. The [gallery host](../../gallery/Gallery/Components/App.razor) is a worked example of one mode for the whole application, set in one place.
