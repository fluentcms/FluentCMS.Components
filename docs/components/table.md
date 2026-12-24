# Table

Show a page of records with sorting and selection owned by the caller.

- **Components:** `FlTable`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Static fallback.** Sort links load the ordered page. Select individual rows and post the form when JavaScript is off. Pagination and selecting all matching records stay with the caller.

## Examples

### Reviews

Click a heading to make it the primary sort. Click again to reverse it, then again to remove it. In an interactive mode, hold Shift to change an additional key. The checkboxes select the visible page only.

```razor
<FlTable Label="Reviews" Rows="reviews" RowId="@(row => row.Id)" Columns="columns"
         SelectionName="selected" RowLabel="@(row => row.Title)"
         @bind-SelectedIds="selection" Sort="sort" SortChanged="ApplySort" SortHref="BuildSortUrl" />
<p>Selected: @string.Join(", ", selection)</p>

@code {
    private static readonly Review[] All =
        [new("rv-42", "Harbor access review", 92), new("rv-17", "Archive retention review", 18), new("rv-63", "Field audit", 71)];
    private readonly IReadOnlyList<FlColumn<Review>> columns =
    [
        new("title", "Title", row => @<span>@row.Title</span>) { RowHeader = true, Sortable = true },
        new("score", "Score", row => @<span>@row.Score</span>) { Numeric = true },
    ];
    private Review[] reviews = All;
    private IReadOnlyList<string> selection = ["rv-42"];
    private IReadOnlyList<FlSortKey> sort = [];

    // Title is the only sortable column, so the first key is the whole order.
    private void ApplySort(IReadOnlyList<FlSortKey> keys)
    {
        sort = keys;
        reviews = keys.Count == 0 ? All : [.. keys[0].Descending ? All.OrderByDescending(row => row.Title) : All.OrderBy(row => row.Title)];
    }

    private static string BuildSortUrl(IReadOnlyList<FlSortKey> keys) =>
        "reviews?sort=" + string.Join(',', keys.Select(key => key.Key + (key.Descending ? ":desc" : ":asc")));

    private sealed record Review(string Id, string Title, int Score);
}
```

### Choose one

For a single choice, put a named native radio in the cell of a column marked `Choice` and leave out `SelectionName`, so there is no select-all checkbox. The column is as narrow as the radio, its title is hidden, and the chosen row takes the colour of a selected one; a checkbox of the host in such a column does the same. Tab to the radios, and the arrow keys change the choice. The title link opens the record and the preview button is a separate row action; Enter on a focused row does neither.

```razor
<form method="post" @formname="relation" @onsubmit="Confirm">
    <AntiforgeryToken />
    <FlTable Label="Related review" Rows="reviews" RowId="@(row => row.Id)" Columns="columns" />
    <FlButton Type="FlButtonType.Submit">Use the chosen review</FlButton>
</form>
<p role="status">@message</p>

@code {
    private readonly Review[] reviews = [new("rv-42", "Harbor access review"), new("rv-17", "Archive retention review"), new("rv-63", "Field audit")];
    private string? message;
    private IReadOnlyList<FlColumn<Review>> columns = [];
    // Without script, the browser posts the chosen ID with the form.
    [SupplyParameterFromForm(FormName = "relation", Name = "chosen")] private string? Chosen { get; set; }

    protected override void OnInitialized() => columns =
    [
        new("choose", "Chosen", row => @<span class="fl-radio">
            <input class="fl-radio__control" type="radio" name="chosen" value="@row.Id"
                   checked="@(Chosen == row.Id)" aria-label="@($"Choose {row.Title}")"
                   @onchange="@(() => Chosen = row.Id)" />
        </span>) { Choice = true },
        new("title", "Title", row => @<a class="fl-link fl-link--quiet" href="@($"reviews/{row.Id}")">@row.Title</a>) { RowHeader = true },
        new("actions", "Actions", row => @<FlButton IconOnly Icon="FlIcons.Eye" Label="@($"Preview {row.Title}")"
                                                    OnClick="@(() => Preview(row))" />) { ActionsColumn = true },
    ];

    private void Confirm() => message = $"Related review: {reviews.FirstOrDefault(row => row.Id == Chosen)?.Title ?? "none"}.";
    private void Preview(Review row) => message = $"Previewing {row.Title}.";
    private sealed record Review(string Id, string Title);
}
```

