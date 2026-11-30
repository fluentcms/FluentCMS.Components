# 0012. One announcement path for toasts and for results that need no toast

Status: accepted, 30 November 2026. It adds to [record 0008](0008-toasts.md) and changes nothing in it.

## Context

The CMS sends the results of a save, a publish, the steps of a bulk action and its errors through one polite and one assertive live region. Some of those results need no toast: a step of an import is shown in the page and only has to be heard. `FlToastRegion` already holds such a pair and moves it into an open modal dialog (record 0008). A host that keeps a pair of its own beside it sends a result that is also a toast to two places, and it may be read twice. A host that drops its own pair loses the results that are no toast (issue 157).

The question is the smallest seam that lets each result have one owner of what is read, with or without a toast. It is not a new queue, a new place under a dialog or a new rule for time.

## Decision

- **`IFlToastService.Announce(string message, bool assertive = false)`** puts the words, unseen, into the list of the region that a toast of the same politeness would join: the assertive list when `assertive` is true, the polite one otherwise. It draws no toast. There is no other pair: a host that uses it removes its own.
- **One owner for each result.** A toast owns its words: a host that raises a toast announces nothing for the same result. A result with no toast is announced. A result shown in the page, such as the count of an import, is shown in words that are no live region, so that the page and the region do not both speak.
- **The entry is an element of the list**, a `p` with the classes `fl-toast-region__announcement` and `fl-visually-hidden`, keyed like a toast. So it is read when it is added, a render of the region does not make it again, and it moves into an open modal dialog and back with the toasts, where it is not inert. It has no role, no `aria-live` of its own and nothing to press, and focus never goes to it.
- **Lifetime.** It leaves after five seconds, on the same timer as a toast, and nothing is read when it leaves. The five seconds keep the list short, so that a region that moves into a dialog carries little old text with it. It has no number: `Dismiss` and the pointer and focus that hold a toast do not reach it, and the action of a toast cannot be confused with it.
- **Order.** Announcements and toasts join their list in the order they were raised. An error is still a toast with the `Danger` tone; `Announce(…, assertive: true)` is for an urgent result that has its own visible place.
- **The same words twice are two entries**, and are sent twice. The service does not hold back a repeat: "Saved" after a second save is news. A host that does not want a repeat keeps its last message and does not call again.
- **Where nothing can read it, `Announce` says so.** It returns false, and adds nothing, when no region of the scope is drawn: in a static page, while a page is prerendered, when the host has no `FlToastRegion`, or after the scope has ended. The host then shows the words in the page, for example in an `FlAlert` of the page that comes back after a post. Nothing pretends to announce where nothing will.
- `IFlToastService` gains one member. It is unshipped, so no released contract changes; a host that registers its own service implements it.

Other ways were weighed:

- **A second service, such as `IFlAnnouncer`, with its own pair.** That is the double pair this issue is about.
- **A second service that writes into the same region.** One more registration and one more name for the same scope and the same lists, with nothing gained.
- **A toast with a flag that hides it.** The validation, the close button, the holds and the action of a toast would all need an exception.

## Consequences

- Every rule of record 0008 still holds: the toast queue, the time of a toast, the place of the region under a modal dialog and the return of focus are unchanged, and a host that does not call `Announce` sees no change.
- The script is not changed. An announcement is moved with the region as a toast is.
- A host that puts its own live region in a page still owns what that region says: the library does not look for it.
- What is tested is what is inserted into a live region of the page, and where. The browser tests count those insertions with a `MutationObserver`, in the page and with a modal dialog open, and check that a render and the closing of the dialog insert nothing again. None of that shows what a screen reader says.

## Not heard

No screen reader was run. These cases join those of record 0008 for the manual pass of issue 99, in NVDA with Chrome and Firefox and in VoiceOver with Safari; real Safari on macOS and iOS is issue 142.

1. An announcement is read once, politely, and an assertive one at once.
2. A save that raises a toast is read once, not also as an announcement.
3. The same words announced twice in a row are read twice. If a screen reader skips the repeat, this record needs a rule for repeats.
4. With a modal dialog open, an announcement is read; when the dialog closes, an announcement still in the list is not read again (case 6 of record 0008).
5. Nothing is read when an announcement leaves.
