# 0019. Escape on a dialog that requires an action, where `closedby` is missing

Status: accepted, 5 December 2026. Amends [record 0013](0013-dialogs-that-require-an-action.md).

## Context

Record 0013 renders `closedby="none"` on a dialog or a drawer with `RequireAction`, and adds no script. A browser with no `closedby` still closes a modal dialog on Escape, the default of its `cancel` event, and the record left it so. The admin of FluentCMS requires an action from the dialog of a bulk run until the run ends: in such a browser Escape closed the dialog while the run went on, and the action it required could no longer be reached (issue 258).

## Decision

- **The script refuses the `cancel` where `closedby` is missing.** Where `HTMLDialogElement.prototype` has no `closedBy`, the script listens for `cancel` on the document and calls `preventDefault()` when its target is a dialog, a drawer or a command palette of the library with `closedby="none"`. Where `closedby` is native, the listener is not added.
- **The attribute is the contract, not the parameter.** A drawer whose host sets `closedby="none"` is kept open the same way.
- **The key is not touched.** The `keydown` of Escape still reaches the page, so a handler of the host on the dialog hears it.
- **The backdrop needs nothing.** With no `closedby`, a press on it closes no dialog.

## Consequences

- Rule 2 of [record 0003](0003-script-policy.md) holds: the script does nothing that the browser does, since it acts only where `closedby` is missing.
- A `cancel` that the browser reports as not cancelable, as record 0013 saw for a dialog opened with no activation of the page, still closes the dialog. The script does not show it again.
- Chromium fires no `cancel` for `closedby="none"`, so the test in `DialogTests.cs` takes `closedBy` away before the script loads and sends the `cancel` itself. A browser that really lacks `closedby` is for the Safari pass of [issue 142](https://github.com/fluentcms/FluentCMS.Components/issues/142).
