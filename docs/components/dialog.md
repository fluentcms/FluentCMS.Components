# Dialog

A task or a question over the page, which waits for an answer. A button opens it as a modal: the browser holds focus inside, closes it and gives focus back, with no script and no circuit. A confirmation is an alert dialog, and only its own button runs the action.

- **Components:** `FlDialog`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Opening, closing, modality and focus are the browser's and work with no script. `Open`, `OpenChanged` and `OnClose` need an interactive mode, apart from an `Open` that the server renders, which the script of the library carries out when the page loads.

## Examples

### Sizes

A button names the dialog with `command="show-modal"` and `commandfor`. The dialog opens on the control with `autofocus`. Escape, the close button, a button with `command="close"` or a press on the backdrop closes it, and focus goes back to the button that opened it. A form in the body with `method="dialog"` closes it when it is sent; its button sits in the footer and names the form.

```razor
<FlButton command="show-modal" commandfor="rename">Rename project</FlButton>

<FlDialog id="rename" Title="Rename project" Size="FlSize.Small">
    <ChildContent>
        <form id="rename-form" method="dialog">
            <FlField Label="Name">
                <FlTextInput name="name" autofocus @bind-Value="_name" />
            </FlField>
        </form>
    </ChildContent>
    <Footer>
        <FlButton command="close" commandfor="rename">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit" form="rename-form">Rename</FlButton>
    </Footer>
</FlDialog>

@code {
    private string? _name = "Quarterly report";
}
```

### Confirmation

Set `Alert` for a question that must be answered before a thing is lost. The dialog is then an alert dialog that its `Description` describes, and a press on the backdrop does not close it. Put `autofocus` on the button that changes nothing. Cancel, the close button and Escape only close the dialog. The action is a button of its own: here it sends a form, so it also works where no code runs in the browser, and in an interactive mode the same form calls .NET. This sample deletes nothing: the project is a line on this page.

```razor
<FlButton Danger command="show-modal" commandfor="delete">Delete project…</FlButton>

<FlDialog id="delete" Alert Size="FlSize.Small" Title="Delete this project?"
          Description="Quarterly report and its 24 files are deleted for every member. This cannot be undone."
          @bind-Open="_open">
    <Footer>
        <FlButton autofocus command="close" commandfor="delete">Cancel</FlButton>
        <form method="post" @formname="delete-project" @onsubmit="Delete">
            <AntiforgeryToken />
            <FlButton Variant="FlButtonVariant.Primary" Danger Type="FlButtonType.Submit">Delete project</FlButton>
        </form>
    </Footer>
</FlDialog>
<p role="status">Project @(_deleted ? "deleted" : "kept")</p>

@code {
    private bool _open;
    private bool _deleted;

    // Only the form calls this. In an interactive mode the same render closes the dialog.
    private void Delete()
    {
        _deleted = true;
        _open = false;
    }
}
```

### Explicit acknowledgement

Set `RequireAction` for a dialog that must not be lost by accident, such as a key that is shown once. The dialog renders `closedby="none"` and no close button, so Escape, a press on the backdrop and the header close nothing, and the page hears no toggle. Only a button of the `Footer` closes it, and a dialog that requires an action without a footer is refused when it renders. Give the button a name that says what it does, such as Done, and make it an invoker with `command="close"`: it then works in static rendering with no script, and in an interactive mode .NET hears the close as any other. A button that only calls .NET, or a form with `method="dialog"`, also closes it in an interactive mode. The key below is a sample and stores nothing.

