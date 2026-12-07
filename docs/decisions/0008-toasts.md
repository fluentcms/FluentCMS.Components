# 0008. Toasts: who owns them, how they are read, and where they are under a modal dialog

Status: accepted, 30 November 2026. Amended on 7 December 2026 ([issue 319](https://github.com/fluentcms/FluentCMS.Components/issues/319)): a toast with an action stays; see the update at the end.

## Context

Section 4.6 of the [implementation plan](../planning/implementation-plan.md) names `IFlToastService`, which raises toasts, and `FlToastRegion`, which renders them "inside two live regions, a polite one and an assertive one for errors, which stay until dismissed". The design system draws the toast and its region on `design/system/actions-overlays.html`, with a page script that stands in for the library. Three things were open when the two were built (issue 91).

- **The modal trap.** [Record 0003](0003-script-policy.md) found a fault that every engine shares. A modal dialog makes everything outside it inert, and that includes a popover in the top layer. The drawn region is such a popover, a child of the page. Over an open dialog it is seen and cannot be used: a press on Undo goes to the dialog, and closes it where the dialog has `closedby="any"`. Tab does not reach it. A larger `z-index` changes nothing, since the top layer has no `z-index` and inertness is not a matter of stacking. Record 0003 left the answer to this issue.
- **Who keeps the time.** Record 0003 lists "the time of a toast, which stops while it is pointed at or holds focus" under what the script covers, and says that the line between the script and .NET is settled with each component.
- **How a toast is read.** The drawn markup gives each toast `role="status"`, or `role="alert"` for an error, and adds it to the page with its text already in it. The plan asks for two live regions. An element that arrives as a live region with its text is not read reliably; a live region that is already there, and gets a new child, is.

Nothing here could be heard: no screen reader was run. The cases for that pass are at the end.

## Decision

### The service owns the toasts

- `AddFluentCmsComponents()` registers `IFlToastService` as a **scoped** service. A scope is a circuit in interactive server rendering, the application in WebAssembly and a request in static rendering. So the toasts of one user are never drawn for another, and there is no queue of the whole application. A host that registers its own `IFlToastService` first keeps it, for a test or for a region of its own; `FlToastRegion` draws the toasts of the library's service only, and says so when it finds another.
- The service holds each message, its action and its time. `Show` takes an `FlToastMessage` and returns the number of the toast; `Dismiss` takes one away. A message that contradicts itself is refused with an `ArgumentException`: no title, an action with no words or words with no action, an error with a duration, a duration longer than a timer can count, or a toast that stays and has no close button.
- **An error is a toast with the `Danger` tone.** It is read at once and stays until it is closed or its action is used. Every other toast is read when the reader is free and leaves after five seconds, or after its `Duration`. `Timeout.InfiniteTimeSpan` makes a toast stay that is no error.
- **The time is .NET's**, on the `TimeProvider` of the host if it registered one. This replaces one line of the table of record 0003: the script does not time a toast. The region tells the service when the pointer enters or leaves a toast and when focus goes in or out, through the DOM events that Blazor already has (`pointerenter`, `pointerleave`, `focusin`, `focusout`). While either holds the toast its time does not run, and when both have left it starts again in full. A toast that stays has no handler for these, so a pointer that crosses it sends nothing. The reasons: the service is then the one owner of when a toast leaves, with or without a region; the rules can be tested with a clock that a test moves; and no new event type is needed.
- **The action runs once or not at all.** A press takes the toast out of the service first and then calls `OnAction`. A second press, or a press that crosses the end of the time, finds no toast and runs nothing. `OnAction` is an `EventCallback`, so the component of the host renders again after it.
- **A region that leaves the page loses no toast.** The service still holds them and their time runs on, and the next region draws what is left. The pointer and focus that held a toast are gone with the region, so those start again. One region draws the toasts of a scope: the first that was rendered. A second one renders the empty region and takes over when the first is disposed.
- **A scope that ends** stops its timers and drops its toasts. `Show` then does nothing and returns 0, so that a save that ends after its page is gone does not fail there.

### Two live regions that are there first

`FlToastRegion` renders, in an interactive mode and in the prerender of one:

```html
<div class="fl-toast-region-home">
  <div class="fl-toast-region" role="region" aria-label="Notifications" popover="manual">
    <div class="fl-toast-region__list" aria-live="assertive"><!-- the errors --></div>
    <div class="fl-toast-region__list" aria-live="polite"><!-- the rest --></div>
  </div>
</div>
```

- The two lists are in the page before any toast is. A toast is added to one of them as a child, and has no role and no `aria-live` of its own. So it is read once, when it is added, and nothing is read when it leaves.
- Each toast is a keyed element of its list. When a toast leaves, the ones after it stay the elements they were: a toast that was made again would be new text in a live region and be read a second time, and focus inside it would be lost.
- The prerender draws the empty region, whatever was raised while prerendering. Those toasts belong to the scope of the request, which ends with it: drawn, their buttons would do nothing, and the interactive render would take them away. A page that learns of a failure while it is prerendered says so in the page.
- The script shows the region as soon as it is on the page and keeps it shown. A popover that is not shown is not drawn, and a live region that is not drawn is not in the accessibility tree; showing the region when the first toast arrives would bring the list and its text at the same moment. An empty region takes no room and no press.
- The errors lie beyond the other toasts, and the newest of each kind is the one nearer to the corner. The drawn region mixes them by time; two live regions cannot, without an `order` in an inline style, which the content security policy of the library forbids.
- Where nothing is interactive the component renders nothing. The result there is an `FlAlert` in the page that comes back after the form was sent, which a host chooses with `RendererInfo.IsInteractive`. A toast is never the only feedback where there is no circuit.

### Under a modal dialog the region is inside the dialog

**While a modal dialog is open, the script moves the region into that dialog, as its last child, and shows it again. When the dialog closes, or is taken out of the page, the region goes back to its place.** With several modal dialogs it is in the one that opened last.

- A child of the modal dialog is not inert, in any engine: a toast is pressed, takes focus and is in the accessibility tree. Its place in the top layer comes after the dialog, since it is shown after the dialog opened, so it is drawn over the dialog and its backdrop. It stays at its corner of the view: the box of a popover is laid out against the view, and `overflow` of the dialog does not cut it.
- A press on a toast is not a press on the backdrop, so it does not close a dialog with `closedby="any"`. Tab reaches the action and the close button after the last control of the dialog, and stays inside.
- Any modal `<dialog>` counts, also one that is not of the library, since the browser makes the page inert for each alike. A dialog that is open and not modal (`show()`) makes nothing inert, and the region stays where it is.
- **Only the region moves.** The `fl-toast-region-home` element around it has no box and stays where Blazor rendered it. Blazor finds a sibling by the node it holds, so a node that Blazor rendered and a script moved would lead it astray at the next insertion beside it. The region is the only child of its home, so nothing is ever inserted beside it, and what Blazor adds or removes inside the region is found by the region itself, wherever it is. Two cases need the script: when the home leaves the page while the region is away, the region is removed too; and when a dialog leaves the page with the region in it, the region is put back in its home.
- A toast that is on the page when a dialog opens goes into the dialog with the region, and one that is in the dialog when it closes comes back with it. The element is the same, so the pointer or focus on it is not lost to a new copy.

Other places were weighed:

- **A larger `z-index`, or showing the region again without moving it.** Neither changes inertness. This is the drawn behaviour, and the trap.
- **Rendering the region inside `FlDialog` and `FlDrawer` from .NET.** Each overlay component would carry an outlet and its two lists in its markup, the service would have to know which dialog is open and on top, a host's own `<dialog>` would be left out, and a toast would be made again as a new element at every move.
- **Leaving the toast inert and usable after the dialog closes**, as the design page says. An Undo that runs out behind a dialog is no Undo.

### Focus

Focus never moves to a toast by itself. When a toast leaves by its time, focus is not touched. When the toast that holds focus leaves, because its action or its close button was used, the script puts focus back on the control that had it before focus went into the region, if that control still takes it. Inside a dialog that is a control of the dialog. This happens before the script carries out an overlay that the same render opened, so when the action of a toast opens a dialog, that control is the opener of the dialog and has focus again when the dialog closes.

## Consequences

- `FlDialog`, `FlDrawer` and the drawer of the app shell are not changed, and no overlay that comes later needs anything for toasts.
- The script holds the place of the region and the return of focus, and no timer. The initializer gains one block, a listener for `toggle` on a dialog and one for `focusin`.
- The stylesheet has two new classes, which the design page does not draw: `fl-toast-region__list` and `fl-toast-region-home`. The design page still describes the drawn behaviour, a region that is inert under a dialog and toasts with roles of their own; this record is the newer word, and the page is to be brought in line when it is next edited.
- A toast leaves at once. The stylesheet can fade a toast that is `hidden` before it is taken out, as the page script of the design does; the component removes it in one render.
- A region that is shown before a menu, a popover or a tooltip opens lies under it, since each is in the top layer in the order it was shown. Only a modal dialog moves the region.
- When a toast is raised in the moment the page opens a dialog, it is drawn in the page, inert, until the browser reports the opening a task later.
- A stack that is taller than the view runs out of it at the far end. The service has no limit to the number of toasts.
- The pointer and focus reach the server as events. On a slow connection a pointer that arrives in the last moment of a toast may be too late.

## Not heard: the cases for the pass with a screen reader

No screen reader was run for this record, and no Apple hardware was at hand. These are the cases for the manual pass of the overlays (issue 99), each in NVDA with Chrome and Firefox and in VoiceOver with Safari:

1. A toast that is no error is read once, after what is being read, and its action is named with it.
2. An error is read at once, and once.
3. Nothing is read when a toast leaves, by its time or by its close button.
4. A second toast does not make the first be read again.
5. With a modal dialog open, a toast that is raised is read, and Tab reaches its action after the last control of the dialog.
6. A toast that is on the page when a dialog opens, and so moves into it, is not read a second time; the same when the dialog closes. An error is the case to listen for.
7. The region is found as a landmark named Notifications, in the page and in the dialog.
8. In Safari on macOS and on iOS: the region is over the dialog, and a toast in it can be pressed.

## Update: a toast with an action stays

The admin gave each toast with an action `Timeout.InfiniteTimeSpan`, since an Undo that leaves after five seconds is gone before a reader who hears it, or who tabs to it, can press it. A time that the reader cannot turn off or extend fails WCAG 2.2.1, and holding the toast under the pointer or focus does not answer for a reader who is still on the way to it. The default is the library's to keep accessible, so:

- **A toast with an action and no `Duration` stays until it is closed or its action is used**, as an error does. Its pointer and focus send nothing, as for every toast that stays.
- **A `Duration` still counts.** A host that wants an action to run out names its time, and the toast leaves then, held by the pointer and focus as before.
- **A toast that is not `Dismissible` keeps its five seconds**, since one that stayed could leave only by its action.

A host of the preview whose toasts with an action set no `Duration` sees them stay. Nothing else changes: a toast without an action, an error and every message that was refused are as they were.
