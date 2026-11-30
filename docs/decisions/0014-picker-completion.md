# 0014. How a picker answers after its dialog closes

Status: accepted, 30 November 2026.

## Context

A picker hands its caller one result, after the dialog has closed and focus has gone back (issue 153). The admin's media picker reads the chosen file, sets `Open` to `false`, and answers its caller when the dialog has closed. [Record 0006](0006-overlay-contract.md) gives a dialog and a drawer two callbacks, and neither is a completion:

- `OpenChanged` reports a toggle of the page. A host that keeps its value refuses it, and the overlay shows again.
- `OnClose` is called when the page closed the overlay, also when the host then refuses, and never when .NET closed it.

The issue asked for a recipe on the public API first, and for a contract of its own after the close only if no recipe could promise the answer and the focus after it.

## Decision

No new API. The picker is a pattern of the host, and the gallery holds a working one: `gallery/Gallery.Client/Samples/ImagePicker.razor` and its caller `ImageField.razor`, on the Dialog page and inside a drawer on the Drawer page.

- **A request for each opening.** `PickAsync()` makes a request with its own `TaskCompletionSource` and sets `Open`. A call while one is open returns the same task.
- **The model decides, and answers once.** In `OpenChanged(false)` the picker either keeps `Open` (a refusal: nothing is answered, and the dialog shows again by record 0006) or closes and answers that the request was cancelled. Choose reads first, then closes and answers with the result if its request is still the open one. A second press, or a read that ends after Escape and a new opening, belongs to no open request and answers nothing. `TrySetResult` keeps it to one answer in every case.
- **The caller moves focus in its next render.** The task is made with `RunContinuationsAsynchronously`, so the caller resumes after the picker has rendered the close, and it moves focus in `OnAfterRenderAsync` of its own following render. By then the render that closes the dialog has reached the page: in server mode `OnAfterRenderAsync` waits for the browser to confirm the batch, and in WebAssembly the continuation runs in a later task than the batch. The script has closed the dialog in its observer of that batch, and the browser has given focus back to the opener, or the script to the region around an opener that is gone. Focus moved after that stays where the caller put it: rule 2 of record 0006 leaves focus on a control that can be seen.
- **The order a picker hears.** Escape or Cancel: `OpenChanged(false)`, `OnClose`, then the answer. A choice: the answer alone, since .NET closed the dialog. A refused close: `OpenChanged(false)` and `OnClose`, and no answer.
- **Taken out of the page while open.** No close is reported to a component that is gone. The picker answers an open request as cancelled in `Dispose`, and focus goes back by rule 4 of record 0006: to the opener, or, when it cannot take focus, to the nearest region around it.

## Consequences

- `OpenChanged` and `OnClose` keep their meaning, and the library has no new member.
- A caller that moves focus in the same continuation as the answer, before its own next render, is not covered: the dialog may still be modal, and the page behind it refuses focus. The gallery's page and the recipe say so.
- The proof is in `tests/FluentCMS.Components.Browser/Overlays/PickerTests.cs`, in interactive server and WebAssembly, in Chromium: a choice after a read, Escape and Cancel, a refused close, a second press, a late read, a picker taken out of the page while open, focus on the result once no dialog is modal, an opener that is gone, and a picker in a drawer. Static rendering keeps the native path of record 0006; the picker needs .NET there and its button is disabled.
- The ordering rests on `RunContinuationsAsynchronously`. In a trial without it, three runs failed the same way: in WebAssembly the caller moved focus while the dialog was still modal, and focus ended on the region around the opener; in both modes the answer to Escape came before `OnClose`. These tests fail if the recipe loses it. Firefox and WebKit run these tests in the nightly workflow and were not run by hand. What a screen reader says when focus moves to the result belongs to [issue 99](https://github.com/fluentcms/FluentCMS.Components/issues/99), and real Safari to [issue 142](https://github.com/fluentcms/FluentCMS.Components/issues/142).
