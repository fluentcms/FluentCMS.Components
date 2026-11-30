# 0006. Overlay and focus-return contract

Status: accepted, 29 November 2026.

## Context

[Record 0003](0003-script-policy.md) decided that a dialog, a drawer, a menu and a popover are native elements, and that the script adds one thing to them: focus back to the opener where the browser leaves it on the page. Milestone C3 builds `FlDialog`, `FlDrawer`, `FlMenu`, `FlPopover` and, later, the command palette. They need the same rules, and those rules had not been written or proved. This record holds them (issue 86). It is about an overlay that closes. It is not about focus across prerendering: the script restores nothing there, and an overlay that is open when the interactive render replaces the markup is simply an overlay that was removed.

### What was run

Real `<dialog>` and `popover` markup with real invokers, first on bare pages and then on the [Overlays page](../../gallery/Gallery.Client/Pages/Overlays.razor) of the gallery, on Windows 11, with the builds that Playwright 1.64.1 brings:

| Engine | Build |
| --- | --- |
| Chromium | 156.0.8078.4 |
| Firefox | 157.0 |
| WebKit | A WebKit build for Windows that reports Safari 27.2. It is not Safari. |

### What the browsers do alone

| Case | Chromium and Firefox | WebKit build |
| --- | --- | --- |
| `beforetoggle` and `toggle` on a dialog and on a popover, with the invoker as `source` | Yes | Yes |
| A script that calls `showModal()` or `showPopover()` | The events fire with no `source` | The same |
| Opened from the keyboard, then closed by Esc, the backdrop or a close button | Focus goes back to the invoker | The same |
| Opened by a press, then closed | Focus goes back to the invoker, which the press had focused | A press gives a button no focus. Focus was on the nearest thing around the button that takes focus, or on the page, and goes back there. |
| A popover closed by a press on another control | That control keeps focus | The same for a field. A button or a checkbox gets no focus from a press, so focus is on the page or on what is around the control. |
| A popover closed by a press on no control | Focus is on the page | The same |
| The opener is removed while the overlay is open, then the overlay closes | Focus is on the page | The same |
| An open overlay is removed from the page | Focus is on the page, and no event fires | The same |
| A dialog opens from a button inside a popover | The popover closes. When the dialog closes its opener is hidden, and focus is on the page. | The same, and the popover closes with no `toggle` event |
| The `open` attribute is removed from a modal dialog | The dialog is out of sight and still modal: the page behind it stays inert. No event fires. | The same |
| An overlay opens and closes before the browser has reported the opening | One `toggle` event, for the state it ends in | The same |

The last but one row is what an enhanced navigation does. It keeps the dialog element and writes the server's attributes over it, and `open` is an attribute that the browser set.

## Decision

### The markup

- **An overlay** is a `<dialog>` with the class `fl-dialog`, `fl-drawer` or `fl-command-palette`, or an element with the `popover` attribute and the class `fl-popover` or `fl-menu`. It has an `id`.
- **An opener** is a `<button>` that names the overlay: `command="show-modal"` and `commandfor` for a dialog, `popovertarget` for a popover. A button that closes has `command="close"` or `popovertargetaction="hide"`. Several buttons may open one overlay.
- A dialog that a press on the backdrop may close has `closedby="any"`. The control that takes focus first has `autofocus`.
- There is no base component and no service. A component renders this markup. The drawer of `FlAppShell` is not on the list: it gives up modality when the shell grows wide, and keeps its own rule for that, the menu button if it shows and the main region if not.

### What the browser does, with no script

Opening and closing from an invoker, the top layer, the backdrop, modality (the page behind a dialog is inert and Tab stays inside), `closedby`, light dismissal of a popover, Esc, `autofocus`, and focus back to the control that had it. A dialog is modal and a popover is not: the page beside an open popover can be used. The script does none of this again. It holds no focus trap, no placement and no dismissal, and it never decides which overlay is open or on top. It keeps one note for each open overlay, of who opened it, and uses it for focus alone.

