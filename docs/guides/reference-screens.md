# Reference screens

The gallery holds three of the four [reference screens](../planning/implementation-plan.md#48-reference-screens) as real routes: the dashboard, the content list and the settings form. They are built from the shipped components and the [CSS-only patterns](css-patterns.md) alone, with sample data, and they run in the three render modes. The entry editor comes with [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93).

| Screen | Route | Page | Design reference |
| --- | --- | --- | --- |
| Dashboard | `dashboard` | `gallery/Gallery.Client/Pages/Dashboard.razor` | [dashboard.html](../../design/system/screens/dashboard.html) |
| Content list | `content-list` | `gallery/Gallery.Client/Pages/ContentList.razor` | [content-list.html](../../design/system/screens/content-list.html) |
| Settings | `settings` | `gallery/Gallery.Client/Pages/SiteSettings.razor` | [settings.html](../../design/system/screens/settings.html); see [Staged settings reference](settings-reference.md) |

Run the gallery and put a render mode in front of a route: `/static/dashboard`, `/server/content-list`, `/wasm/settings`.

## What the screens share

- **The frame** is `gallery/Gallery.Client/Screens/ScreenShell.razor`: one `FlAppShell` with an `FlNavigation`, an `FlBreadcrumb` and a native search form. A screen brings its own header and main region, so its line in `GalleryPages.cs` is marked `Bare` and the gallery draws no frame of its own around it. The switches of the gallery (render mode, theme, density, direction) are in the About section at the end of each screen.
- **The sample data** is `gallery/Gallery.Client/Screens/SampleContent.cs`: 128 articles of one site, the same on every run and in every mode. The first ten are the rows of the design reference. The dashboard counts its figures from this sample, and each figure links to the list that shows the same articles.
- **The address holds the state.** `gallery/Gallery.Client/Screens/ScreenUrl.cs` writes each address from the one in view. A link, a native form and an interactive handler therefore ask for the same result, and the theme, the density, the direction and the rail stay in the query from screen to screen.

## Sample inputs of the content list

| Query | Values | Effect |
| --- | --- | --- |
| `view` | `drafts`, `scheduled`, `translation` | The saved view. Without it, all articles. A view starts without filters. |
| `q` | text | The title or the slug contains it. The search of the header sends the same key. |
| `status` | `published`, `modified`, `draft`, `unpublished` | The state of the English entry. |
| `author` | `ada`, `elena`, `jonas`, `priya`, `agent` | The author. |
| `category` | `engineering`, `guide`, `news`, `video` | The category. |
| `sort` | `key:asc` or `key:desc`, separated by commas; keys `title`, `author`, `category`, `updated` | The ordered sort keys. Without it, `updated:desc`. Empty, the order of the store. |
| `page`, `size` | a number; 10, 25, 50 or 100 | The page and its size. A page past the end shows the last one. |
| `delay` | milliseconds, at most 5000 | The time the sample store takes to answer, so that the loading state can be seen. It counts only where the page is interactive: a static page is drawn when its rows are ready. |
| `rail` | `1` | The sidebar as a rail, on every screen. |

Try these:

1. `/static/content-list?view=translation&sort=title:asc` shows the 18 articles that lack a translation, by title. A click on a sort header loads the ordered list; where the page is interactive, Shift adds a second key.
2. Choose a status and an author and activate **Apply filters**. With a search that matches nothing the table shows its empty state, whose **Reset filters** takes the filters out and keeps the view, the order and the size of a page.
3. Check two rows. The bar of the checked articles appears; **Publish** changes them and the alert above the card names them. **Delete…** opens a native disclosure that asks first.
4. `/server/content-list?delay=1500` shows the loading rows before the articles, and again on each page.

An action changes the copy of the sample that the page holds, until the page is loaded again. On a static page the answer to a submission is drawn from that one request, with nothing checked.

## How the table is used

The list follows [decision 0005](../decisions/0005-table-scope.md), and decides nothing about the component:

- The page owns the sort keys and reads them from the address. `SortHref` gives each header a real destination; `SortChanged` goes to the same address without a new document.
- The page owns the selection. Here it is the checked rows of the page in view: a row that leaves the page, through another page, order, filter or view, leaves the selection, and a row that only moves within the page in a sort stays selected. The header checkbox selects the visible page.
- In a page that is not interactive the checkboxes are native fields of a form, and the pressed button says which action is asked for.
- Enter in a checkbox presses the first enabled submit button of its form, which would be **Publish**. The form of the list therefore starts with a hidden button that submits nowhere.
- **Reset filters** takes its own link away. Where the page is not interactive it loads a new document; where it is, focus goes to the heading of the page.
- Pagination is `FlPagination` with links. Its size is a native select of the filter form, or a request in place where the page is interactive.

## Remaining fallbacks and their owners

Each row is something the design reference has and these screens replace or leave out until the named issue delivers it.

| Screen | In the gallery now | Replaced by | Owner |
| --- | --- | --- | --- |
| Frame | The site as text in the switcher slot. | The site switcher menu. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Frame | No content locale button and no notifications button. | The locale menu; the notifications button with its tooltip. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Frame | The user as an avatar and text. | The user menu. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Frame | A native search form that opens the content list with `q`. It shows no shortcut, since none works. | Search across content, media and settings, and the command palette with its shortcut. | [#96](https://github.com/fluentcms/FluentCMS.Components/issues/96) |
| Dashboard | **Site settings** and **All articles** links in the page header. | **Open site**, and the **New entry** split button with its menu of content types. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Dashboard | An entry opens the content list filtered to it. | The entry editor. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | Native selects for status, author and category in a form with **Apply filters**. | The filter menus, **Add filter** and the Locales menu. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | The saved views are tabs that are pages; there is no **Save view**. | The **Save view** action. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | **Publish** and **Unpublish** as buttons of the bar; no **Schedule** and no "Select all that match". | The remaining bulk actions, which need a dialog or a host query. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | **Delete…** asks in a native `<details>` before its submit button. | The confirmation dialog. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | One visible action in a row, which publishes or unpublishes it. | The menu of a row and the side panel of an article. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | A title is text; no **New article** and no page menu (import, export, schema). | The entry editor and the menu of the page. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | Every column shows, in one order. The density of the rows follows the density switch of the gallery. | The Columns menu, which chooses the columns that show. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Content list | The same. | Putting the columns in another order, with the sortable list. | [#96](https://github.com/fluentcms/FluentCMS.Components/issues/96) |
| Settings | See [Staged settings reference](settings-reference.md#what-is-staged-and-who-replaces-it). | Searchable choices, the dialog, the toast and the logo upload. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93), [#95](https://github.com/fluentcms/FluentCMS.Components/issues/95) |

## Screen-only CSS

The screens need layout rules that the library does not have. They are in `gallery/Gallery.Client/wwwroot/gallery.css`, never in the library, and each follows a rule of [screens.css](../../design/system/screens/screens.css). The owner is the item of [#27](https://github.com/fluentcms/FluentCMS.Components/issues/27) that would make the rule unnecessary.

| Gallery rule | Reference rule | Owner |
| --- | --- | --- |
| `gallery-screen-page`, `gallery-screen-form` | `screen-page`, `screen-form` | #27: a page container in the main region of the shell, with two measures. |
| `gallery-screen-band`, `--sticky`, `--tabs` | `screen-band` and its modifiers | #27: a bar of the shell between the header and the main region, or a sticky form of the page header. |
| `gallery-screen-columns` | `screen-columns` | #27: a main and side column layout in `base.css`. |
| `gallery-screen-identity`, `gallery-screen-site`, `gallery-screen-user` | `screen-identity` | #27: a text part on the avatar. The two wrappers go with the menus of #93. |
| `gallery-screen-wide` | `screen-wide`, `screen-narrow` | #27: a header whose search, locale button and user button fold by themselves. |
| `gallery-screen-chart--pending`, `--warning` | `screen-chart--pending`, `--warning` | #27: tones for the chart of a stat tile. [Decided](css-patterns.md#open-design-points): they stay host CSS. |
| `gallery-screen-facts` | `screen-facts` | #27: an inline modifier of the description list. [Decided](css-patterns.md#open-design-points): it stays a Dashboard exception. |
| `gallery-screen-badge-missing` | `screen-badge-missing` | #27: an outline variant of the badge. |
| `gallery-settings-short`, `gallery-settings-tall` | `screen-short`, `screen-tall` | #27: a width modifier of the input; label and help together in a horizontal field. |
| `gallery-list-filter` | none | #93: a filter menu is as wide as its button. A native select fills its row. |
| `gallery-list-selection`, `gallery-list-confirm` | the script of the reference | The host. The bar shows through `:has(:checked)` with no script; the disclosure goes with the dialog of #93. |
| `gallery-screen-about` | none | The gallery: its notes under a screen. |

Not copied: `screen-search`, since the two-level trails of these screens fit at 1280 px beside the search; `screen-tabs-action`, since there is no Save view; and the rules of the entry editor.

## Comparison with the design reference

Measured on the actual pages over HTTP, in CSS pixels, at 1280 and at 320 wide. The frames differ as the table of fallbacks says; what follows is the layout.

| Screen | Same as the reference | Differs |
| --- | --- | --- |
| Every screen | The frame, as the table of fallbacks says. | The arrow of an icon button and the icon of the rail toggle do not turn in right to left: `FlButton` has no directional icon, where the reference marks them `fl-icon--directional`. |
| Dashboard, 1280 | Sidebar 256, main region 1024, page 961, heading, four tiles of 228 by 123, columns of 630 and 315, the width of every card, timeline rows of 60, the height of five of the seven cards. | Shell header 56 against 57. Continue editing is 249 high against 219: `FlTable` shows its header row (36), where the reference hides it, and its body rows are 53 to 56 against 56 to 57. Recent activity is 415 against 427, with one badge fewer. |
| Dashboard, 320 | Page and cards 288, tiles stacked at 288 by 123, timeline rows of 98; neither the page nor the main region scrolls sideways. | The same two cards. |
| Content list, 1280 | Page and card 961, tabs 959 by 44, toolbar 959 by 57, footer 53, pagination 602 by 28. | Table header 36 against 37. Rows 49 to 51 against 57: a title is text here and a link there, and a row has one action in place of two. |
| Content list, 320 | Tabs 287 by 44, footer 137, pagination 255 by 64; neither the page nor the main region scrolls sideways. | Toolbar 217 against 177: three native selects take a line each, where the menu buttons share lines. |
| Settings, 1280 | Header band 1009 by 76, tabs band 44 high under it, page 800 at 360, first field 767 by 73. | As the [settings reference](settings-reference.md#relevant-reference-workarounds) lists. |
| Settings, 320 | Tabs band 320 by 44, page 288. | Header band 116 against 134: one line under the title, where the reference wraps three facts. |

## Automated checks

```powershell
dotnet test --project tests/FluentCMS.Components.Browser --filter-class 'FluentCMS.Components.Browser.Screens.*'
dotnet test --project tests/FluentCMS.Components.Browser --filter-class 'FluentCMS.Components.Browser.Forms.SiteSettings*'
```

Run with `FLUENTCMS_MODES` unset to cover the three render modes. The tests open the actual routes and check the data, the pagination, the order, the filters, the empty state and its reset, the sample actions, the loading state, a run with JavaScript off, axe in light, dark and right to left, the 24 pixel targets and the reflow at 320 pixels in both densities and in forced colours, and that a window 400 pixels high never hides the element that has focus.
