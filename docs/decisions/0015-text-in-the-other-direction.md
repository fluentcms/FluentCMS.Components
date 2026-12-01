# 0015. Text in the other direction

Status: accepted, 1 December 2026.

## Context

An admin in Arabic shows English titles, and one in English shows Arabic names. The Unicode bidirectional algorithm lays a piece of text out by the direction of the paragraph it is in, so an English title in a right-to-left cell is laid out from the right: a full stop or a question mark at its end moves to its start, a number in brackets lands on the wrong side, and when the title is cut with an ellipsis it loses its beginning, not its end. Some parts already set `unicode-bidi: plaintext`, which takes the direction of a paragraph from its own first strong character: the avatar, the badge, the breadcrumb, the counter of a field, the affix of an input, the names of a file drop zone, the pagination, the stat tile, the time of a timeline and the hint of a search field. A table cell, the value of a description list and the actions of a card did not, and only the breadcrumb said on which side a cut text ends (issue 172).

### What was seen

A page with `dir="rtl"`, a box of 160 pixels that cuts with an ellipsis, and the title "What's new in the spring release?", in Chromium:

| Rule on the box | Where the text starts | What is cut |
| --- | --- | --- |
| none | at the right edge | its beginning, at the left; the question mark is drawn first |
| `unicode-bidi: plaintext` | at the left edge | its end, at the right; the question mark stays last |
| `plaintext` and `text-align: match-parent` | at the left edge | its end, at the right |

A short English value in a right-to-left cell with `plaintext` sits at the left of the cell, as `dir="auto"` puts it; `text-align: match-parent` does not keep it at the right in Chromium.

## Decision

- **A value isolates its text.** A part isolates the text it shows with `unicode-bidi: plaintext` when that text is a value: data of the host or words a person typed, whose language the library cannot know. That is every part that cuts its text with an ellipsis, every cell of a table, the value of a description list, the actions of a card, and the parts listed above. Words of the interface (the label of a control, a help text, a message, the text of a button or of an item of the navigation, the words of `IFlTextProvider`) are in the language of the page and are not isolated, so that they follow the page.
- **A cut value loses its own end.** Its direction is its own, so the ellipsis is where the value ends in its own direction: an English title in a right-to-left page is cut at the right, an Arabic name in a left-to-right page at the left. Its beginning, which says what it is, always shows.
- **A value is aligned by its own direction.** As with `dir="auto"`, a short value in the other direction sits at its own start: an English title in a right-to-left cell is at the left of the cell. This is the price of the rule above for a block that holds the value directly, and the library accepts it: the other way, an inline wrapper around every value, would change the markup of every cell and every part, and cutting the beginning of a title is the worse fault.
- **No new parameter.** A host does not choose: the rule is in the stylesheet, and a host that renders its own markup in a part gets it.

## Consequences

- The stylesheet sets `unicode-bidi: plaintext` on the cells of `fl-table`, on the `dd` of `fl-description-list`, on `fl-card__actions` and on every part that has `text-overflow: ellipsis`.
- Each rule has a browser test on a page with mixed text in both directions: an English value in a right-to-left page and an Arabic value in a left-to-right page keep their punctuation in place and are cut at their own end.
- A column of a right-to-left table that holds values in both directions is not aligned on one edge. A host that wants one edge sets `unicode-bidi: normal` on those cells and puts each value in an element of its own with `dir="auto"`: the cell keeps the direction and the alignment of the page, and the value is isolated inside it. An element with `dir="auto"` alone is not enough, since Chromium takes the direction of the cell from it all the same.
