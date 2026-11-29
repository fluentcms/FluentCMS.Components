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