```razor
<FlButton command="show-modal" commandfor="api-key">Create an API key</FlButton>

<FlDialog id="api-key" RequireAction Size="FlSize.Small" Title="Copy your new API key"
          Description="This key is shown once. Store it somewhere safe before you close this dialog.">
    <ChildContent>
        <p><code>@_key</code></p>
    </ChildContent>
    <Footer>
        <FlButton Variant="FlButtonVariant.Primary" autofocus command="close" commandfor="api-key">Done</FlButton>
    </Footer>
</FlDialog>

@code {
    private string _key = "sample-key-0000-0000-0000";
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `string` | `Required` | An attribute, not a parameter. The buttons that open and close the dialog name it. The title gets `id-title` and the description `id-description`. |
| `Title` | `string` | `Required` | The name of the dialog, in its header. A confirmation asks its question here, with the verb of the action. |
| `Description` | `string?` | `null` | A text that describes the dialog, first in the body. An alert dialog needs it, or an `aria-describedby` of the host. |
| `ChildContent` | `RenderFragment?` | `null` | The body. With a description the body is a stack: the description, then each element of the content. |
| `Footer` | `RenderFragment?` | `null` | The actions, at the end, with the main one last. A `span.fl-dialog__status` first in it holds a status at the start. |
| `Size` | `FlSize` | `Medium` | Small, 480 px at most; Medium, 640 px; Large, 800 px. |
| `Alert` | `bool` | `false` | Makes it an alert dialog, which a press on the backdrop does not close. |
| `RequireAction` | `bool` | `false` | Escape, the backdrop and the close button do not close it: only a button of the `Footer` does, which it then needs. With `Alert` it stays an alert dialog. |
| `Open` | `bool` | `false` | The state that .NET asks for. With `@bind-Open` it follows the dialog; alone, a change of it opens or closes the dialog. |
| `OpenChanged` | `EventCallback<bool>` | `None` | Called for each toggle of the page, in an interactive mode. Keep `Open` as it is to refuse. |
| `OnClose` | `EventCallback` | `None` | Called when the page closed the dialog: Escape, the close button, a button with `command="close"`, a form with `method="dialog"` or the backdrop. It does not say which, and it is not a confirmation. It is also called when a host that takes `OpenChanged` keeps the dialog open. |
| `CloseLabel` | `string?` | `null` | The name of the close button in place of the text `FlText.Close`. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the dialog element. Your classes are added to its own, and your `aria-describedby` follows the description. |

## Keyboard and ARIA

- **Keyboard.** Enter or Space on the button opens it. Focus starts on the control with `autofocus`, or on the close button. Tab and Shift+Tab stay inside. Escape closes it, and focus goes back to the button that opened it; if that button is gone, to the nearest region around its place that takes focus. A dialog that requires an action ignores Escape, and Tab reaches its footer.

## Spec

- **Element.** `dialog` with a `header` that holds the title in an `h2` and the close button, a body and an optional `footer`. It is opened as a modal, never with the `open` attribute.
- **ARIA.** The title names it with `aria-labelledby`. A description is tied to it with `aria-describedby`. An alert dialog has `role="alertdialog"`.
- **Classes.** `fl-dialog`, `--s`, `--l`; parts `__header`, `__title`, `__close`, `__body`, `__description`, `__footer`, `__status`. A `span.fl-dialog__status` first in the footer holds a status, such as "3 chosen", at the start while the actions stay at the end; give it `role="status"` where it changes while the dialog is open. In markup written by hand, the sentence that describes the dialog takes `__description`. The gap under it is the gap of the stack or the form that holds it, so in another container the host sets one.
- **Tokens.** Raised surface, border, text, muted text and backdrop colours; the sizes `--fl-size-m`, `-l` and `-xl`; inset, gap, radius, shadow and motion tokens. It fades and rises by 8 px, and does neither under reduced motion.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A dialog needs a Title: it is the name of the dialog.
- A dialog needs an id: the buttons that open and close it name it with commandfor.
- Description must contain text; omit it for a dialog with no description.
- A dialog needs a Description or ChildContent.
- A dialog that requires an action needs a Footer with a button that closes it, such as command="close": Escape, the backdrop and the close button do not.
- An alert dialog needs a Description, or an aria-describedby, that says what its action does.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