### Choose several

A picker chooses rows with the table's own checkboxes but without the checkbox of the whole page. `SelectionTitle` puts a hidden title in the header of that column in place of that checkbox, and `SelectionLabel` names each checkbox from its row: “Choose Field audit” here, where the table would say “Select Field audit”. The chosen IDs post with the form. This relation holds two reviews at most, so the host refuses a third, and its checkbox goes back.

```razor
<FlTable Label="Reviews to link" Rows="reviews" RowId="@(row => row.Id)" Columns="columns"
         SelectionName="linked" SelectionTitle="Chosen" SelectionLabel="@(row => $"Choose {row.Title}")"
         SelectedIds="linked" SelectedIdsChanged="Link" />

@code {
    private readonly Review[] reviews = [new("rv-42", "Harbor access review"), new("rv-17", "Archive retention review"), new("rv-63", "Field audit")];
    private readonly IReadOnlyList<FlColumn<Review>> columns = [new("title", "Title", row => @<text>@row.Title</text>) { RowHeader = true }];
    private IReadOnlyList<string> linked = ["rv-17"];

    // The relation holds two reviews at most: a third is refused, and the table puts its checkbox back.
    private void Link(IReadOnlyList<string> ids)
    {
        if (ids.Count <= 2) linked = ids;
    }

    private sealed record Review(string Id, string Title);
}
```

### Long values

A value whose length nobody chose, such as a title, an address or a JSON value, can be cut at one line with an ellipsis. Put `fl-table__truncate` on the element that holds its text: a `span` around it, or the link of a title. The same class works in a table written by hand. It shows at most 40 characters; a host sets another width with `--fl-table-truncate-width` in its own stylesheet, on the table or on one element. Where the table is short of room, the column narrows, down to eight characters, before the region scrolls.

The whole value stays in the page, so a screen reader reads it and a copy takes it whole; a `title` with the same text shows it to a pointer. The element takes the direction of its own text, so the cut is at the value's own end: an English title in a right-to-left page loses its end at the right.

```razor
<FlTable Label="Published pages" Rows="pages" RowId="@(row => row.Id)" Columns="columns" />

@* In a table written by hand *@
<div class="fl-table-scroll" role="region" aria-label="Address of the first page" tabindex="0">
    <table class="fl-table">
        <tbody><tr><td><span class="fl-table__truncate" dir="auto" title="@pages[0].Address">@pages[0].Address</span></td></tr></tbody>
    </table>
</div>

@code {
    private readonly PublishedPage[] pages =
    [
        new("pg-12", "What's new in the spring release: our guide to publishing in many languages and regions",
            "https://example.com/news/2026/spring-release/whats-new-in-publishing-for-many-languages", 1840),
        new("pg-07", "Field audit", "https://example.com/audits/field", 320),
    ];
    private readonly IReadOnlyList<FlColumn<PublishedPage>> columns =
    [
        new("title", "Title", row => @<a class="fl-link fl-link--quiet fl-table__truncate" dir="auto" href="@row.Address"
                                          title="@row.Title">@row.Title</a>) { RowHeader = true },
        new("address", "Address", row => @<span class="fl-table__truncate" dir="auto" title="@row.Address">@row.Address</span>),
        new("words", "Words", row => @<text>@row.Words</text>) { Numeric = true },
    ];

    private sealed record PublishedPage(string Id, string Title, string Address, int Words);
}
```

### Wrapped values

A value that must stay whole, such as the name of the person who saved a version, can wrap onto more lines in place of pushing the other columns out of view. Put `fl-table__wrap` on the element that holds its text: a `span` around it, or the link of a title. The same class works in a table written by hand. The value breaks between words, and inside a word longer than its column. The column keeps at least 12 characters; a host sets another width with `--fl-table-wrap-min-width` in its own stylesheet, on the table or on one element.

