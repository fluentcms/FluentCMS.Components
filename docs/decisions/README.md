# Decision records

A decision record is a short document that says what was decided, why, and what follows. It has a context, a decision and its consequences. A record is not edited to change history: a later record replaces it, and the old one says so.

| Record | Title | State |
| --- | --- | --- |
| [0001](0001-render-mode-contract.md) | Render mode contract | Accepted |
| [0002](0002-styling-architecture.md) | Styling architecture | Accepted |
| [0003](0003-script-policy.md) | Script policy | Accepted |
| [0004](0004-forms-model.md) | Forms model | Accepted |
| [0005](0005-table-scope.md) | Table scope and state ownership | Accepted |
| [0006](0006-overlay-contract.md) | Overlay and focus-return contract | Accepted |
| [0007](0007-menu-keys-and-checked-state.md) | The keys of a menu and who owns its checked state | Accepted |
| [0008](0008-toasts.md) | Toasts: who owns them, how they are read, and where they are under a modal dialog | Accepted |
| [0009](0009-file-drop-zone.md) | The file drop zone: what is bound, who sends, and what the script adds | Accepted |
| [0010](0010-command-palette-and-sortable-list.md) | The command palette and the sortable list: who owns what, and what a move is | Accepted |
| [0011](0011-pagination-64-bit.md) | Pagination with 64-bit totals, and lists with no total | Accepted |
| [0012](0012-one-announcement-path.md) | One announcement path for toasts and for results that need no toast | Accepted |
| [0013](0013-dialogs-that-require-an-action.md) | Dialogs and drawers that close only by an action | Accepted |
| [0014](0014-picker-completion.md) | How a picker answers after its dialog closes | Accepted |
| [0015](0015-text-in-the-other-direction.md) | Text in the other direction: which parts isolate it, and where a cut ends | Accepted |
| [0016](0016-problem-summary.md) | The summary of a form's problems | Accepted |
| [0017](0017-places-for-the-host.md) | Places for the host in a text input, a sortable list and a table | Accepted |
| [0018](0018-the-direction-of-a-cut-value.md) | The direction of a cut value: `dir="auto"` on a part that cuts it | Accepted |
| [0019](0019-escape-where-closedby-is-missing.md) | Escape on a dialog that requires an action, where `closedby` is missing | Accepted |
| [0020](0020-checkbox-grid.md) | A grid of checkboxes with a row and a column that tick all | Accepted |
| [0021](0021-a-zone-without-its-area.md) | A file drop zone without its area, and a list of files on its own | Accepted |
| [0022](0022-a-limit-on-the-toasts-shown.md) | A limit on the toasts shown at once | Accepted |
| [0023](0023-gallery-on-a-cloudflare-worker.md) | The gallery on a Cloudflare Worker | Accepted |
| [0024](0024-the-site-takes-the-address.md) | The site takes the address of the gallery | Accepted |

A new record takes the next number. The [implementation plan](../planning/implementation-plan.md) is the larger context.
