# 0018. The direction of a cut value

Status: accepted, 3 December 2026. Amends [record 0015](0015-text-in-the-other-direction.md) and [record 0005](0005-table-scope.md).

## Context

Record 0015 isolates a value with `unicode-bidi: plaintext`, and says that a cut value loses its own end. `plaintext` gives the text's paragraph the direction of its first strong character, but not the box: the `direction` of the box that holds an English value in a right-to-left page is still right to left. Where an ellipsis goes follows the box. Issue 200 found that Firefox put a single `ellipsis` at the box's end, and gave the seven parts that cut and isolate their text `text-overflow: ellipsis ellipsis`. WebKit does not take two values, and paints its one ellipsis at the box's end too: over the beginning of the value, while the value's real end is clipped with nothing to show it (issue 243). The tests read where the characters are laid out, not what is painted over them, so none of them saw it.

The seven parts are the tag, a level of the breadcrumb, the title of a page header, the name of the site in the navigation, in the app shell and on a standalone page, and a tag of the combobox. `FlTag`, `FlBreadcrumb` and `FlCombobox` render their markup; the four others are classes on markup that the host writes. Since issue 223 (record 0005) a value of a table with `fl-table__truncate` is cut too, by a clamp to one line rather than by `text-overflow`, and it is also the host's markup.

### What was seen

On 3 December 2026, with Playwright 1.64.1 on Windows and its builds of Chromium, Firefox and WebKit. A box of 160 pixels with `overflow: hidden`, `white-space: nowrap` and `unicode-bidi: plaintext` held an English title in a right-to-left page, and an Arabic one in a left-to-right page. Each box was captured with its ellipsis and again with `text-overflow: clip`: the pixels that differ are where the ellipsis is painted. Both directions gave the same answers.

| Rules on the box | Chromium | Firefox | WebKit |
| --- | --- | --- | --- |
| `text-overflow: ellipsis` | at the value's end | none | over the value's beginning |
| `ellipsis`, then `ellipsis ellipsis`, as since issue 200 | at the value's end | at the value's end | over the value's beginning |
| the same, and `dir="auto"` on the box | at the value's end | at the value's end | at the value's end |
| `-webkit-line-clamp: 1`, `white-space: normal` and `overflow-wrap: anywhere`, as `fl-table__truncate` | at the value's end | over the value's beginning | none |
| the same, and `dir="auto"` on the box | at the value's end | at the value's end | at the value's end |

With `dir="auto"` the `direction` of the box is that of its first strong character, and the box matches `:dir(ltr)` or `:dir(rtl)` by it. Nothing else moved: a short English value, a number and a short Arabic value sat on the same side of a right-to-left box with the attribute as without it, in the three engines. `plaintext` already aligns a value by its own direction, and a value of digits alone is left to right either way.

No rule of CSS gives a box the direction of its text. `direction` is set by the page or by the attribute, and `:dir()` reads the attribute, not the text. The other way to cut a line, the clamp that a table uses, goes wrong in Firefox as well as in WebKit, as the last rows show. The script could write the attribute, but not where scripting is off, and it would write on markup that a render owns.

## Decision

- **A part that cuts a value has `dir="auto"` on the element that cuts it.** The box then has the direction of the value, and the ellipsis is at the value's end in every engine. `FlTag` renders it on `fl-tag__label`, `FlBreadcrumb` on a level that shows text (`fl-breadcrumb__link`, `__text` and `__current`), and `FlCombobox` on `fl-combobox__tag-label`. A level of the breadcrumb that is an icon has no text to cut, and keeps the direction of the page.
- **Markup written by hand carries it where it holds a value.** The title of a page header, the name in `fl-navigation__brand`, `fl-app-shell__brand` and `fl-standalone__brand`, and a value of a table with `fl-table__truncate` are the host's markup. When one holds a value, such as the title of an entry or a site name that a person typed, the host puts `dir="auto"` on the element with the class; so does a host that writes the markup of a tag or a breadcrumb itself. Words of the interface, in the language of the page, need nothing. Without the attribute a part cut by `text-overflow` keeps what record 0015 gave it: Chromium and Firefox cut the value at its end, and WebKit paints the ellipsis over its beginning. A value of a table keeps its ellipsis at its end in Chromium alone.
- **The stylesheet stays as it is.** `unicode-bidi: plaintext` and `text-overflow: ellipsis ellipsis` stay on the seven parts. With the attribute they change nothing; without it they are what keeps Chromium and Firefox right.
- **What this amends.** Record 0015 says that a host does not choose, since the rule is in the stylesheet: for the parts that cut, a host that writes the markup also writes the attribute. The parts that isolate their text and do not cut it keep `plaintext` alone. Record 0005 says that `plaintext` puts the cut of a table's value at its own end: that needs the attribute too.

## Consequences

- The attribute sets the `direction` of the element and of what it holds, and what `:dir()` matches: an English value in a right-to-left page is `:dir(ltr)`. The elements hold text alone, and no rule of the library reads `:dir()` on them or inside them. A host's own rule that does now sees the direction of the value.
- It changes no role, name or description. `dir` is not an ARIA attribute and the text is the same; a screen reader takes its voice from `lang`, which this does not set.
- `TextDirectionTests` captures a tag, a level of the breadcrumb and the title of a page header, cut, with their ellipsis and again with `clip`, and fails when the ellipsis is painted over the first character of the value or nowhere on the side where the value ends. Without the attribute it fails in WebKit. The tests of the three components check that they render the attribute. A value of a table is not in it: Chromium lays a clamped line out again when it adds the ellipsis, so the line without the clamp is not the same picture, and that part rests on the static page of the table above.
- The reference of the navigation, the app shell, the table, the tag, the breadcrumb and the combobox, and the guide to the CSS patterns, say where a host puts the attribute, and the gallery's examples carry it.
