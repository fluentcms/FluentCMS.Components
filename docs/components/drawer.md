# Drawer

A panel that slides in from a side of the view and keeps the page in sight behind it. It is a native modal dialog: a button opens it with no script, and Escape, its close button or a press on the backdrop closes it.

- **Components:** `FlDrawer`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Opening, closing, modality and focus are the browser's and work with no script. The script of the package adds what the overlays share: focus back where the browser leaves it on the page, and a state that .NET owns. There is no drag gesture and no focus trap of the library's own.

## Examples

### At the inline end

The details or the form of one thing. The button names the drawer with `command="show-modal"` and `commandfor`. The drawer opens on the control that carries `autofocus`, holds Tab inside, and gives focus back to the button when it closes. The body scrolls; the header and the footer stay.

```razor
<FlButton command="show-modal" commandfor="edit-member">Edit member</FlButton>
<FlDrawer id="edit-member" Title="Edit member">
    <ChildContent>
        <FlField Label="Name">
            <FlTextInput name="name" autofocus @bind-Value="_name" />
        </FlField>
    </ChildContent>
    <Footer>
        <FlButton command="close" commandfor="edit-member">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" command="close" commandfor="edit-member">Save</FlButton>
    </Footer>
</FlDrawer>

@code {
    private string? _name = "Ada Lindqvist";
}
```

### State that .NET owns

In an interactive mode `@bind-Open` keeps a model in step with the drawer. The first button changes the model alone; the second is an invoker, and the model hears what the browser did. With the checkbox set, the host keeps its value when the page closes the drawer, so the drawer shows again. `OnClose` is called each time the page closes the drawer, after `OpenChanged`. In static mode only the invoker works.

```razor
<FlButton command="show-modal" commandfor="publish">Publish settings</FlButton>
<FlDrawer id="publish" Title="Publish settings" Side="FlDrawerSide.Start" Size="FlSize.Small"
          @bind-Open="_open" OnClose="Reset">
    <ChildContent>
        <FlSwitch name="public" Label="Visible to everyone" autofocus @bind-Value="_draft" />
    </ChildContent>
    <Footer>
        <FlButton Variant="FlButtonVariant.Primary" OnClick="SaveAsync">Save</FlButton>
    </Footer>
</FlDrawer>
<p role="status">Visible to everyone: @(_saved ? "yes" : "no")</p>

@code {
    private bool _open, _saved, _draft;

    // The page closed the drawer: the switch goes back to what is stored.
    private void Reset() => _draft = _saved;

    // Closes the drawer after the work is done.
    private async Task SaveAsync()
    {
        await Task.Delay(500);   // stands for the call that stores the settings
        _saved = _draft;
        _open = false;
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `string (attribute)` | `required` | The button that opens the drawer names it, and the title takes its id from it. |
| `Title` | `string` | `required` | The heading of the drawer, which is also the name of the dialog. |
| `ChildContent` | `RenderFragment?` | `null` | The body, which scrolls. Put `autofocus` on its first field. A body of text alone needs one thing that takes focus, so that the keyboard can scroll it. |
| `Footer` | `RenderFragment?` | `null` | The actions under the body. Without it the drawer has no footer. |
| `Side` | `FlDrawerSide` | `End` | The logical side the drawer comes from: `End` or `Start`. |
| `Size` | `FlSize` | `Medium` | The width: 20, 30 or 40 rem. |
| `RequireAction` | `bool` | `false` | Escape, the backdrop and the close button do not close it, whatever `closedby` the host sets: only a button of the `Footer` does, which it then needs. Set it while there is something to lose. |
| `Open` | `bool` | `false` | Whether the drawer is open. The script of the package carries it out, so a page can start with it open in static rendering too. |
| `OpenChanged` | `EventCallback<bool>` | `None` | Tells an interactive host that the page opened or closed the drawer. Keep `Open` unchanged to refuse. |
| `OnClose` | `EventCallback` | `None` | Called in an interactive mode each time the page closes the drawer: Escape, the backdrop or a close button. A change the host made itself is not reported. |
| `CloseLabel` | `string?` | `null` | The name of the close button. By default the text of `FlText.Close`. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the dialog. Your classes are added to its own. `closedby` is `any` unless you set it: `closerequest` keeps Escape and drops the backdrop. |

## Keyboard and ARIA

- **ARIA and keys.** The modal dialog pattern, named by its title through `aria-labelledby`. It opens on the control with `autofocus`, or on the close button. Tab and Shift+Tab stay inside. Escape, the close button and a press on the backdrop close it, and focus goes back to the button that opened it.

## Spec

- **Element.** A `dialog` with a `header` that holds the `h2` and the close button, a `div` for the body and an optional `footer`. A `button` with `command="show-modal"` and `commandfor` opens it as a modal.
- **Motion.** The drawer slides in by its own width and the backdrop fades. Where the browser can, it slides out as well. Under reduced motion it appears in place.
- **Classes.** `fl-drawer` with `--start`, `--s` and `--l`. Parts: `__header`, `__title`, `__close`, `__body` and `__footer`.
- **Tokens.** Raised surface, border, text and backdrop colours, the size steps, the large shadow and the slow duration. Own: `--fl-drawer-width`, `-start`, `-end`, `-edge-start`, `-edge-end`, `-from` and `-direction`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlDrawer needs an id: the button that opens it names it, and its title takes its id from it.
- FlDrawer needs a Title: it is the name of the dialog.
- A drawer that requires an action needs a Footer with a button that closes it, such as command="close": Escape, the backdrop and the close button do not.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
