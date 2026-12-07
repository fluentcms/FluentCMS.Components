# Composing screens with CSS patterns

Load the package stylesheet at `_content/FluentCMS.Components/fluentcms-components.css` once, then put the classes on ordinary HTML. These patterns do not need Razor wrappers, a render mode or JavaScript. Run the gallery and open `/static/patterns` for the working examples; the same page is available at `/server/patterns` and `/wasm/patterns`.

| Pattern | HTML and classes | Where to use it |
| --- | --- | --- |
| Stack | Any element with `fl-stack`; the default gap follows density. `--gap-1`, `--gap-2`, `--gap-3`, `--gap-4`, `--gap-6` and `--gap-8` set a fixed gap; `--start` aligns items at the start. | Space related vertical blocks, such as the groups in [Settings][settings]. |
| Cluster | Any element with `fl-cluster`. It wraps and centers items across the row by default; `--nowrap` is for groups known to fit. Use `--end` or `--between` to position items along the row, or `--top` to align them at the top. | Keep related actions or links in a row, like the block choices in the [entry editor][editor]. Keep `ul` and `li` when the content is a list. |
| Columns | `fl-columns` with a `fl-columns__main` and a `fl-columns__side` child. The main column takes two parts and the side one; where the side would be narrower than a sidebar (16rem), it goes under the main column. | Put a main column beside a column of details, as the [Dashboard][dashboard] and the [entry editor][editor] do. |
| Page header | `header.fl-page-header`. Put the actual heading in `__heading` with `__title`; put it and a `__subtitle` or `ul.__meta` inside `__main`. Optional parts include `__back`, `__count`, `__state` and `__actions`. The title is cut to one line; `fl-page-header--wrap` lets it wrap, for a title made of a person's data such as a greeting with their name. A `__state` holds one badge or more and drops under the title, its badges wrapping, when they do not fit on one line. In a sticky `fl-app-shell__band`, put an `FlTabs` with link tabs last in the band, after the header, and it stays under the header. A `__title` that holds a value has `dir="auto"`; see [a value in the other direction](#a-value-in-the-other-direction). | Show the title and nearby actions. See the [Articles list][articles] for a count and the [entry editor][editor] for version metadata. Use the heading level the page needs, not a level chosen for its size. |
| Toolbar | `fl-toolbar` with `__search`, `__group` and `__end`. In a `__group`, wrap each text input of a filter in `__field`, which gives it a width to grow from so the group wraps only when it runs out of room; `__search` is for the one search of the toolbar. `--flush` removes the inset. `--selection` shows a selected count in `__count` and related actions. | Put filters and views above a table, as in the [Articles list][articles]. Use a native form or named group; the CSS class alone does not require `role="toolbar"` or add arrow-key handling. |
| Search field | `fl-search-field` beside `fl-input`; `fl-search-field__control` beside `fl-input__control` on a named `input type="search"`. `--global` allows a wider box. | Use a labelled search control, for example to filter [Articles][articles]. The optional `__clear` and `__hint` parts only handle visibility; the host must implement the clear action and shortcut. The default example is a native GET form without either optional part. |
| Divider | `hr.fl-divider`, or `span.fl-divider.fl-divider--vertical` with `role="separator" aria-orientation="vertical"`. Use `--strong` for more contrast. | Divide related groups as the [entry editor][editor] does in its control rows. Do not make the divider a Tab stop. |
| Keyboard key | `kbd.fl-kbd`, with one element per key. | Name the keys in a hint, as the [reference headers][articles] do for global search. Do not advertise a shortcut unless it works. |
| Skeleton | An `aria-busy="true"` region with decorative `span` or `div` placeholders that have `fl-skeleton` and `aria-hidden="true"`. Use `--short`, `--block`, `--circle`, `--s` or `--l` to suggest the shape of the content. | Show a loading version of a piece of the screen, such as a [Dashboard][dashboard] chart. Mark the region ready when real content replaces the shapes. The reference screen shows the loaded state; the gallery shows the adaptation. |
| Link | `a.fl-link` for a destination or `button.fl-link` for an action in surrounding text. Use `--standalone` for a link on its own, `--quiet` for an item title, or `--inline` for a link inside a sentence. | Keep the underline in prose, as in the [Dashboard][dashboard] activity feed. Each link reserves at least a 24 × 24 CSS-pixel box. A long label can wrap within its box; prefer a short, descriptive label in running text. An `--inline` link reserves no box, which a target in a sentence does not need, and flows with the text: a label that wraps leaves the words after it on its last line. |
| Help | `p.fl-help`, or any element with `fl-help`. | A muted line of explanation outside a field, such as a lead sentence between tabs and a list. Inside a field use `fl-field__help`, which a field places and links to its control. |
| Label | Any element with `fl-label`, most often a `div` or a `span` above its block. | The label of a block that is not a field, such as a group of read-only values or a quoted text; name the block by it with `aria-labelledby` where the block has a role. Inside a field use `fl-field__label`, which a field places and ties to its control. |
| Cut value | The element that holds the text, with `fl-truncate`. It is a block as wide as its container gives it, and keeps the value to one line with an ellipsis. | A value outside a table, such as a file name in a list. Put `dir="auto"` on it when it holds a value; see [a value in the other direction](#a-value-in-the-other-direction). In a table use `fl-table__truncate`. |
| Description list | `dl.fl-description-list` with a `div.fl-description-list__item` around each `dt`/`dd` pair. `--columns` arranges several pairs side by side while leaving the term above its value. | Show related facts, as in [Dashboard][dashboard] System and [entry editor][editor] translation details. The standard rows place the value below the term in a narrow space. |
| Stat tile | `div.fl-stat-tile` or `a.fl-stat-tile` inside `fl-stat-tile-group`. Parts include `__label`, `__value`, `__note`, `__chart` and `__trend` with `--good` or `--bad`. `__value` takes `--good`, `--warning` or `--bad`; the text still says the state, and forced colours drop the tone. | Show key [Dashboard][dashboard] figures. If the tile is a link, its text names the destination; don't nest another action. A decorative chart uses `currentColor` and `aria-hidden="true"`. Explain the trend in words. |
| Timeline | `ol.fl-timeline` with `li.fl-timeline__item` entries and `__marker`, `__text`, `__detail` and `__time` parts. Use `time datetime="…"` for the date. `role="list"` preserves list announcements where removing markers disables them. | Show ordered activity on [Dashboard][dashboard] or version history in the [entry editor][editor]. Keep entries in reading order and hide decorative icons from assistive technology. |
| Tile grid | `ul.fl-tile-grid` with `role="list"` and a name; each tile is `li.fl-tile-grid__tile` with `__check`, `__media`, `__title` holding `__action`, and `__meta`. `--fl-tile-grid-min` and `--fl-tile-grid-ratio` set the least width of a tile and the shape of its picture. | Show things that are found by their picture, to open or to choose: the files of a folder, the images of a picker, the templates of a new page. See [the tile grid](#tile-grid) below. |
| Standalone page | `main.fl-standalone`, or a `div` around the `main`. Its children are one column: `__brand`, an `a` or a `div` with a logo and the name in a `span`, which has `dir="auto"` when the name is a value, then the content. `--wide` gives a measure of 40rem. `--fl-standalone-measure` and `--fl-standalone-block-size` set the measure and the least height. | Lay out a page with no shell around it: a sign-in, a sign-up, a session that has ended, an error before the application runs. A page inside the application uses the app shell instead. See [the standalone page](#standalone-page) below. |

In the table, a part begins with its pattern name: for example `__end` is `fl-toolbar__end`. A modifier similarly begins with its pattern or part name.

## A value in the other direction

A part that cuts its text with an ellipsis takes the direction of the text it holds, so that an English title in a right-to-left page loses its end, not its beginning ([record 0015](../decisions/0015-text-in-the-other-direction.md)). In the patterns these are the title of a page header and the name in `fl-standalone__brand`; in the [navigation](../components/navigation.md) and the [app shell](../components/app-shell.md), the name of the site; in the [table](../components/table.md), a value with `fl-table__truncate`; anywhere else, a value with `fl-truncate`. Where that text is a value, such as the title of an entry or the name a person gave the site, put `dir="auto"` on the element with the class:

```html
<h1 class="fl-page-header__title" dir="auto">What's new in the spring release</h1>
```

Without it WebKit paints the ellipsis over the beginning of the value; on a value of a table Firefox does, and WebKit paints none ([record 0018](../decisions/0018-the-direction-of-a-cut-value.md)). Words of the interface, in the language of the page, need nothing. The tag, the breadcrumb and the combobox render the attribute themselves.

## Tile grid

A grid of tiles whose columns follow the width of its container, down to one column at 320 CSS pixels. It is CSS alone: the choice lives in native checkboxes and radios, so it works in static rendering with no script.

```html
<ul class="fl-tile-grid" role="list" aria-label="Files">
  <li class="fl-tile-grid__tile">
    <span class="fl-tile-grid__check">
      <span class="fl-checkbox"><input class="fl-checkbox__control" type="checkbox" name="file" value="harbour-at-dawn.jpg" aria-label="Select harbour-at-dawn.jpg"></span>
    </span>
    <span class="fl-tile-grid__media"><img src="harbour-at-dawn.jpg" alt=""></span>
    <p class="fl-tile-grid__title"><a class="fl-tile-grid__action" href="files/harbour-at-dawn.jpg">harbour-at-dawn.jpg</a></p>
    <p class="fl-tile-grid__meta"><span>JPEG</span> · <span>412 KB</span></p>
  </li>
</ul>
```

- **The parts, in this order.** The check (optional): a `span.fl-tile-grid__check` around a lone `fl-checkbox` or `fl-radio` control. The media: a `span.fl-tile-grid__media` around an `<img alt="">`, an `fl-icon` where there is no picture, or an `fl-skeleton`; the picture is shown whole. The title: a `p.fl-tile-grid__title` that holds the action. The details (optional): a `p.fl-tile-grid__meta`. A badge (optional), such as "Private" or a count: a `span.fl-tile-grid__badge` that holds an `fl-badge`, last inside the media. It lies over the end corner of the media, the one the check does not use, so it is on the right in left-to-right and on the left in right-to-left. Its text says what it means; give it no more than a word or a number.
- **The action is what the tile does, and it covers the tile.** It has one of two forms:
  - An `<a href>` or a `<button type="button">` when the tile opens or takes the thing. A check beside it lies over the corner of the media and is a second target, with a name of its own, such as "Select harbour-at-dawn.jpg".
  - The `<label for>` of the check when a press anywhere on the tile chooses it: radios for one choice, checkboxes for several. The check is then named by the label.
- **States come from the controls.** A chosen tile is drawn from its checked control (`:has(:checked)`), with a second line of border and the soft accent beside the mark of the control; a tile that a press would choose and whose control is disabled is drawn as disabled. Focus on the action is a ring around the tile; focus on a check is the ring of the check.
- **Loading** is skeleton tiles with `aria-hidden="true"` in a list with `aria-busy="true"`, and a `role="status"` text beside the list that says it loads. Keep the status on the page and put the text in it when loading starts: a status that already holds its text at the first render is not announced.
- **Custom properties.** Set `--fl-tile-grid-min` (default `--fl-size-2xs`, 12rem) for the least width of a tile and `--fl-tile-grid-ratio` (default `4 / 3`) for the shape of the media, on the `ul` in your own stylesheet. Where the grid is narrower than that width, a tile takes the width of the grid, so one column always fits. Compact density tightens the gap and the padding; there is no size modifier.
- **What it does not do.** No arrow key moves from tile to tile: each tile keeps its native tab stops, Tab reaches the check and the action, and the radios of one group are one stop whose arrow keys move the choice. A tile has one action; a second one, such as a menu on the tile, is not part of the pattern.

Run the gallery and open `/static/patterns#tile-grid` for tiles that open and can be chosen, tiles that choose one, the state table and the loading state.

## Standalone page

A page with no shell around it: one column of a readable measure in the middle of the window, with the brand above the content, since no navigation holds it here. It is CSS alone and lays out that one column; it is not a form of the app shell.

```html
<main class="fl-standalone">
  <a class="fl-standalone__brand" href="/">
    <svg class="fl-icon fl-icon--l" aria-hidden="true">…</svg>
    <span dir="auto">Northwind</span>
  </a>
  <section class="fl-card" aria-labelledby="sign-in-title">
    <header class="fl-card__header">
      <h1 class="fl-card__title" id="sign-in-title">Sign in</h1>
    </header>
    <div class="fl-card__body">…</div>
  </section>
</main>
```

- **The element.** `fl-standalone` goes on the `main` of the page, or on a `div` around it. The column is centred in the window in both directions and the page is at least as tall as the window; when its content is taller, the page grows and scrolls with the window from its top. At 320 CSS pixels the column takes the width, less the inset of the page.
- **The brand.** `fl-standalone__brand` is the first child: an `a` that names its destination, or a `div`, with a logo (an `fl-icon`, an `img` or an `svg`, hidden from assistive technology beside the name) and the name in a `span`, with `dir="auto"` when the name is a value. The logo stays at the start of the name, in either direction.
- **The content** is anything, most often one card that holds a small form or a message. The page has one heading of level 1: the title of the card, or the title of an empty state in a flush card. With `tabindex="-1"` the title can take focus from a script, and a host that moves focus after a navigation, as the router of an interactive Blazor page does, lands on it.
- **Long content.** A long word, such as an address or the text of an error, breaks where it must, so the page keeps to the window. Content that cannot break, such as a table or preformatted text, scrolls in a region of its own.
- **Custom properties.** `--fl-standalone-measure` (default `--fl-size-m`, 30rem) is the width of the column; `fl-standalone--wide` sets it to `--fl-size-l`, 40rem, for a form with more to fill in, such as a sign-up. `--fl-standalone-block-size` (default `100svh`, the height of the window with the address bar of a phone shown) is the least height of the page; set it to `100%` where the page is drawn inside a frame of its own. Set them on the element in your own stylesheet.
- **When to use the app shell instead.** A page of a signed-in user, with navigation or a header, is a page of the [app shell](../components/app-shell.md). The shell scrolls its main region in itself; a standalone page has no sidebar, no header and no region of its own, and scrolls with the window.

Run the gallery and open `/static/standalone` for a small form and `/static/standalone/message` for a message; `/static/patterns#standalone` describes both.

## Open design points

These are the dispositions of the requests of issue 27, which is closed, not new utility classes:

- **Toolbar wrapping — addressed in #66.** The [Articles list][articles] puts Locales and view actions at the end. On `/static/patterns#toolbar` at 320 CSS px, longer labels in the same part reproduce the overflow from an end group that cannot wrap. The shipped end group now wraps and aligns to the logical end; the search stays on its own row in a narrow toolbar. An individual action still needs a label that fits its available width.
- **Inline description list — keep as a Dashboard exception.** Open [Dashboard][dashboard] and inspect System inside the narrow side card. `screen-facts` forces short terms and values onto one line there. Compare `/static/patterns#description-list` at 320 px: the default stacks pairs and gives the long notification address the full width. Keep that robust default; the inline-only case stays owned by the Dashboard's screen CSS until a second composition needs it. `--columns` is not an inline modifier.
- **Stat-tile chart tones — use host CSS.** On [Dashboard][dashboard], `screen-chart--pending` and `screen-chart--warning` set `color` from existing tone tokens on just the chart. The figure's label and note still carry the meaning. The Dashboard owns those choices; keep them in its stylesheet rather than adding a tone API. See `design/system/screens/screens.css` for the selectors.

[settings]: ../../design/system/screens/settings.html
[editor]: ../../design/system/screens/entry-editor.html
[articles]: ../../design/system/screens/content-list.html
[dashboard]: ../../design/system/screens/dashboard.html