```razor
<FlTable Label="Version history" Rows="versions" RowId="@(row => row.Id)" Columns="columns" />
<p role="status">@restored</p>

@* In a table written by hand *@
<div class="fl-table-scroll" role="region" aria-label="Who saved the last version" tabindex="0">
    <table class="fl-table">
        <tbody><tr><td><span class="fl-table__wrap" dir="auto">@versions[0].SavedBy</span></td></tr></tbody>
    </table>
</div>

@code {
    private readonly PageVersion[] versions =
    [
        new("v14", "Maximiliana Aurelia Montgomery-Fitzwilliam, for the editorial team", "Draft"),
        new("v12", "publishing-automation-service@editorial.example.com", "API"),
    ];
    private string? restored;
    private IReadOnlyList<FlColumn<PageVersion>> columns = [];

    protected override void OnInitialized() => columns =
    [
        new("version", "Version", row => @<text>@row.Id</text>) { RowHeader = true },
        new("saved-by", "Saved by", row => @<span class="fl-table__wrap" dir="auto">@row.SavedBy</span>),
        new("origin", "Origin", row => @<FlBadge>@row.Origin</FlBadge>),
        new("restore", "Restore", row => @<FlButton IconOnly Icon="FlIcons.RefreshCw" Label="@($"Restore {row.Id}")"
                                                    OnClick="@(() => Restore(row))" />) { ActionsColumn = true },
    ];
    private void Restore(PageVersion row) => restored = $"Restored {row.Id}.";
    private sealed record PageVersion(string Id, string SavedBy, string Origin);
}
```

### A failed read

The table reads nothing, so a failed read is the host's to say. Pass no rows and put the failure in `Empty`, in an element with `role="alert"` around a small empty state whose action reads again: the table keeps its name, its header and its frame, the sort links stay, and the checkbox of the page is disabled while there are no rows.

`Busy` wins over `Empty`, so Try again shows the skeleton rows. The button leaves with the alert, so the host moves focus to the heading above the table and says in a status line what the read brought. Without script, Try again is a GET form that loads the page with the next read and the heading as its target. A fragment that is there replaces the table's own text for no rows, so `Empty` also says the empty case.

Where the page is prerendered, the alert is inserted again when the page becomes interactive, so a screen reader that read it at load may read it twice. A page rendered without prerendering, as the render modes guide shows, inserts it once.

```razor
<h1 class="fl-page-header__title" id="archive-title" tabindex="-1" @ref="heading">Archived reviews</h1>
<FlTable Label="Archived reviews" Rows="reviews" RowId="@(row => row.Id)" Columns="columns" Busy="loading">
    <Empty>
        @if (failed)
        {
            <div role="alert">
                <FlEmptyState Size="FlSize.Small" Icon="FlIcons.TriangleAlert" Title="The archived reviews could not be loaded" Text="The server did not answer in time.">
                    <Actions><form method="get" action="reviews#archive-title" @onsubmit="RetryAsync">
                        <FlButton Type="FlButtonType.Submit" name="read" value="again" Size="FlSize.Small" Icon="FlIcons.RefreshCw">Try again</FlButton>
                    </form></Actions>
                </FlEmptyState>
            </div>
        } else { <FlEmptyState Size="FlSize.Small" Title="No archived reviews" /> }
    </Empty>
</FlTable>
<p role="status">@(failed || loading ? null : $"{reviews.Length} archived reviews loaded.")</p>
@code {
    private readonly IReadOnlyList<FlColumn<Review>> columns = [new("title", "Title", row => @<text>@row.Title</text>) { RowHeader = true }];
    private ElementReference heading;
    private Review[] reviews = [];
    private bool failed = true, loading;
    private async Task RetryAsync()
    {
        loading = true;
        await heading.FocusAsync();
        await Task.Delay(600);
        (reviews, failed, loading) = ([new("rv-17", "Archive retention review"), new("rv-63", "Field audit")], false, false);
    }
    private sealed record Review(string Id, string Title);
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Rows, RowId, Columns` | `Required` | | Rows in the caller's order, a stable nonblank ID per row, and typed column descriptors with a key, title and cell fragment. |
| `Label` | `string` | | Names both the table and its scroll region. |
| `Sort, SortChanged, SortHref` | `Sort keys, callback, URL function` | | Ordered keys remain in the caller's model. Supply real destinations that apply each proposed order. An interactive caller may apply a proposal without navigating. |
| `SelectionName, RowLabel` | `string?, Func` | | A form-field name enables native row checkboxes; a function names each item. Only checked row IDs are posted. |
| `SelectionLabel` | `Func<TRow, string>?` | | Names each row's checkbox outright, in place of “Select” and the row's label. Either it or `RowLabel` is needed for a selection. |
| `SelectionTitle` | `string?` | | A hidden title for the header of the selection column, in place of the checkbox of the whole page. |
| `SelectedIds, SelectedIdsChanged` | `IDs, callback` | | The full caller-owned selection. The header only changes the IDs on this page. A form reset leaves the selection the host holds. |
| `FlColumn.Key, Title, Cell` | `string, string, RenderFragment<TRow>` | | Set in the constructor. The key is unique in the table and names the column in `Sort`; the title is the header text; the cell draws the value of a row. |
| `FlColumn.Sortable` | `bool` | `false` | The header offers sorting by this column, with a link from `SortHref`. |
| `FlColumn.Numeric` | `bool` | `false` | Align the column and its header to the end. |
| `FlColumn.RowHeader` | `bool` | `false` | The cell is the header of its row for a screen reader. Use it on the column that names the row. |
| `FlColumn.Actions` | `bool` | `false` | A column of the buttons and links of the row. |
| `FlSortKey.Key, Descending` | `string, bool` | | Set in the constructor. One entry of `Sort`: the `Key` of a sortable column, and whether it is ordered from high to low (`false`: low to high). |
| `FlColumn.Choice` | `bool` | | A column whose cells hold the control that chooses the row, a radio or a checkbox of the host: as narrow as the control, with its title hidden, and a row whose control is checked takes the colour of a selected row. Not a row header or a column of actions. |
| `Busy, Empty, Flush` | `bool, fragment, bool` | | Show skeleton rows, set a custom empty message or a failed read, or omit the frame inside a card. `Busy` wins over `Empty`. |
| `AdditionalAttributes` | `Dictionary` | | Other attributes such as an ID go on the table. |