### What the script adds

1. **The opener.** When an overlay is about to open, the script notes who opened it: the `source` that the browser names. An overlay that .NET opens has no invoker of its own, so its opener is the control that had focus, or, where a press gave the button no focus, the control that was pressed last. A key forgets the press.
2. **Focus back, only where it is lost.** After a close, the script looks at where the browser left focus. It moves focus only when focus is on the page itself, on a control that cannot be seen, inside the overlay that closed, or on what was around the opener when a press gave the opener no focus. Focus on any other control is a destination that the reader or the host chose, and stays there. A control outside the overlay that was pressed while it was open is such a destination too: where the press gave it no focus, the script gives it focus in place of the opener.
3. **The fallback, in order.** The opener, if it can take focus. Then the opener of the overlay that held the opener, and so on outwards: an item of a popover that opens a dialog is hidden when the dialog closes, and focus goes to the button of the popover. Then, for an opener that is disabled or hidden, or that was removed while its overlay was open, the nearest element around the place of the opener that can take focus, such as a group or a region with `tabindex="-1"` or the main region of the app shell. If nothing takes focus, it stays on the page: a host that wants a sure place gives the region around its content a `tabindex`, as `FlAppShell` does.
4. **An overlay that is removed while open** is treated as one that closed, although no event fires: focus goes back by the same rules.
5. **`aria-expanded`** on a popover button, as before (issue 44). It is also corrected for a popover that a dialog closed with no event.
6. **A dialog after an enhanced navigation.** A dialog that is modal and has lost its `open` attribute is closed properly, as a new document would have it, so that the page can be used. An overlay with a state of .NET is brought to the state in the server's markup instead, open or closed.

Each of these is found from what the page shows (an event, the active element, a missing attribute). None asks which browser runs.

### A state that .NET owns

Native operation never needs .NET. A component that has an `Open` parameter with a callback adds two things, the same two as a bound `FlDisclosure`:

- It renders `data-fl-overlay-open="<state>:<answered>"` on the overlay: `1` or `0` for the state of the model, and the number of the last toggle of the page that it has answered. `0:0` is closed and nothing answered.
- It handles `@onfloverlaytoggle` (`FluentCMS.Components.OverlayEvents`) and stops it there with `@onfloverlaytoggle:stopPropagation`, since the event bubbles and an overlay around this one would take the toggle for its own. The script sends it for each toggle that the page made, with `{ "sequence": n, "open": true or false }` as the value of a `ChangeEventArgs`. The component sets its model, or leaves it to refuse, and renders the attribute with `n`.

The script carries out a render whose number is at least the number of its last report: it calls `showModal()` on a dialog and `showPopover()` on a popover, with the first invoker as `source` so that the stylesheet places it, and `close()` or `hidePopover()`. A render with an older number is an answer to an older toggle and changes nothing. A model that refuses a close therefore shows the overlay again, with focus on its first control as at any opening, and it keeps the opener it had unless another control was pressed since. A change that the model made is not reported back. The attribute is carried out when the page loads, whenever it changes, and after an enhanced navigation. In static rendering the event has no listener.

A toggle that is undone before the browser reports it is not reported, since the overlay is in the state that .NET knows. A host that closes an overlay in the same moment as the page opens it may hear the opening after its own render; the model then says what holds.

Wherever a control opens an overlay, render it as an invoker, also when .NET owns the state. The browser then names the opener in every engine, and .NET hears the toggle.

### What is not covered

- A control that is removed after its overlay has closed. That is a control that lost focus, not an overlay that closed.
- Focus across prerendering, and the first focus of an overlay beyond `autofocus`.
- The roving focus and the keys of a menu, which belong to `FlMenu`.

## Consequences

