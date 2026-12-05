# 0013. Dialogs and drawers that close only by an action

Status: accepted, 30 November 2026. Amended by [record 0019](0019-escape-where-closedby-is-missing.md), for a browser with no `closedby`.

## Context

The admin shows a new API key or a set of recovery codes once, and a run of bulk work must ask before it stops. Escape, a press on the backdrop or the close button of the header must not lose either by accident (issue 152). [Record 0006](0006-overlay-contract.md) gave every overlay the browser's dismissal: `FlDialog` and `FlDrawer` render a close button in the header, an ordinary dialog and a drawer have `closedby="any"`, and an alert dialog drops the backdrop but keeps Escape. A bound host can refuse a toggle, but under rule 0006 that closes the overlay and shows it again, with focus on its first control. An editing drawer with changes that are not saved has the same problem.

### What was run

A bare page with `<dialog closedby="none">` opened by an invoker, on Windows 11 with the builds of record 0006 (Chromium 156, Firefox 157 and the WebKit build for Windows):

| Case | Chromium, Firefox and the WebKit build |
| --- | --- |
| `'closedBy' in HTMLDialogElement.prototype` | Yes |
| Escape, once and twice | No `cancel` event, no close, focus stays where it was |
| A press on the backdrop | No close. Focus goes to the dialog element itself, not to the page, and Tab goes on to its first control |
| A button with `command="close"` | Closes, and focus goes back to the opener |

A `cancel` listener that calls `preventDefault()` was tried as the other way. Firefox and the WebKit build report a `cancel` that cannot be cancelled when the dialog was opened with no activation of the page, so it is no guarantee.

## Decision

- **`RequireAction`, a `bool` on `FlDialog` and on `FlDrawer`, `false` by default.** When it is set the component renders `closedby="none"` and no close button. The browser then closes the dialog for no close request: Escape, the backdrop and the header do nothing, and no toggle is reported, so `OpenChanged` and `OnClose` are not called, and the overlay is never closed and shown again. The header holds the title alone, so the keyboard never stops on a control that dismisses. A drawer ignores the `closedby` of its host while the parameter is set.
- **The action is a button of the `Footer`, and the footer is required.** A dialog or a drawer that requires an action and has no footer throws when it renders, as a dialog without a title does. The component cannot see whether a button of the footer closes it, so the gallery and the parameter tables say how: give it a name that says what it does, such as Done or Cancel, and make it an invoker with `command="close"` and `commandfor`. That works in static rendering with no script, and in an interactive mode .NET hears it as any close of the page. A form with `method="dialog"` works the same way. In an interactive mode a button that sets a bound `Open` to `false` also closes it; that is a close by .NET and is not reported back, as before.
- **No script.** `closedby` is native in the three engines, so the script adds nothing: no key listener, no `cancel` handler, no new attribute. The focus rules of record 0006 hold unchanged when the action closes the overlay.
- **The rules of an ordinary overlay stay.** Without `RequireAction` a dialog, an alert dialog and a drawer are dismissed as before. `RequireAction` with `Alert` is an alert dialog with no Escape.
- **One policy for both.** A drawer with unsaved changes was the case for a header action of its own. `closedby` on the drawer was already the host's, but the close button is a native close command and a host could not change it, and a header button that called .NET would be dead in static rendering and would need a callback of its own. The problem is the one of the dialog, so the drawer takes the same parameter: a host sets it while there is something to lose. Its Cancel then opens a confirmation, an alert dialog over the drawer, with a native invoker. Declining closes only the confirmation, and the browser gives focus back to Cancel with the drawer and its content as they were. Discarding closes both in one render, and focus goes back to the opener of the drawer by rule 3 of record 0006.
- A bound host may still refuse a toggle. That is the right tool for a model that decides late; where the decision is known before Escape is pressed, `RequireAction` is the one with no close and show again.

## Consequences

- The library has two new public members, `FlDialog.RequireAction` and `FlDrawer.RequireAction`. Nothing else in the API changes.
- The gallery shows a key that is shown once (Dialog, *Explicit acknowledgement*) and an editing drawer with a confirmation (Drawer, *Unsaved changes*). The proof is in `tests/FluentCMS.Components.Browser/Overlays/DialogTests.cs` and `DrawerTests.cs`, in static SSR with and without script, interactive server and WebAssembly, in Chromium: Escape, the backdrop and Tab dismiss nothing and leave focus in the overlay, no toggle is reported, and the named button closes it once with focus back on the opener.
- The guarded drawer needs an interactive mode, since only .NET knows that something has changed. In static rendering it is an ordinary drawer.
- A browser with no `closedby` treats the dialog as one whose Escape and backdrop close it, as before this record. The pass in real Safari, on macOS and on iOS, that [issue 142](https://github.com/fluentcms/FluentCMS.Components/issues/142) holds for record 0006 is to include these two specimens. What a screen reader says for a dialog with no close button belongs to the scenarios of [issue 99](https://github.com/fluentcms/FluentCMS.Components/issues/99). Neither was run here, and the automation above is not evidence for them.
