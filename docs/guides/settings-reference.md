# Settings reference

Run the gallery and open `/static/settings`, `/server/settings` or `/wasm/settings` at its printed address. The five sections are Identity, Language and region, Content, Access and Danger zone. This is the gallery route that [#76](https://github.com/fluentcms/FluentCMS.Components/issues/76) staged in C1, not the CMS. Since [#85](https://github.com/fluentcms/FluentCMS.Components/issues/85) it is drawn in the shell that the [reference screens](reference-screens.md) share: the page header is a band that stays in view from 48rem, with Save and Discard in it, and the tabs under it are `FlTabs` as pages. General is the page in view; Domains, Email, Search engines and Backups are not part of this sample, so their tabs are disabled. [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) replaced the C1 stand-ins with the searchable choices, the dialog and the toasts of C3.

## Try the save workflow

1. On the static route with JavaScript disabled, edit the name, description, locale and publication time. Enter `500` in Items per page and activate **Save changes**. The named native form posts those values with antiforgery. The form deliberately lets this invalid range reach the host, as in the reference screen. The host rejects it and returns the submitted edits with an error on Items per page.
2. Tab to **Go to the field** and activate it. Focus reaches the labelled number input without replacing the document or dropping its query and edits. Its description starts with the error and includes the help and the unit. Enter `45`, then save. The page that comes back holds an alert, **Settings saved**, with the values the host received.
3. On `/server/settings` or `/wasm/settings` the same save answers with a toast that holds the same values. The page keeps no alert for it: the alert is the form of the answer where nothing runs in the browser.
4. Before submitting, **Discard changes** in a script-free browser resets to the values of the current document. After a response, those defaults are the ones in that response. In Server and WASM, Discard instead restores the last accepted in-memory sample, clears validation, replaces the form's edit context and says so in a toast. A full reload starts a new sample.
5. **Locales** and **Time zone** are `FlCombobox`. Where the page is interactive, type `sv` in Locales and press Enter to add Svenska, or type `tok` in Time zone to find Asia/Tokyo. Where it is not, the same tag draws a group of checkboxes and a select with the same names and values, so the form posts the same fields.
6. **Delete the site…** opens an alert dialog that asks for the name of the site. The browser holds the form of the dialog back until the name matches, with no script, and the host compares the name again. Cancel, the close button and Escape close the dialog and give focus back to the button. A matching name shows the site as deleted, with **Put the sample back**. Nothing is stored, and nothing is deleted but this page's copy of the sample.
7. **Logo** is an `FlFileDropZone` for one file, with the logo in use listed under it.
   - On `/server/settings` or `/wasm/settings`, choose an SVG or PNG with the keyboard or drop one on the area. It takes the place of the logo in use and waits, and the page says **Unsaved changes**. **Save changes** reads its bytes from the browser and counts them; the toast names the file and the count. **Remove** takes the logo away, **Discard changes** brings the saved one back, and a file of another kind or over 1 MB is listed as refused and changes nothing.
   - On the static route the zone is a plain file input named `logo`, and the form is posted as `multipart/form-data`. The host reads the name and the length of the file, checks the kind and the size again, since `accept` is no check, and answers in the alert of the page that comes back: **Logo received** with the name and the bytes, or that the logo was not accepted. A save that is refused takes no logo, and the browser does not keep a chosen file across documents, so the file is chosen again after a correction.
   - In both, the sample counts the bytes and stores nothing. A posted file over 64 KB is held in a temporary file by ASP.NET Core for the length of the request. The sample sets no limit of its own on the size of this post: the host refuses a logo over 1 MB after it has arrived, and a real host sets the limit of the request as well. Because nothing is stored, the static route forgets a received logo with the page that named it: the next post without a file lists the first logo again.
   - Three words differ from the reference, which draws "Drop an image here", a list named Logo and a row that says "In use". The zone has one title for one file, names its list Files, and says "Sent" of a file that is done; a title of the host would lose the look of the word "browse".

The form uses `DataAnnotationsValidator` on its sample model, not a component validator. Radio groups keep one label and help description on their field; individual options keep their own labels and descriptions. A native POST sends one choice per radio group, one `Settings.Locales` field for each chosen locale, `true` for checked checkboxes and switches, and no entry for unchecked or disabled toggles. The badge marks values different from the last accepted sample. A successful save or interactive Discard clears it. A native reset without JavaScript restores the current document's inputs; it cannot remove a badge rendered on an invalid response. In the interactive host a small same-origin gallery module focuses the correction target; Blazor's fragment navigation otherwise only scrolls. On the static route the link carries `data-enhance-nav="false"`, so the browser follows it as an ordinary fragment, with or without JavaScript, and moves focus to the field. The main region keeps what it scrolls to clear of the band. Neither path promises to retain focus or an uncommitted edit across interactive takeover.

**Windows Playwright WebKit limitation.** This build uses a text fallback for publication time. With JavaScript disabled, a valid typed time can be posted; malformed text was posted and received as an empty optional time without a field error. In interactive modes, editing to `10:15` left the receiver at `09:00` because the fallback's change did not reach Blazor. The keyboard correction check without a time edit verifies focus and the page-size save, not temporal binding. This is not a Safari result; the Safari pass is [#142](https://github.com/fluentcms/FluentCMS.Components/issues/142).

## What was staged and what replaced it

Each row was checked in the gallery in the three render modes by the tests named under [Automated checks](#automated-checks).

| Staged in C1 | In the gallery now | Replaced by |
| --- | --- | --- |
| A save alert in the page. | A toast, **Settings saved**, with the received values, where the page is interactive. The alert stays as the answer to a native submission. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| A reset alert in the page. | A toast, **Changes discarded**, where the page is interactive. A native reset says nothing. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| Locale checkboxes. | `FlCombobox` with several choices; a group of checkboxes where nothing runs in the browser. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| A zone select. | `FlCombobox` with one choice; a select where nothing runs in the browser. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| A harmless deletion disclosure. | `FlDialog` as an alert dialog with a typed confirmation, and a deleted state of the sample. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| The site and the user of the frame as text, with no locale or notifications button. | The menus of the frame and the notifications popover with its tooltip. | [#93](https://github.com/fluentcms/FluentCMS.Components/issues/93) |
| A labelled native logo chooser with no name; no upload. | `FlFileDropZone` in the form: read on Save where the page is interactive, and posted with the form as a plain file input where it is not. | [#95](https://github.com/fluentcms/FluentCMS.Components/issues/95) |
| A native search form in the header that opened the content list. | A search form that goes to the sample page of results, and the command palette of the frame on Ctrl+K. See [Reference screens](reference-screens.md#what-the-screens-share). | [#96](https://github.com/fluentcms/FluentCMS.Components/issues/96) |

The error alert stays an alert in both modes, as the reference draws it: it names a field and leads to it, which a toast that leaves by itself must not do.

## What still differs and who owns it

Nothing on this route is a stand-in any more: [#97](https://github.com/fluentcms/FluentCMS.Components/issues/97) closed the [parity register](reference-screens.md#the-parity-register) of the screens. What still differs from the reference is one of these.

| In this gallery | What it is | Owner |
| --- | --- | --- |
| The button of the delete dialog is enabled before the name is typed; the browser and the host refuse a name that does not match. The reference disables the button until then, with a page script. | Native validation that works with no script, in the shipped dialog. Not a stand-in for a missing component. | [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171) decides: native validation as the pattern, or a text input that reports each keystroke. |
| Where nothing runs in the browser, Locales is a group of checkboxes, Time zone is a select and the logo is a plain file input. | The static rendering of `FlCombobox` and `FlFileDropZone`, on purpose. | None. |
| Domains, Email, Search engines and Backups are disabled tabs. | The sample has nothing behind them. | None. |

## Relevant reference workarounds

The reference at [design/system/screens/settings.html](../../design/system/screens/settings.html) loads [screens.css](../../design/system/screens/screens.css). This gallery keeps the following ownership record for [#170](https://github.com/fluentcms/FluentCMS.Components/issues/170) and [#171](https://github.com/fluentcms/FluentCMS.Components/issues/171), without copying the complete reference stylesheet. The rules the screens share are listed in [Reference screens](reference-screens.md#screen-only-css).

| Reference rule | In the gallery route | Owner |
| --- | --- | --- |
| `screen-page`, `screen-form` | `gallery-screen-page` with `gallery-screen-form`: the 50rem measure of a form. | Page-container item in #170. |
| `screen-band`, `screen-band--sticky`, `screen-band--tabs` | `gallery-screen-band` and its modifiers: the header band stays in view from 48rem, and the tabs are a band under it. | Shell-bar item in #170. |
| `screen-wide`, `screen-narrow`, `screen-identity` | `gallery-screen-wide`, `gallery-screen-narrow` and `gallery-screen-identity` for the buttons of the header. | Header item in #170, avatar item in #171. |
| `screen-search` | Not copied: the trail of two levels fits beside the search. | None: the search and the palette came with #96 and did not need it. |
| `screen-short` | Scoped maximum width only for Items per page and Time of a publication. | Input width item in #171. |
| `screen-tall`, `screen-tall--start` | `gallery-settings-tall`: a scoped horizontal tall-row layout keeps a label and its help together, for the description and for the drop zone of the logo, which starts level with its label. | Horizontal field item in #171. |
| Danger card/action | The card is ordinary; its button carries the danger styling and opens the dialog. `gallery-settings-note` is the text above it. | None for now: the danger tone of a card is declined until a second screen needs it ([the plan](../planning/implementation-plan.md#declined-until-a-second-screen-needs-them)). |

## Automated checks

```powershell
dotnet test --project tests/FluentCMS.Components.Browser --filter-class 'FluentCMS.Components.Browser.Forms.SiteSettings*'
```

Run with `FLUENTCMS_MODES` unset to cover all three render modes. The scoped tests check the posted and retained values, the logo that is read on a save and the one that is posted with the form, range validation, native and interactive reset, the searched choices and the values they give the model, the delete dialog with its typed name, its cancel and the focus it gives back, the toast or the alert that answers a save, keyboard focus, first interactive markup, the shell, the tabs and the band in a window 400 pixels high, axe and small-width targets. The form is posted as `multipart/form-data`, and a browser does not show a test the body of such a post once it carries a file. So the posted values are the entries of the form as the browser lists them for the pressed button, read just before the press, and what the host received is read from the page that comes back. The route also has [visual baselines](visual-baselines.md), which hold it against its own earlier picture. The comparison with the reference is by measurement, in [Reference screens](reference-screens.md#comparison-with-the-design-reference); neither claims that the route equals the reference pixel for pixel.