## Keyboard and ARIA

- **Keyboard.** Tab to the region, links, controls and active row. Up and Down move the focused row; Home and End go to the ends. Space on a row activates its checkbox. A control inside a row keeps its own keys.

## Spec

- **Markup.** A regular table with a caption, column headers, optional row headers and a named scroll region. Numeric columns align to the end. The region takes the width of its place, so a parent that takes its width from its content (an `inline-block`, a float, a `<dialog>` with no width, a grid track of `auto`) squeezes the table. The region measures itself, so it is a stacking context, the containing block of a fixed descendant, and the container that an unnamed `@container` query in a cell answers to. What `Empty` holds is as wide as the region and stays in view while the table scrolls sideways; text there goes in an element, since text on its own follows the table.
- **Sort announcements.** Only the primary header carries `aria-sort`. Additional keys have readable rank and direction in the header.
- **Single choice.** A column marked `Choice`, whose cell holds `span.fl-radio` around a native `input.fl-radio__control` with the group's name, the row's ID as its value and a name of its own. The browser keeps one row chosen and posts its ID; the caller keeps the chosen ID, so it holds across a sort.
- **Long values.** No table API: `fl-table__truncate` on the element that holds a value shows one line of at most `--fl-table-truncate-width`, 40 characters, and narrows down to eight characters in a table short of room. The text stays whole in the page; a `title` shows it to a pointer. The element isolates its text and has `dir="auto"`, so the cut is at the value's own end.
- **Wrapped values.** No table API: `fl-table__wrap` on the element that holds a value lets it wrap, between words and inside a word longer than its column, and keeps its column at least `--fl-table-wrap-min-width`, 12 characters, wide. The element is a block, so it works at any depth in the cell.
- **Row activation.** No Enter on the row. The primary destination is an ordinary link in the row header and each other action is its own button, so each keeps its own keys.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A table needs a Label, at least one column, and a stable RowId function.
- A selectable table needs a RowLabel or a SelectionLabel to name each checkbox.
- SortChanged needs a SortHref to keep sorting available without script.
- Each table column needs a unique Key, Title and Cell.
- A Choice column holds the control that chooses its row, so it is neither a RowHeader nor a column of Actions.
- RowId must return a unique nonblank value for each row on the page.
- SortHref must return a destination for each sortable column.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
