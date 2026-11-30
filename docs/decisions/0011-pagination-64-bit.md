# 0011. Pagination with 64-bit totals, and lists with no total

Status: accepted, 30 November 2026.

## Context

A host such as the FluentCMS admin counts records with a `long` and builds page addresses from a `long` page. `FlPagination` took an `int` total and an `int` page, so a host with more than Int32.MaxValue results had to cast, and a cast either throws or reports a wrong range. Widening the total alone would not do: with a page size of one, the page number passes Int32.MaxValue as soon as the total does, and the page reaches the host again through `Href` and `PageChanged`. [Issue 158](https://github.com/fluentcms/FluentCMS.Components/issues/158) asked for the limits to be defined. No version of the package has shipped, so the change breaks no released API.

## Decision

- **`TotalItems` and `Page` are `long`; `Href` is `Func<long, string>` and `PageChanged` is `EventCallback<long>`.** Every page number the pager renders or sends has the same type as the total it comes from.
- **`PageSize`, `PageSizes` and `PageSizeChanged` stay `int`.** A page is rendered whole, so its size is small; an `int` size cannot limit the range of pages.
- **The limits.** Any total from 0 to Int64.MaxValue with any size from 1 to Int32.MaxValue. A negative total or a size below one throws, as before. A page out of range is shown as the nearest page and sends nothing.
- **No arithmetic can overflow.** The page count is `(total - 1) / size + 1`. The first item of the current page is `(page - 1) * size + 1`, which is never above the total because every page before it is full, and the last item adds the smaller of the size and what is left. No product of the page and the size is taken.
- **The work does not grow with the total.** The pager renders at most seven places and two steps, and calls `Href` only for them.
- **The range is the position.** The range text says which rows a page holds, and it is a polite live region. `FlTable` gets no row index: a host that wants the position in each row shows it in a column, as the gallery does.
- **A cursor or an unknown total is not this pager.** It is a Load more button, with the count of loaded rows in a status and a link that carries the cursor where no code runs. The library adds no part for it, and a host never makes up a total to use `FlPagination`.

## Consequences

A host passes its `long` total and page as they are, and its `Href` and `PageChanged` take `long`. A method group that took an `int` page no longer converts, so a host written against the earlier preview changes the parameter type; a lambda keeps compiling. A host that keeps its page in an `int` must clamp what it receives. The Pagination page of the gallery shows three billion rows and one more than Int32.MaxValue, and describes Load more.
