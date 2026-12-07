# Own the state of an overlay from .NET

A dialog, drawer, popover or menu works with no .NET at all: the browser opens and closes it, and the library's script gives focus back to the opener. This guide is for a host that wants its model to own that state on raw markup. [Record 0006](../decisions/0006-overlay-contract.md) holds the reasons; this is the contract.

`FluentCMS.Components.OverlayEvents.EventHandlers` is public and supported. It teaches Razor the `@onfloverlaytoggle` event. The four other `EventHandlers` classes of the library are plumbing and not part of the contract.

## The contract

Add `@using FluentCMS.Components.OverlayEvents` to the page or to `_Imports.razor`, then put two things on the overlay element:

```razor
<dialog class="fl-dialog" id="publish" data-fl-overlay-open="@($"{(_open ? 1 : 0)}:{_answered}")"
        @onfloverlaytoggle="OnToggle" @onfloverlaytoggle:stopPropagation="true">…</dialog>

@code {
    private bool _open;
    private long _answered;

    private void OnToggle(ChangeEventArgs args)
    {
        // args.Value is { "sequence": 3, "open": false } as a JsonElement
        _answered = sequence;
        _open = open;   // or leave it, to refuse
    }
}
```

- `data-fl-overlay-open="<state>:<answered>"`: `1` or `0` for the state of your model, and the `sequence` of the last toggle you answered. `0:0` is closed and nothing answered.
- `@onfloverlaytoggle`: the script sends it for each toggle the page made, with `{ "sequence": n, "open": true or false }` as the `Value` of a `ChangeEventArgs`. Set your model from `open`, or leave it to refuse, and render the attribute with `n` as the answered number. Answer only a `sequence` greater than the one you hold.
- `@onfloverlaytoggle:stopPropagation`: the event bubbles, and an overlay around yours would take it for its own.

The script carries out a render whose number is at least that of its last report, with `showModal()` or `showPopover()` and `close()` or `hidePopover()`. A model that refuses a close shows the overlay again. A change your model made is not reported back.

## Where it works

- In static rendering the event has no listener; the browser owns the overlay.
- In interactive server and WebAssembly the model owns it, and the toggles of the browser reach it.
- Render each control that opens the overlay as an invoker (`command` and `commandfor`, or `popovertarget`), so the browser names the opener.

The gallery's Overlays page shows a dialog and a popover this way, and `FlDialog`, `FlDrawer` and `FlPopover` do the same with their `Open` parameter.
