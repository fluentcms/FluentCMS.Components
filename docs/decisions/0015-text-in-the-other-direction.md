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

A box with `plaintext` and no strong character of its own takes left to right, in Chromium as the algorithm says. A right-to-left cell with `plaintext` that holds a number ("1,234") draws it at the right, with `text-align: end`, where the numbers of the column are at the left; one that holds only a badge or a `<bdi>`, even with Arabic in it, puts it at the left, since an isolate is not read for the direction. The same element without `plaintext` on the cell, and with it on the badge or the `<bdi>` alone, keeps the cell's alignment and isolates the value.

## Decision

- **A value isolates its text.** A part isolates the text it shows with `unicode-bidi: plaintext` when that text is a value: data of the host or words a person typed, whose language the library cannot know.
- **The rule goes on the box that holds the text, never on a box that can hold only a number, a badge or a control.** Such a box would take left to right and leave its place in the page. So a cell of a table, the value of a description list and the actions of a card keep the direction of the page, and each element in them takes the direction of its own text, as `dir="auto"` does on an element: a link, a badge, a `<bdi>`. The title and the line of meta of a cell are boxes of the cell's kind: they keep the page's direction, and the elements in them take their own. Text written straight into a cell or a value, with no element around it, follows the page; a host puts a value there in a `<bdi>`, as the gallery does. The parts that hold a name or a title and fit it isolate their text themselves: a level of the breadcrumb, the title of a page header, the name of the navigation's site, a tag and a tag of a combobox; with the parts listed above.
- **A box that stretches across its row follows the page.** The label of an item of a tree, of an option of a combobox, the text beside an avatar and the name of a file fill their row. With `plaintext` a short English name in a right-to-left tree went to the far end of its row, away from its icon, and a count lay against it. There the text keeps the page's direction: it stays beside its icon, and an English name in a right-to-left page that is too long for its row is cut at its beginning. This is the one case where the second rule gives way.
- **A field follows the page.** The text a person types in an input or the field of a combobox is a value, but `plaintext` on a form control would put the caret of an empty field at the other end and move a number away from the end of its box. A host that takes text in either direction sets `dir="auto"` on the field, which the browser applies as the person types. Words of the interface are in the language of the page and are not isolated, so that they follow it: the label of a control, a help text, a message, the text of a button, a link or a heading of the navigation, a segment, the title of a card or a disclosure, a note of the bar, the choices of a select, and the words of `IFlTextProvider`. A host that puts a value in one of these isolates it itself, with `dir="auto"` on its own element.
- **A cut value loses its own end.** Its direction is its own, so the ellipsis is where the value ends in its own direction: an English title in a right-to-left page is cut at the right, an Arabic name in a left-to-right page at the left. Its beginning, which says what it is, always shows.
- **A value is aligned by its own direction.** As with `dir="auto"`, a short value in the other direction sits at its own start: an English title in a right-to-left cell is at the left of the cell. This is the price of the rule above for a block that holds the value directly, and the library accepts it: the other way, an inline wrapper around every value, would change the markup of every cell and every part, and cutting the beginning of a title is the worse fault.
- **No new parameter.** A host does not choose: the rule is in the stylesheet, and a host that renders its own markup in a part gets it.

## Consequences

- The stylesheet sets `unicode-bidi: plaintext` on the elements in a cell of `fl-table` but its title and its meta, on the elements in those two, on the elements in the `dd` of `fl-description-list`, on the children of `fl-card__actions`, and on every part that cuts a name or a title with `text-overflow: ellipsis` and fits it. Every part that cuts its text was looked at; the parts of the interface, the boxes that stretch across their row and the form controls were left to the page.
- Each rule has a browser test on a page with mixed text in both directions: an English value in a right-to-left page and an Arabic value in a left-to-right page keep their punctuation in place and are cut at their own end, and in the page's own language a number, a badge and the link of a title keep their place in their cell.
- A column of a right-to-left table that holds values in both directions is not aligned on one edge. A host that wants one edge sets `unicode-bidi: normal` on those cells and puts each value in an element of its own with `dir="auto"`: the cell keeps the direction and the alignment of the page, and the value is isolated inside it. An element with `dir="auto"` alone is not enough, since Chromium takes the direction of the cell from it all the same.

[Record 0018](0018-the-direction-of-a-cut-value.md) amends this one: a part that cuts a value also has `dir="auto"` on the element that cuts it, which the components render and a host that writes the markup adds, since WebKit otherwise paints the ellipsis over the beginning of a value in the other direction.
