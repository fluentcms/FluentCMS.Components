# Popover

A small panel that opens from a button and stays beside it: a set of filters, a form of one or two fields, a note with a link. It has a name and does not block the page. A press outside or Escape closes it. A thing that must be answered is a dialog, and a list of actions is a menu.

- **Components:** `FlPopover`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Opening, closing, the place and focus back are the browser's and work with no script. The script adds `aria-expanded`, focus back where the browser loses it, and the bound state, as the overlay contract says.

## Examples

### Content

The button of the host names the popover with `popovertarget`, and the browser does the rest: it opens the panel under the button, along its start edge, moves focus to the control with `autofocus`, and gives focus back when the panel closes. A button inside closes it with `popovertargetaction="hide"`. The last popover is at the end of the row and opens along the end edge of its button.

```razor
<FlButton Icon="FlIcons.Funnel" popovertarget="filters" aria-haspopup="dialog">Filter</FlButton>
<FlPopover id="filters" Title="Filters">
    <ChildContent>
        <FlField Label="Owner">
            <FlTextInput name="owner" autofocus @bind-Value="_owner" />
        </FlField>
    </ChildContent>
    <Footer>
        <FlButton popovertarget="filters" popovertargetaction="hide">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" popovertarget="filters" popovertargetaction="hide">Apply</FlButton>
    </Footer>
</FlPopover>

@code {
    private string? _owner;
}
```

### Bound state

With `@bind-Open` the model of the host is the state. The browser still opens and closes the popover from its button, Escape and a press outside, and the host hears each of those as a change. The first button changes the model alone. With the checkbox set, the host keeps its value when the page closes the popover, and the popover shows again. In static rendering only the button of the browser works.

```razor
<FlButton popovertarget="share" aria-haspopup="dialog">Share</FlButton>
<FlPopover id="share" Title="Share this project" @bind-Open="_share">
    <ChildContent>
        <p>Anyone in the workspace who has the link can open the project.</p>
    </ChildContent>
    <Footer>
        <FlButton popovertarget="share" popovertargetaction="hide">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" OnClick="CopyLink">Copy link</FlButton>
    </Footer>
</FlPopover>
<p role="status">Popover @(_share ? "open" : "closed") · Links copied: @_copied</p>

@code {
    private bool _share;
    private int _copied;

    // A button that runs .NET first closes the popover through the model.
    private void CopyLink()
    {
        _copied++;
        _share = false;
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `id` | `string` | | Required, as an attribute. The button that opens the popover names it with `popovertarget`, and a button inside closes it with `popovertargetaction="hide"`. |
| `Title` | `string?` | | The heading of the panel, and its name. |
| `Label` | `string?` | | The name of a panel that has no title. A popover needs one of the two, or an `aria-labelledby` of the host. |
| `Align` | `FlAlign` | `Start` | The edge of the button that the panel opens along. `End` is for a button at the end of a row. |
| `Open` | `bool` | `false` | The state of the model, as for the dialog. With `@bind-Open` the value of the host is the state. With `Open` alone, a change of the parameter opens or closes the popover, and what the page does in between holds until the next change. |
| `OpenChanged` | `EventCallback<bool>` | | Called once for each time the page opened or closed the popover, in the order of the page. A host that keeps its value refuses the change. |
| `Actions` | `RenderFragment?` | | What stands beside the title, such as a link that resets a set of filters. It needs a `Title`. |
| `ChildContent` | `RenderFragment?` | | The body. |
| `Footer` | `RenderFragment?` | | The buttons at the end of the panel. |

## Keyboard and ARIA

- **ARIA and keys.** A dialog that is not modal, named by its title or its label. Enter or Space on the button opens and closes it. Focus goes to the control with `autofocus`; without one it stays on the button, and Tab moves into the popover next. Escape closes it and gives focus back to the button. Tab leaves it after its last control. The script keeps `aria-expanded` on the button.

## Spec

- **Element.** `<div class="fl-popover" popover role="dialog">` with the `id` of the host. The opener is a `<button>` of the host with `popovertarget` and `aria-haspopup="dialog"`; several buttons may open one popover.
- **Placement.** CSS anchor positioning against the button that opened it: below the button along its start edge, or along its end edge with `Align="End"`. A popover that has no room below opens above, and one that has no room along its edge takes the other. The edges follow the direction of the text.
- **Classes.** `fl-popover`; `fl-popover--end`; parts `fl-popover__header`, `__title`, `__body`, `__footer`
- **Tokens.** `--fl-popover-area`, `--fl-popover-width`

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlPopover needs an id: the button that opens it names it with popovertarget.
- Label names a popover that has no Title; supply one of the two.
- FlPopover needs a name: a Title, a Label, or an aria-labelledby.
- Actions stand beside the Title in the header; supply a Title.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
