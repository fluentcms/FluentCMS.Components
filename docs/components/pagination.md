# Pagination

Move through a list. The caller chooses how to load each page; the pager never fetches or filters records.

- **Components:** `FlPagination`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Examples

### Reviews

```razor
<FlPagination Label="Review pages" Page="page" PageSize="size" TotalItems="total"
              PageHref="PageUrl" PageSizes="sizes" PageSizeForm="review-page-size" />
<form id="review-page-size" action="reviews" method="get">
    <input type="hidden" name="filter" value="@filter" />
    <FlButton Type="FlButtonType.Submit">Apply page size</FlButton>
</form>
```

Requires an interactive parent:

```razor
<FlPagination Label="Review pages" TotalItems="total" @bind-Page="page"
              PageSize="size" PageSizeChanged="ChangeSize" PageSizes="sizes" />
@code {
    private long page = 1;
    private void ChangeSize(int value) => (size, page) = (value, 1);
}
```

### Large totals

The total, the page and each destination are 64-bit numbers. The page shown is past Int32.MaxValue's row; the range says where its rows fall, and so does the position in each row.

```razor
<FlTable Label="Audit events" Rows="events" RowId="@(e => e.Id)" Columns="columns" />
<FlPagination Label="Audit event pages" Page="page" PageSize="10" TotalItems="total" PageHref="PageUrl" />

@code {
    private long page;
    private long total;

    private string PageUrl(long number) => $"events?level={level}&page={number}";
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Page` | `long` | `1` | One-based caller state. Stale input displays as the nearest available page without sending a change. |
| `PageSize, TotalItems` | `int, long` | `10, 0` | The positive size and nonnegative total, up to Int64.MaxValue. Zero items has no current page. |
| `PageHref, PageChanged` | `Func<long, string>, EventCallback<long>` | | Use one: links take the caller's destination unchanged, or buttons request an in-place page change. |
| `PageSizes` | `IReadOnlyList<int>` | `Empty` | Unique positive sizes. The caller's current size still appears if omitted from the choices. |
| `PageSizeForm, PageSizeName` | `string?, string` | `null, size` | Associate the select with a real caller form. Supply the submit button and preserve any query settings the list needs. |
| `PageSizeChanged` | `EventCallback<int>` | | Request a size in place instead of submitting a form. The caller decides which page to show with the new size. |
| `ShowRange, ShowPages` | `bool, bool` | `true, true` | Hide the range or show only previous and next. The total is still known. |
| `ShowPageCount` | `bool` | `false` | Adds “Page 2 of 13” after the range, or in its place when the range is hidden. Nothing is added while there are no items. |
| `Label, AdditionalAttributes` | `string?, dictionary` | | Name the landmark when several pagers share a page. Other attributes, including an ID and extra classes, go on the nav. |

## Keyboard and ARIA

- **Keyboard.** Tab and Enter on links; Tab, Enter or Space on buttons. Unavailable steps are not Tab stops. In place, the current button stays focusable but sends no further request. A step that reaches the first or the last page gives focus to the current page, or to the other step where the pager shows no pages.

## Spec

- **Element.** A named `nav`. Pages have native links or buttons. An ellipsis is not actionable.
- **Layout.** At narrow widths only previous, current and next remain visible. At wider widths the number window takes at most seven places.
- **State.** The caller keeps the page and size. The range, and the page count with it, is announced when it changes in place. The pager does not load records.
- **Limits.** Any total from 0 to Int64.MaxValue with any page size from 1 to Int32.MaxValue. No page, item number or destination wraps, and the work does not grow with the total. A cursor or an unknown total uses Load more, not this pager.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Pagination needs a positive PageSize and a nonnegative TotalItems.
- Provide PageHref for native page links or PageChanged for in-place controls, not both.
- A pagination Label must not be blank.
- PageSizes needs a named PageSizeForm or a PageSizeChanged callback, not both.
- PageSizes must contain unique positive values.
- PageHref must return a real destination for each available page.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
