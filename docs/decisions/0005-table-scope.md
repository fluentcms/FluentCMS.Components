# 0005. Table scope and state ownership

Status: accepted, 29 November 2026 ([maintainer decision on O7](https://github.com/fluentcms/FluentCMS.Components/issues/82#issuecomment-7255089221)).

## Context

The [content list](../../design/system/screens/content-list.html) shows a page of articles from a larger result set. A host may fetch just that page. Selecting the visible articles is not the same operation as selecting every article that matches a filter, and clicking a sort header is not a request for the component to reorder the page independently of the rest of the results.

## Decision

- `FlTable` and `FlColumn` render a semantic HTML table with headers, caller-supplied rows and column content, and stable caller-supplied row IDs. Row identity, selection and focus must not depend on a row's position after a sort or update.
- The caller owns the ordered sort keys and selected IDs. Only the primary sort header carries `aria-sort`; secondary keys expose their direction and rank to assistive technology. With JavaScript off, a sort header links to a real destination supplied by the caller.
- The header checkbox selects or clears **the visible page**. It does not select all matching results. A host can offer that broader operation separately. In a script-free form, native checkboxes submit the IDs of checked rows.
- Arrow keys move between focused rows; Space selects. A link, checkbox or other control inside a row keeps its own keyboard behavior. Preserve usable focus across row updates using stable identity.
- Include loading and empty states. Pagination is external ([#83](https://github.com/fluentcms/FluentCMS.Components/issues/83)). Virtualization, inline editing, column resizing and built-in data fetching are out of scope.

## Consequences

The component can express the same user intent on a server-rendered page and in an interactive host, without owning the query or the dataset. The host supplies destinations, applies changes and passes the resulting state back. Fetching, filtering and any all-matching bulk action remain host responsibilities.

[Issue #82](https://github.com/fluentcms/FluentCMS.Components/issues/82) owns implementation and verification of this contract. The [C2 screen acceptance issue](https://github.com/fluentcms/FluentCMS.Components/issues/85) must demonstrate it on the content list, including real navigation and form results without JavaScript. This decision settles O7; it does not by itself establish either acceptance gate.

## Update: single choice and row activation

[Issue 154](https://github.com/fluentcms/FluentCMS.Components/issues/154) asked whether a picker that takes exactly one row, and a list that opens a record and has other row actions, need table API. They do not; both are compositions, shown in the Choose one section of the Table page of the gallery.

- **Single choice is a radio in a templated cell.** The table gets no `SelectionName`, so it renders no checkbox and no select-all. Each row's cell holds `span.fl-radio` around a native `input.fl-radio__control` with the group's name, the row's ID as its value and a name of its own, such as "Choose Field audit". The browser keeps exactly one chosen, the arrow keys move the choice, and a form with no script posts the chosen ID. The caller keeps that ID and renders `checked` from it, so the choice follows the row through a sort. The row that holds the checked radio takes the selected look of the table.
- **The one addition is the `fl-radio` block**, a lone radio's look and 24 px target, as `fl-checkbox` is for a lone checkbox. It is CSS only.
- **Space on a focused row still reaches only the table's own checkbox.** In a single-choice table it does nothing; the radio is the control.
- **There is no Enter on the row.** The primary destination is an ordinary link in the row header and each other action is a button of its own, so a key on one never runs another. Adding Enter on the row would need the rule that a key on a nested link, radio, menu or button does not run it too; nothing has needed that yet.
- **Not seen**: what a screen reader says for the radios in a table, and the static page in Firefox and WebKit.

## Update: a value cut at one line

[Issue 223](https://github.com/fluentcms/FluentCMS.Components/issues/223) asked for a column whose long values, a title, an address or a JSON value that nobody sized, show one line and an ellipsis, and for the same in a table written by hand. It is one class, with no table API, shown in the Long values section of the Table page of the gallery.

- **The class goes on the element that holds the text.** `fl-table__truncate` on a `span` around the value, or on the link of a title. A column has no parameter for it: the cell is the host's fragment, and a link is a box of its own (`fl-link` is an inline block for its target), so the cut must be on the link, which only the fragment knows. The same class serves a cell written by hand.
- **The width is a custom property, not a parameter or a set of sizes.** `--fl-table-truncate-width` is 40 characters, as the admin's stand-in was; a host sets another number of characters in its own stylesheet, on the table, a cell or the element. A `MaxWidth` on the column would have to reach the page as a `style` attribute, which no component renders (records 0002 and 0010).
- **A table short of room narrows the column before its region scrolls.** The cut is a clamp to one line, and the value may break anywhere, so the column's least width is small: down to eight characters, below which the region scrolls as before. With `nowrap` and `text-overflow` the value would keep its full width as the least width of the column, and a table at 320 pixels would scroll for one long title.
- **The cut is at the value's own end.** The element isolates its text with `unicode-bidi: plaintext`, as record 0015 asks of a box that holds a value, so an English title in a right-to-left page loses its end at the right.
- **The whole value stays reachable.** The text is whole in the page, for a screen reader and a copy; the host gives the element a `title` with the same text for a pointer.
- **No wrapping variant.** Two lines and then a cut is the same clamp with another count; nothing needs it yet.
- **Seen** in the Playwright builds of Chromium, Firefox and WebKit, at 320 pixels in both directions and densities. The Windows build of WebKit puts the ellipsis at the page's end for an English value in a right-to-left page, as it does for the cut level of the breadcrumb and the label of a tag; `dir="auto"` on the element corrects it there. Not seen: Safari, and what a screen reader says for the `title`.

[Record 0018](0018-the-direction-of-a-cut-value.md) amends the cut of a long value: the element with `fl-table__truncate` also has `dir="auto"`. Without it Firefox paints the ellipsis of a value in the other direction over its beginning, and WebKit paints none.

## Update: a grid of checkboxes

[Record 0020](0020-checkbox-grid.md) answers the matrix of choices of [issue 283](https://github.com/fluentcms/FluentCMS.Components/issues/283) with a component of its own, `FlCheckboxGrid`, not with table API. It takes the look of `fl-table` and the way the table's selection is owned: the host keeps the ticked values, and a box, a row or a column proposes the whole new list.
