# 0022. A limit on the toasts shown at once

Status: accepted, 9 December 2026. Adds to [record 0008](0008-toasts.md) and [record 0012](0012-one-announcement-path.md), which still hold.

## Context

An error stays until it is closed (record 0008), so a run of failures, such as a bulk action or a lost connection, stacks errors without an end, each with its own close button. Record 0008 named the cost: "The service has no limit to the number of toasts." Issue 327 asks for a limit on the region and a rule for the rest, either the oldest leaves or the rest wait under a count, and that a toast that is not drawn is still announced.

A toast is read when it is added to a live list, and read again if it is added again (record 0008). That decides between the two rules.

## Decision

- **`FlToastRegion.Limit`**, an `int?`, is the most toasts the region draws at once. With none, which is the default, every toast is drawn, as before. A limit under 1 is refused. Announcements are no toasts and do not count.
- **The oldest leaves.** When one more toast comes, the service takes the oldest away, whatever its tone, as `Dismiss` does: its action is not run. The newest is the one a reader has just heard of, and it is drawn and read at once as before.
- **A toast that leaves before it was drawn is still read.** Several toasts raised in one event are drawn in one render, so those that the limit takes away in that moment were never drawn and never read. Each leaves its words in its place in its live list, unseen, as an announcement of record 0012, for the same five seconds: the title, and the second line after it. A toast that was drawn was read when it came, and leaves with nothing in its place. The region marks a toast as drawn while it renders it.
- **The limit is the service's to keep, and the region's to name.** The region gives its limit to the service, and the service applies it when a toast is shown, when the limit changes and when another region takes over. Only the region that draws the toasts of the scope counts; a second one's limit holds once it draws.

Other ways were weighed:

- **The rest wait, and a count says how many.** A waiting toast would have to be announced when it is raised, since a reader cannot wait for it, and it would be read a second time when it is drawn later. Or it would be read only when it is drawn, long after what it reports. Its time, and an action such as Undo, would also have to wait or run out unseen.
- **Older toasts hidden, and shown again when a newer one is closed.** A toast that comes back is added to its list again, and read again.
- **Errors kept before the other toasts.** A run of failures is the case of the issue, and a limit that errors do not count toward would not end it.

## Consequences

- A host that sets no limit sees no change, and needs no note in the release notes.
- An action of a toast that the limit takes away is gone, as after `Dismiss`. A host whose Undo must not be lost keeps its own way back, or a larger limit.
- `Dismiss` of a toast that the limit took away returns false, as for one that ran out.
- The script and the stylesheet are not changed.

## Not heard

No screen reader was run. These cases join those of record 0008 for the manual pass of issue 99:

1. Five errors raised at once with a limit of three: each of the five is read once, at once.
2. The oldest toast that leaves for a new one is not read again, and nothing is read for it leaving.
