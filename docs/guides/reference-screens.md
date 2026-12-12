# Reference screens

The gallery holds the four [reference screens](../planning/implementation-plan.md#48-reference-screens) as real routes: the dashboard, the content list, the entry editor and the settings form. They are built from the shipped components and the [CSS-only patterns](css-patterns.md) alone, with sample data, and they run in the three render modes. [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) added the entry editor and replaced the native stand-ins of the other three with the overlays, the combobox and the toasts of milestone C3.

| Screen | Route | Page | Design reference |
| --- | --- | --- | --- |
| Dashboard | `dashboard` | `gallery/Gallery.Client/Pages/Dashboard.razor` | [dashboard.html](../../design/system/screens/dashboard.html) |
| Content list | `content-list` | `gallery/Gallery.Client/Pages/ContentList.razor` | [content-list.html](../../design/system/screens/content-list.html) |
| Entry editor | `content-list/entry` | `gallery/Gallery.Client/Pages/EntryEditor.razor` | [entry-editor.html](../../design/system/screens/entry-editor.html) |
| Settings | `settings` | `gallery/Gallery.Client/Pages/SiteSettings.razor` | [settings.html](../../design/system/screens/settings.html); see [Settings reference](settings-reference.md) |

Run the gallery and put a render mode in front of a route: `/static/dashboard`, `/server/content-list`, `/wasm/content-list/entry`, `/wasm/settings`.

## What the screens share

- **The frame** is `gallery/Gallery.Client/Screens/ScreenShell.razor`: one `FlAppShell` with an `FlNavigation`, an `FlBreadcrumb`, a native search form and the one `FlCommandPalette` of every screen. A screen brings its own header and main region, so its line in `GalleryPages.cs` is marked `Bare` and the gallery draws no frame of its own around it. The switches of the gallery (render mode, theme, density, direction) are in the About section at the end of each screen.
- **The menus of the frame** are `FlMenu` with items that are links: the site switcher, the content locale and the user menu. The notifications are an `FlPopover` whose button has an `FlTooltip`. Below 80rem the search leaves the header and a button opens it in a popover. None of them needs code in the browser.
- **The search** of the header is a form that sends its text to the sample page of results, the route `search` (`gallery/Gallery.Client/Pages/SearchResults.razor`), with no script. That page matches the titles of the articles and the names of the screens and of the gallery pages, and every result is a link: an article opens in the entry editor. It is a sample, not a search service: a host brings its own search and its own rules of who may see what.
- **The command palette** opens on every screen with Ctrl+K, or Cmd+K on a Mac, which the search field names in `aria-keyshortcuts` and shows beside its text as Ctrl K. Where the page is interactive it lists the screens, the commands of the frame and of the screen in view, and the articles a typed text finds; a result is a link, or a command that the screen hears through the `Commands` and `OnCommand` parameters of the frame. Where the page is not interactive the same dialog holds a search form that goes to the page of results. [Decision record 0010](../decisions/0010-command-palette-and-sortable-list.md) has the rules.
- **The toasts** have one `FlToastRegion`, in the frame. A screen raises a toast through `IFlToastService`.
- **The sample data** is `gallery/Gallery.Client/Screens/SampleContent.cs`: 128 articles of one site, the same on every run and in every mode. The first ten are the rows of the design reference. `SampleEntry.cs` beside it holds what the editor adds to an article: the texts of an entry in each locale, its versions, the authors, the tags and the content types. The dashboard counts its figures from this sample, and each figure links to the list that shows the same articles.
- **The address holds the state.** `gallery/Gallery.Client/Screens/ScreenUrl.cs` writes each address from the one in view. A link, an item of a menu, a native form and an interactive handler therefore ask for the same result, and the theme, the density, the direction, the rail and the content locale stay in the query from screen to screen.
- **An action is a submit button of a form, with a name.** Where the page is not interactive the browser posts the form, and the answer is a new document with an `FlAlert` that says what happened. Where it is, the handler of the same button runs, and the answer is a toast; an action that can be taken back offers **Undo** in it. Only the last action can be taken back: its toast leaves when the next action answers. Nothing is stored: an action changes the copy of the sample that the page holds, until the page is loaded again, and a posted page answers from that one request.

## Sample inputs of the content list

| Query | Values | Effect |
| --- | --- | --- |
| `view` | `drafts`, `scheduled`, `translation` | The saved view. Without it, all articles. A view starts without filters. |
| `q` | text | The title or the slug contains it. |
| `status` | `published`, `modified`, `draft`, `unpublished` | The state of the English entry. |
| `author` | `ada`, `elena`, `jonas`, `priya`, `agent`; several, separated by commas | One of the authors. |
| `category` | `engineering`, `guide`, `news`, `video`; several, separated by commas | One of the categories. |
| `more` | `scheduled`, `mcp`; both, separated by a comma | The filters of the Add filter menu: an article that has a schedule, and one that an agent wrote. |
| `locales` | `en`, `fr`, `de` | The one locale the Status column shows. Without it, all three. |
| `hide` | `status`, `author`, `category`, `updated`; several, separated by commas | The columns that do not show. |
| `cols` | `title`, `status`, `author`, `category`, `updated`, separated by commas | The order of the columns. A column it leaves out keeps its place after the ones it names. Without it, the order of the sample. |
| `sort` | `key:asc` or `key:desc`, separated by commas; keys `title`, `author`, `category`, `updated` | The ordered sort keys. Without it, `updated:desc`. Empty, the order of the store. |
| `page`, `size` | a number; 10, 25, 50 or 100 | The page and its size. A page past the end shows the last one. |
| `delay` | milliseconds, at most 5000 | The time the sample store takes, so that the loading state and the progress of an action can be seen. It counts only where the page is interactive. |
| `rail` | `1` | The sidebar as a rail, on every screen. |
| `locale` | `fr`, `de` | The content locale of the frame, on every screen. Without it, English. |

Try these:

1. `/static/content-list?view=translation&sort=title:asc` shows the 18 articles that lack a translation, by title. A click on a sort header loads the ordered list; where the page is interactive, Shift adds a second key.
2. Open **Status** with Enter, go to **Draft** with the arrow keys and press Enter: the list shows the 11 drafts. Open **Author** and choose two authors. Where the page is interactive the menu stays open while the list follows; where it is not, each choice is a link to the list it asks for. **Reset filters** takes the filters out and keeps the view, the order and the size of a page.
3. Check two rows. The bar of the checked articles appears. **Publish** changes them and a toast names them, with **Undo**. **Schedule** opens a dialog with a time; **Delete** opens an alert dialog that starts on **Cancel**.
4. The panel button of a row opens a drawer with the article. **Unpublish EN** in it raises a toast inside the drawer, whose **Undo** can be reached with Tab and pressed while the page behind the drawer is inert.
5. `/server/content-list?status=modified&delay=600`: check every row of the page, choose **Select all 12 that match** and **Publish**. The bar shows the progress of the action.
6. **More actions** in the page header saves the list the filters show as a CSV file, and shows the fields of the type in a dialog.
7. **Columns**, then **Order of the columns…**, opens the order in a dialog. Move a column with its two buttons, or lift it by its handle with Space and move it with the arrow keys: the table behind the dialog follows, and the address takes `cols`, so the order is there after a reload. Hiding a column in the same menu is another choice and takes `hide`. With JavaScript disabled a move is a submit button, and the page that comes back has the table in the new order.
8. Press Ctrl+K on any screen and type a word of a title, such as `webh`: Enter opens the first article in the editor, and the last result leads to the page of results.

## Sample inputs of the entry editor

| Query | Values | Effect |
| --- | --- | --- |
| `id` | the slug of an article of the sample | The entry. Without it, the entry of the design reference, `whats-new-spring-release`. An unknown one shows an empty state. |
| `new` | `article`, `author`, `page`, `event`, `tag` | An entry that does not exist yet, of that content type. Only articles are in the sample; another type is the same form. |
| `locale` | `fr`, `de` | The locale of the entry, which is also the content locale of the frame. The tabs of the editor change it. |

Try these:

1. `/wasm/content-list/entry`: change the title and choose **Save draft**. The toast says version 15, the page header says who saved, and Version history has a new line. **Publish** makes the entry live; the toast offers **Undo**.
2. The arrow beside **Publish** opens the rest of the publishing actions. **Schedule** in Status and schedule opens a popover: Cancel changes nothing, **Schedule** sets the time, and both give focus back to the button.
3. **More entry actions**, then **Move to trash**, asks in an alert dialog. Confirming shows the article as in the trash, with **Restore the article**.
4. Empty the title and save: the alert names the field and leads to it, and the other edits stay.
5. `/static/content-list/entry` with JavaScript disabled: every action above is a form submission or a link, the popover and the dialog open from their buttons, and the answer to an action is an alert in the page.
6. At 320 pixels wide the band of the page header scrolls away with the page. **Save draft** is then in a bar that stays at the foot of the window.
7. In **Sections**, move a block with its two buttons, or drag it by its handle. The line under the list says the order the draft holds, and the page header says **Unsaved changes**. **Save draft** keeps the order. Where the page is interactive, **Discard changes** puts the saved order back, and a block that was open stays open when it moves. With JavaScript disabled a move sends the form, and the page that comes back has the new order and what was typed; **Discard changes** is then a reset of the form to that page, so the entry is opened again to start from the saved order.
8. Press Ctrl+K and type `save`: **Save draft** runs from the palette, with the same answer as the button.

Enter in a field presses the first submit button of the form, which is **Save draft**. That holds for the two fields of the schedule popover as well, since they are fields of the same form so that a native submission carries them with the edits: the schedule is set by its button.

A link of **Groups of fields** moves focus to its card, and the band of the header stays clear of it. Where the page is interactive the page moves focus itself, since the router only scrolls to a fragment.

The body is a plain text area on purpose: a rich text editor is [out of the scope](../planning/implementation-plan.md#not-in-scope) of the library, and this is what a host has without one. The blocks are an `FlSortableList` whose items each hold a disclosure. Their order is a value of the draft, sent with the form in a hidden field, so it is saved and discarded with the other edits and each locale has its own.

## How the table is used

The list follows [decision 0005](../decisions/0005-table-scope.md), and decides nothing about the component:

- The page owns the sort keys and reads them from the address. `SortHref` gives each header a real destination; `SortChanged` goes to the same address without a new document.
- The page owns the selection. Here it is the checked rows of the page in view: a row that leaves the page, through another page, order, filter or view, leaves the selection, and a row that only moves within the page in a sort stays selected. The header checkbox selects the visible page. **Select all that match** makes the next action of the bar run on every article the filters show; it needs a page that holds its selection, so it shows where the page is interactive.
- In a page that is not interactive the checkboxes are native fields of a form, and the pressed button says which action is asked for. The two dialogs of the bar are inside that form, so their fields and their buttons are posted with the checked rows.
- Enter in a checkbox presses the first enabled submit button of its form, which would be **Publish**. The form of the list therefore starts with a hidden button that submits nowhere.
- A column that the Columns menu hides is left out of the list of columns the page gives the table.
- **Reset filters** takes its own link away. Where the page is not interactive it loads a new document; where it is, focus goes to the heading of the page.
- Pagination is `FlPagination` with links. Its size is a native select of the search form, or a request in place where the page is interactive.

## Overlays on the screens and where focus goes

Every opener is a native invoker, so the browser and the [overlay contract](../decisions/0006-overlay-contract.md) name it, and the screens add no focus code for an overlay.

| Screen | Overlay | Opener | After it closes |
| --- | --- | --- | --- |
| Frame | Site, content locale and user menus | Their buttons | Focus is on the button, or the link of the item is followed. |
| Frame | Notifications popover | The bell button, which has a tooltip | Focus is on the button. |
| Dashboard | Menu of the **New entry** split button | Its arrow | Focus is on the arrow, or the editor opens. |
| Content list | Filter, Locales, Columns and page menus | Their buttons | Focus is on the button. A menu of several choices stays open where the page is interactive. |
| Content list | Schema dialog | An item of the page menu | Focus is on the button of the page menu, since the item is hidden again. |
| Content list | Schedule dialog | **Schedule** of the bar | Focus is on **Schedule**, after Cancel and after saving. |
| Content list | Delete alert dialog | **Delete** of the bar, or **Delete…** in the menu of a row | After Cancel or Escape, focus is on the opener, or on the button of the row's menu. After the deletion the bar has left with the selection, and focus is on the main region. |
| Content list | Menu of a row, side panel of a row | The two buttons of the row | Focus is on the button of that row. |
| Entry editor | Publishing menu, entry menu | The arrow of the split button, the More button | Focus is on the button. |
| Entry editor | Schedule popover | **Schedule** or **Change the schedule**, one button | Focus is on that button, after Cancel and after saving. |
| Entry editor | Trash alert dialog | An item of the entry menu | After Cancel or Escape, focus is on the More button. After the move the form has left, and focus is on the main region. |
| Settings | Delete alert dialog | **Delete the site…** | After Cancel or Escape, focus is on the button. After the deletion the form has left, and focus is on the main region. |

## Replaced in the gallery

Each row was a fallback of the screens of C1 and C2. It is listed here because the replacement was used in the gallery in the three render modes, by the tests under [Automated checks](#automated-checks).

| Screen | Was | Is now |
| --- | --- | --- |
| Frame | The site as text in the switcher slot. | The site switcher: a button and an `FlMenu` of radio items. The sample holds one site, so the other two are disabled. |
| Frame | No content locale button and no notifications button. | The content locale menu, whose choice the address keeps on every screen; the notifications button with its tooltip and a popover of two links. |
| Frame | The user as an avatar and text. | The user menu: Preferences opens the settings, and Sign out leaves the sample for the gallery. |
| Dashboard | **Site settings** and **All articles** links in the page header. | **All articles**, and the **New entry** split button with its menu of content types. |
| Dashboard | An entry opens the content list filtered to it. | An entry opens in the entry editor. |
| Content list | Native selects for status, author and category in a form with **Apply filters**. | The Status, Author and Category menus, **Add filter** and the Locales menu. The search field keeps its form, with a **Search** button. |
| Content list | **Publish** and **Unpublish** as buttons of the bar; no **Schedule** and no "Select all that match". | **Schedule** with its dialog, **Select all that match**, the progress of a slow action, and a toast with **Undo**. |
| Content list | **Delete…** asks in a native `<details>` before its submit button. | An alert dialog that starts on **Cancel**; only its own button deletes. |
| Content list | One visible action in a row, which publishes or unpublishes it. | The menu of a row, and the side panel of an article in an `FlDrawer`. |
| Content list | A title is text; no **New article** and no page menu. | A title opens the entry editor; **New article**; the page menu with Export as CSV and the schema of the type. |
| Content list | Every column shows. | The Columns menu chooses the columns that show. |
| Entry editor | Not in the gallery. | The route `content-list/entry`. |
| Frame | A native search form that opened the content list with `q`, and showed no shortcut. | A search form that goes to the page of results, and the command palette on Ctrl+K on every screen, with the commands of the frame and of the screen ([#96](https://github.com/fluentcms/FluentCMS.Components/issues/96)). Where the page is not interactive the palette is a search form to the same page. |
| Content list | The columns had one order. | **Order of the columns…** in the Columns menu: an `FlSortableList` in a dialog. The address keeps the order as `cols`, beside `hide` for the columns that do not show ([#96](https://github.com/fluentcms/FluentCMS.Components/issues/96)). |
| Entry editor | The blocks were a list in a fixed order, with no handle. | An `FlSortableList` whose items hold a disclosure each. The order is a value of the draft ([#96](https://github.com/fluentcms/FluentCMS.Components/issues/96)). |
| Settings | Select and checkbox choices, a harmless delete preview, alerts in the page. | Two `FlCombobox`, an alert dialog with a typed name, and toasts. See [Settings reference](settings-reference.md#what-was-staged-and-what-replaced-it). |
| Settings | A labelled native logo chooser with no name; nothing was sent. | `FlFileDropZone` for one file, in the form. Where the page is interactive, Save reads a new logo from the browser. Where it is not, the zone is a plain file input and the form posts the file as `multipart/form-data`; the host checks it again and answers with its name and length. Nothing is stored. |

## The parity register

[#97](https://github.com/fluentcms/FluentCMS.Components/issues/97) closed this register. Every part that the screens of C1 and C2 staged in place of a component that did not exist yet is under [Replaced in the gallery](#replaced-in-the-gallery), and none is left. What still differs from the design references is listed here by its kind. None of it is a component that the library still owes these screens.

| Kind | What differs | Why it is not a stand-in | Owner |
| --- | --- | --- | --- |
| A native fallback, on purpose | Where nothing runs in the browser, a combobox is a select or a group of checkboxes, the file drop zone is a plain file input, the command palette holds a search form, a checked item of a menu is a link, a sort header and a page of the pagination are links, and the answer to an action is an alert in the page that comes back. | It is the declared level of each component ([record 0001](../decisions/0001-render-mode-contract.md)): its static rendering is part of what ships, and the baselines hold it for each screen. | None. |
| Native validation | The button of the delete dialog of the settings is enabled before the name is typed. The browser, through `pattern`, and the host refuse a name that does not match. The reference disables the button with a page script. | The dialog and its form are the shipped components, and the check works with no script. [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171) kept native validation as the pattern (rule 3 of the plan): a button that waits for each keystroke needs an interactive mode, or a page script that a host would write. | None. |
| The scope of the library | The body of an entry is a plain text area, with no toolbar and no AI assist. | A rich text engine is [not in scope](../planning/implementation-plan.md#not-in-scope). This is what a host has without one. | The host. |
| A control of another shape | Each block of the editor ends in the two move buttons of `FlSortableList`, where the reference has a menu with Move up and Move down. The drop zone of the logo says "Sent" and names its list Files. | They are the controls and the words of the components themselves ([record 0010](../decisions/0010-command-palette-and-sortable-list.md), [Settings reference](settings-reference.md)). | None. |
| The height of a control | Buttons and inputs are 32 pixels high, where the mockup the reference screens came from has inputs of 36. | The maintainer kept 32 pixels for buttons and inputs alike on 1 December 2026, the point #171 left to them; the token `--fl-control-height-m` is not changed. No reference screen draws an input of 36 pixels: the title of the entry editor is the large size, 40 pixels, in the reference and in the gallery alike. | None. |
| Parts the components do not draw | The parts named in the last paragraph of this section. | [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171) declined them under rule 7 of the plan: each is drawn by one screen alone. | None, until a second screen needs one. |
| Layout rules of a host | The rules under [Screen-only CSS](#screen-only-css). | They are in the stylesheet of the gallery, never in the library. | The issue that the table names for each, or the host. |
| Nothing behind it in the sample | The list that follows. | The sample has one site, no store and no public site. | None. |
| Measured differences | The heights and widths under [Comparison with the design reference](#comparison-with-the-design-reference). | Each follows from one of the rows above, and the table says which. | None. |

The five screen routes, which are the four screens and the page of search results, have reviewed [visual baselines](visual-baselines.md): the window as it opens and the page in full, in interactive server mode in three appearances and in static rendering in light. A baseline holds a screen against its own earlier picture. It does not compare a screen with its design reference: that comparison is the measurement below and this register.

Still open, with the owner of each:

| What | State | Owner |
| --- | --- | --- |
| Real Safari on macOS and iOS | Not run. `1.0.0` was published without it, by the maintainer's decision of 12 December 2026. | [#142](https://github.com/fluentcms/FluentCMS.Components/issues/142) |
| Screen readers | Not heard. `1.0.0` was published without it, by the maintainer's decision of 12 December 2026. | [#99](https://github.com/fluentcms/FluentCMS.Components/issues/99) |
| The open design points and the layout rules of a host, above | Done. The layout rules of the page were [replaced by the library](#replaced-by-the-library) in [#170](https://github.com/fluentcms/FluentCMS.Components/issues/170), and the parts in [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171), which built some and declined the rest. | None. |
| Forced colours and reduced motion as a real system setting | Not checked: the tests and the baselines emulate both. | [#99](https://github.com/fluentcms/FluentCMS.Components/issues/99), with the manual pass |
| Pictures in Firefox and WebKit | None: the baselines are those of Chromium. The behaviour tests run in both every night. | The nightly workflow |

Left out because the sample has nothing behind them, with no owner:

- **Open site** on the dashboard: there is no public site.
- **Save view** and **Import entries** on the content list: they need a store.
- The other two sites of the switcher, and the profile, API keys and keyboard shortcuts of the user menu.
- **Preview**, **Duplicate**, **Copy from locale**, **Compare locales** and **Replace** (the picture) in the entry editor, the lock of the slug, the copy button of the ID and the dynamic Video URL field.
- The menu of a block with **Duplicate** and **Remove the block**, and **Add a block**: the sample has three fixed blocks. Moving a block, which the reference also has in that menu, is the two buttons of its item.
- A search of media and of the fields of the settings: the page of results searches the titles of the articles and the names of the screens and of the gallery pages.
- **Import entries** is listed in the command palette as a result that cannot run and says why.
- The toolbar of the body and **AI assist**: a rich text editor is not part of the library.
- The row density control of the list: the density of the rows follows the density switch of the gallery.
- The tabs Domains, Email, Search engines and Backups of the settings.

Parts of the reference that the components do not draw, each declined by [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171) because one screen alone draws it ([the plan](../planning/implementation-plan.md#declined-until-a-second-screen-needs-them)): a note and a neutral dot in a tab (the locale tabs say "(draft)" in their text instead), a way to hide the header row of a table, the truncation of a long title in a table, an outline badge (a locale with no translation is an Info badge), and a note in the summary of a disclosure (the summary of a block is its name). Built in #231: an icon in the label of a field with a hidden text, and an item of the sortable list that holds a disclosure, whose handle and buttons stay on the row of its summary, as the blocks of the editor do. Built in #171: a trailing badge in an item of a menu, a directional icon in a button, a text part beside the avatar, a level of the breadcrumb that is not a link, actions at the end of a row of tabs, a short width of the input, and the help of a horizontal field beside a tall control.

## Outstanding manual gates

Both gates were postponed on 30 November 2026 to milestone C6 ([plan, section 7](../planning/implementation-plan.md#7-testing)). C3 and C4 do not wait for them. On 12 December 2026 the maintainer chose to publish `1.0.0` before either was run; both stay open, and no release claims their result.

- **Real Safari.** [Record 0003](../decisions/0003-script-policy.md) and [record 0006](../decisions/0006-overlay-contract.md) owe a pass in real Safari on macOS and on iOS. No Apple hardware was available, so it was **not run**. [#142](https://github.com/fluentcms/FluentCMS.Components/issues/142) lists every case: pointer focus return, the tooltip under touch, the pickers, the on-screen keyboard and placement, overscroll, the handle of a text area, the cases the tooltip and popover work deferred, and the manual cases of records 0006 to 0008. The engineering work of C3 is complete; the gate is open. A run in the WebKit build that Playwright installs on Windows or Linux is not a Safari result.
- **Screen readers.** What NVDA and VoiceOver say on these screens was not heard. The pass is [#99](https://github.com/fluentcms/FluentCMS.Components/issues/99).

## Screen-only CSS

The screens need layout rules that the library does not have. They are in `gallery/Gallery.Client/wwwroot/gallery.css`, never in the library, and each follows a rule of [screens.css](../../design/system/screens/screens.css). The owner is the issue that would make the rule unnecessary.

| Gallery rule | Reference rule | Owner |
| --- | --- | --- |
| `gallery-screen-chart--pending`, `--warning` | `screen-chart--pending`, `--warning` | Tones for the chart of a stat tile. [Decided](css-patterns.md#open-design-points): they stay host CSS. |
| `gallery-screen-facts` | `screen-facts` | An inline modifier of the description list. [Decided](css-patterns.md#open-design-points): it stays a Dashboard exception. |
| `gallery-editor-media`, `gallery-editor-preview` | `screen-media`, `screen-preview` | None: a media thumbnail and a search preview belong to a host. |
| `gallery-editor-count`, `gallery-editor-empty` | none | The gallery: the count in the link to a group of fields, and the text of an empty version history. |
| `gallery-list-selection`, `gallery-list-progress` | the script of the reference | The host. The bar shows through `:has(:checked)` with no script; the progress is this sample's. |
| `gallery-settings-note` | none | None for now: the danger tone of a card is declined until a second screen needs it ([the plan](../planning/implementation-plan.md#declined-until-a-second-screen-needs-them)). |
| `gallery-screen-about` | none | The gallery: its notes under a screen. |

Not copied: `screen-editor`, the frame of the rich text editor. `screen-crumb-current` was removed from the reference in [#173](https://github.com/fluentcms/FluentCMS.Components/issues/173): the breadcrumb lets its current page give way first by itself.

### Replaced by the library

[#170](https://github.com/fluentcms/FluentCMS.Components/issues/170) replaced the layout rules of the page with parts of the shell and a layout class, in the gallery and in the design references alike. The screens put them on their own markup, and neither stylesheet has a rule for them any more.

| Was, in the gallery and in `screens.css` | Is now |
| --- | --- |
| `gallery-screen-page`, `gallery-screen-form`; `screen-page`, `screen-form` | `fl-app-shell__page`, with `--form` for the 50rem measure of a form. The bands of the region take the measure of the page. |
| `gallery-screen-band` and its modifiers; `screen-band` and its modifiers | `fl-app-shell__band`, on a `div` around the page header or on `FlTabs`, and `--sticky`, which keeps the band at the top from 48rem. |
| `gallery-screen-bar`, `gallery-screen-from-m` | `fl-app-shell__bar` at the end of the main region, drawn below 48rem, and `fl-app-shell__repeated` on the Save of the band, which leaves the band where the bar shows. The design reference of the entry editor draws the bar too. |
| `gallery-screen-columns`; `screen-columns` | `fl-columns`, with `__main` and `__side`, in `base.css` beside the stack and the cluster. |
| `gallery-screen-wide`, `gallery-screen-narrow`; `screen-wide`, `screen-narrow` | `fl-app-shell__detail` on the parts of the header controls that leave below 80rem, and `fl-app-shell__search` on the button that opens the search there. The search leaves the header by itself where that button is. |
| `gallery-screen-identity`; `screen-identity` | `fl-avatar__text` beside the avatar of the site switcher, of the user button and of the Agents and AI card ([#171](https://github.com/fluentcms/FluentCMS.Components/issues/171)). |
| `gallery-settings-short`, `screen-short` | `fl-input--short` on the box of the input ([#171](https://github.com/fluentcms/FluentCMS.Components/issues/171)). |
| `gallery-settings-tall`, `screen-tall`, `--start` | Nothing: a horizontal field keeps the help beside its label whatever the height of the control, and a drop zone starts level with its label ([#171](https://github.com/fluentcms/FluentCMS.Components/issues/171)). |
| `screen-tabs-action` | `FlTabs.Actions`, rendered in `fl-tabs__actions` beside the list ([#171](https://github.com/fluentcms/FluentCMS.Components/issues/171)). |
| `gallery-screen-badge-missing`, `screen-badge-missing`; `gallery-editor-blocks`, `gallery-editor-note`, `screen-blocks`, `screen-blocks__note`; `screen-tab-note`, `screen-tab-dot--neutral` | Nothing: declined in [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171). A missing translation is an Info badge, a block is a plain item of the sortable list, and the locale tabs say their state in text. |
| `screen-search` | Nothing. A smaller basis for the search left the trail less room, not more: at 1280 pixels the current page of the editor kept 24 pixels with it and keeps 66 without it. |

## Comparison with the design reference

Measured on the actual pages over HTTP, in CSS pixels, at 1280 and at 320 wide, in Chrome. The parts that are left out are listed above; what follows is the layout.

| Screen | Same as the reference | Differs |
| --- | --- | --- |
| Every screen | Sidebar 256, shell header 1024 by 57, main region 1009; at 320 a header of 320 by 57 with the search behind a button. The arrow of an icon button and the icon of the rail toggle turn in right to left (`DirectionalIcon` of `FlButton`). | The trail of the list and of the editor has no Content level, where the reference draws Content as text, a level with no page of its own. |
| Dashboard, 1280 | Page header 961 by 51, four tiles of 228 by 123, columns of 630 and 315, the width of every card, the height of five of the seven cards. | Continue editing is 249 high against 219: `FlTable` shows its header row, where the reference hides it. Recent activity is 415 against 427, with one badge fewer. |
| Dashboard, 320 | Page header 288 by 91, page and cards 288, tiles stacked at 288 by 123; neither the page nor the main region scrolls sideways. | The same two cards: 249 against 219, and 644 against 656. |
| Content list, 1280 | Page header 961 by 51, card 961 wide, tabs 959 by 44, footer 53, pagination 28 high. | Toolbar 57 against 58, table header 36 against 37, rows 54 to 56 against 57. Pagination 602 wide against 599. |
| Content list, 320 | Page header 288 by 91, tabs 286 by 44, footer 286 by 137, pagination 254 by 64; neither the page nor the main region scrolls sideways. | Toolbar 218 against 178: the Search button takes a line of its own. |
| Entry editor, 1280 | Header band 1009 by 76, tabs band 1009 by 44, page 961, columns of 630 and 315, the Title field 596 by 65 with an input of 40, the SEO card 422 and the Status card 444. | Content is 515 high against 680: a text area, where the reference draws a rich text editor with a toolbar. Sections 658 against 672 and Hero image 359 against 338. Version history 314 against 331 and Info 262 against 307: no View all link, no copy button and one fact fewer. Details is 405 against 430 where the page is interactive, with no help under Category, and 567 where the tags are checkboxes. |
| Entry editor, blocks | The item of a block, a plain item of `FlSortableList` in the reference and in the gallery since [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171): its handle of 24 by 24 is centred on the item, and the content of an open block is beside the handle. | Each item ends in the two move buttons of `FlSortableList`, 28 by 28, where the reference has the menu of a block with Move up and Move down in it. A line under the list says the order. |
| Entry editor, 320 | Header band 320 by 134, with Save draft in the bar at the foot of the window (320 by 49), as the reference draws it since [#170](https://github.com/fluentcms/FluentCMS.Components/issues/170); tabs band 320 by 44, page and cards 288, the Title field 255 by 65. | There is no Preview in the header band. |
| Settings, 1280 | Header band 1009 by 76, tabs band 44 high under it, page 800, first field 767 by 73, both comboboxes 495 by 32. | Identity is 495 as in the reference where the page is interactive, the logo field included (zone 495 by 181, area 119, row 54), and 434 where the zone is the plain file input. Language and region 490 against 503, Content 517 against 519, Access 410 against 418, Danger zone 163 against 154. |
| Settings, 320 | Tabs band 320 by 44, page 288; where the page is interactive, Language and region 634 and the two comboboxes 255 by 57 and 255 by 32. | Header band 116 against 134: one line under the title, where the reference wraps three facts. Identity 675 against 651 where the page is interactive, with the drop zone 255 wide, and 613 where the zone is the plain file input. Content 685 against 708, Access 617 against 645, Danger zone 201 against 179. |

## Automated checks

```powershell
dotnet test --project tests/FluentCMS.Components.Browser --filter-class 'FluentCMS.Components.Browser.Screens.*'
dotnet test --project tests/FluentCMS.Components.Browser --filter-class 'FluentCMS.Components.Browser.Forms.SiteSettings*'
```

Run with `FLUENTCMS_MODES` unset to cover the three render modes. The tests open the actual routes and check:

- the data, the pagination, the order, the empty state and its reset, and the loading state;
- a filter menu, the menu of a row, the split buttons and the menus of the frame with the keyboard alone;
- save and cancel of the schedule dialog, the schedule popover and the three alert dialogs, with focus back on the control that opened each;
- the sample outcome of every action in the three modes, as a toast or as the alert of a posted page, and Undo;
- a toast raised while the side panel of a row is modal, reached with Tab and used from the keyboard;
- every screen with JavaScript off: links, native submissions with their posted fields, and popovers and dialogs opened by their buttons;
- axe in light, dark and right to left, and with a menu, a popover, a dialog and a drawer open;
- the 24 pixel targets and the reflow at 320 pixels in both densities, in right to left and in forced colours;
- that a window 400 pixels high never hides the element that has focus, nor does the Save bar at 320 by 500;
- that nothing moves when a menu, a popover, a dialog or the drawer opens and closes under reduced motion, on the list, the editor, the settings and the frame, and that the overlays of the editor have their transition when motion is allowed;
- that focus is not lost when a pressed control takes itself away: Select all that match, Remove the schedule, Discard changes, Restore the article and Put the sample back;
- the command palette on each of the four screens: one shortcut, a named modal, focus back, a result that opens the editor, a command of the frame and one of the editor, and one press that still opens it once after a navigation;
- the header search and the palette of a static page reaching the page of results, with JavaScript off as well;
- the order of the columns, read from the header and the cells of the rendered table and from the address: with the keyboard, after a reload, apart from which columns show, as a native POST with JavaScript off, and unchanged by a posted move that does not fit;
- the order of the blocks, read from the line of the draft and its unsaved mark: with the keyboard, with a pointer, kept by Save across a visit to another locale, put back by Discard, and as a native POST of the whole form with JavaScript off.