- `FlDialog`, `FlDrawer`, `FlMenu` and `FlPopover` render the markup above and add no focus code of their own. A new kind of overlay adds its class to the two selectors at the top of the overlay part of the script.
- The library has one new public type, `FluentCMS.Components.OverlayEvents.EventHandlers`, which Razor needs to know the event. It has no public base type.
- The script reads and writes one more attribute and sends one more event. The code for a state of .NET is shared with the disclosure.
- The proof is in `tests/FluentCMS.Components.Browser/Overlays` and runs in static SSR, interactive server and WebAssembly. `Harness/Overlay.cs` holds the checks that the tests of the components can use again. The focus code takes other paths in WebKit than in Chromium and Firefox, where a press gives the button focus and the browser gives it back unaided. So these tests have to run in all three engines. A pull request runs Chromium only, and the nightly workflow runs Firefox and WebKit: a fault in the WebKit paths shows a day late unless the tests are run by hand, as [CONTRIBUTING.md](../../CONTRIBUTING.md#browser-tests) describes.
- **A pass in real Safari is still owed**, on macOS and on iOS, before the overlays are called done (issue 93). It has to see focus after a pointer opening of each overlay, with and without the script. If Safari gives focus back by itself, the "until" of record 0003 is met and rule 2 has less to do; nothing else here depends on it.
- What a screen reader says when focus goes back was not heard.

## Update: the drawer of the app shell

Issue 88 built `FlDrawer` and put it in `FlAppShell` in place of the plain dialog. The dialog of the shell now carries `fl-drawer` beside `fl-app-shell__drawer`, so it is on the list above, and the sentence that leaves it out describes the shell as it was.

- **While the shell is narrow** its drawer follows this contract like any other: the menu button is its opener, and focus goes back to it after Esc, the close button, the backdrop and a followed link. The shell keeps its own net under that, for a menu button that cannot take focus: the main region.
- **When the shell grows wide while the drawer is open**, the script closes the dialog to give up modality, and the same element is drawn as the sidebar. That is not an overlay that closed: the control that has focus is still on the page, inside the element. So the script forgets its note of the opener before it closes the dialog, and rule 2 does not run. Focus stays on the control that had it, or goes to the main region when that control was the close button, which the sidebar does not show.
- **`FlDrawer` renders `data-fl-overlay-open` wherever .NET can hear it**, in an interactive mode and in its prerender, bound or not, as `FlDialog` does. A drawer with no binding follows the toggles of the page, and its `Open` parameter moves it only when the host changes the value. So a one-way `Open` is carried out after the page has toggled the drawer too, which a state rendered only for a bound host would not be. In static rendering a closed drawer carries no state: rule 6 brings an overlay with a state back to the server's markup after every update of the document, a streamed one too, and would close a drawer that the reader had opened.
- **The drawer of the shell closes with no slide**, in every engine. Closed, its dialog is also the sidebar, and the exit transition would run as well when the shell narrows through the breakpoint.

The proof is in `tests/FluentCMS.Components.Browser/Layout/AppShellDrawerTests.cs` and `Overlays/DrawerTests.cs`.

## Update: the pass in real Safari

The pass that the consequences above leave to issue 93 was not run there, since no Apple hardware was at hand. It is [issue 142](https://github.com/fluentcms/FluentCMS.Components/issues/142), which lists each case of this record and of [record 0003](0003-script-policy.md) as not run. It was postponed on 30 November 2026 to milestone C6: it is owed before `1.0.0`, and milestone C3 no longer waits for it ([plan, section 7](../planning/implementation-plan.md#7-testing)).

## Update: dismissal that requires an action

[Record 0013](0013-dialogs-that-require-an-action.md) adds `RequireAction` to `FlDialog` and `FlDrawer` (issue 152). Such an overlay renders `closedby="none"` and no close button, so the browser closes it for no close request and only a button of its footer closes it. The rules above for openers, focus back and a state of .NET are unchanged, and an overlay without the parameter is dismissed as this record says.
