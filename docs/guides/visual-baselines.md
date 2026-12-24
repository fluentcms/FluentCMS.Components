# Visual baselines

The browser test project holds a picture of every specimen of the gallery and compares each pull request with it. The pictures are the baselines. They catch a change of the look that nobody meant: a token that moved, a rule that reached one component too many, a layout that broke in right to left.

A baseline judges pixels and nothing else. It does not say that a control works, that axe finds nothing or what a screen reader says. Those have their own tests, and the screen reader pass is done by a person ([#99](https://github.com/fluentcms/FluentCMS.Components/issues/99)).

## What is captured

`tests/FluentCMS.Components.Browser/Visual/VisualInventory.cs` lists every route in the header of the gallery, either with the way it is captured or with the reason it has no baseline. `InventoryTests` fails when the gallery has a page the inventory does not know, so a new page cannot be forgotten.

| Framing | Routes | What one capture holds |
| --- | --- | --- |
| Demos | Every component page: `icon`, `button`, `split-button`, `menu`, `badge`, `tag`, `avatar`, `card`, `alert`, `dialog`, `command-palette`, `toast`, `empty-state`, `progress`, `navigation`, `breadcrumb`, `disclosure`, `table`, `pagination`, `tree`, `sortable-list`, `tabs`, `field`, `text-input`, `text-area`, `number-input`, `slider`, `select`, `combobox`, `file-drop-zone`, `choices`, `checkbox-grid`, `segmented`, `date-time`, `form-post`, `problem-summary`, `theme-provider`, `patterns`, `render-modes`, `overlays`, `drawer`, `popover`, `tooltip`, `script` | One demo of the page, or one state table. The header of the gallery, the prose, the source of an example and the parameter tables are in no capture of a demo, so a new page in the header or an edited sentence changes none. A demo with nothing drawn in it fails. |
| Main | `tokens` | The whole main region, since the swatches and scales of the tokens are not in demos. |
| Window | `app-shell`, `app-shell/no-navigation`, `empty-state/only`, `standalone`, `standalone/message` | The window as it opens, since each page brings its own frame or stands with none. |
| Screen | `dashboard`, `content-list`, `content-list/entry`, `settings`, `search` | Two captures: `window`, the window as it opens, with the frame; and `content`, the page of the screen in full, without the frame and without the notes of the gallery at its end. A change of the frame is then a change of the `window` captures alone. |

A demo is named by the id of its section and its place in it, for example `button/variants-1`. A new demo therefore renames only the demos after it in the same section.

Left out, with the reason:

| Route | Reason |
| --- | --- |
| Start page | Prose and links, with no specimen. |
| `texts` | A table of words, with no specimen. |

### States

The states that a pointer or a key gives a control (hover, focus, pressed, selected, disabled, busy) are in the state tables of the gallery pages. The gallery forces them with `data-force` and its own script, which is not in the package, and the captures of the demos hold them. A state table scrolls sideways in the 320 pixel window and shows its first column only, so every state table is captured in forced colours a second time, in the wide window (`forced-states`). A table that is wider than its frame even there, such as the one of the text input, has a second capture from its other end, named with `-end`.

What a page shows only after it is used is opened by `StateBaselineTests`, on the specimen and the way a person opens it:

| Capture | How it is opened | Mode |
| --- | --- | --- |
| `dialog/state-open`, `dialog/state-open-alert` | A press on the button of the dialog | static |
| `drawer/state-open` | A press on its button | static |
| `menu/state-open`, `menu/state-open-checked` | A press on the button of the menu | static |
| `split-button/state-open` | A press on the arrow | static |
| `popover/state-open` | A press on its button | static |
| `tooltip/state-shown` | Tab to the button | static |
| `combobox/state-open` | A press on the input | server |
| `combobox/state-open-new` | A press on the input of the labels, then a text with matches, so the list ends with the option that adds it | server |
| `toast/state-shown` | The button that raises every variant | server |
| `command-palette/state-open` | A press on its button | server |
| `problem-summary/state-refused` | A press on the button that sends the form, which is refused | static |

A menu, a popover, a tooltip and the list of a combobox are captured together with their control, so the capture also holds where the overlay opens. After the press the pointer is moved to the corner of the window, so no capture depends on what lies under it. Such a capture is a piece of the window, so it also holds a strip of the page around the control: a change of the prose or of the example beside that control changes it. A dialog, a drawer and the command palette are captured alone: a modal overlay has the whole page behind it. The toasts lie over the page with gaps between them, so the backdrop of their layer is painted for the capture and the page does not show through. Before a state is opened the capture waits until the script of the library listens, which the `aria-expanded` of the button says.

### Render modes

A component page is captured in static rendering. For a page in `StaticPages` its prerender test proves that the first interactive render is the same markup. The seven components declared Interactive (`combobox`, `command-palette`, `file-drop-zone`, `sortable-list`, `table`, `toast`, `tree`) draw other markup where the page is interactive, so their pages are also captured in interactive server mode, in light. A reference screen is captured in interactive server mode, which is how it is used, and in static rendering in light, which is its fallback. WebAssembly is not captured: it runs the same components as the server mode and would only add the time of its start.

### Appearances

Every capture is taken in three appearances, and the state tables in a fourth:

| Name | Theme | Density | Direction | Window | Colours | Captures |
| --- | --- | --- | --- | --- | --- | --- |
| `light` | light | comfortable | left to right | 1280 by 800 | normal | all |
| `dark-compact-rtl` | dark | compact | right to left | 1280 by 800 | normal | all |
| `forced-320` | light | comfortable | left to right | 320 by 800 | forced | all |
| `forced-states` | light | comfortable | left to right | 1280 by 800 | forced | the state tables of the component pages |

## Limits

- **The five variants share two captures.** Dark, compact and right to left are one capture, and forced colours is one with the 320 pixel window. Each of the five is therefore seen on every route, but not alone: a fault that shows only in dark with the comfortable density, or only at 320 pixels with normal colours, is not seen. In forced colours a demo that is wider than 320 pixels shows its first part only; the state tables are the demos where that hides the most, which is why they have the fourth appearance. Theme, density and direction are independent in the stylesheet (colour tokens, size tokens, logical properties), which is why they can share a capture.
- **Forced colours are those Chromium emulates**, with its default palette. A contrast theme of Windows was not captured.
- **Chromium on Linux only.** The baselines say nothing about Firefox, WebKit or Safari. The behaviour tests run in Firefox and WebKit every night; the real Safari gate is [#142](https://github.com/fluentcms/FluentCMS.Components/issues/142).
- **The fonts are those of the CI runner**, since the library ships no font: DejaVu Sans for text and Liberation Mono for code. A page drawn with Segoe UI or San Francisco has other widths. The reflow tests, not the baselines, cover that.
- **The screens are captured as they open.** A filtered list, an entry in another locale, a dirty form and the answer to an action have no baseline; the behaviour tests of the screens cover them.
- **Seventeen component pages have a baseline in static rendering only**: those that are neither in `StaticPages` nor declared Interactive, such as `dialog`, `menu`, `tabs`, `pagination` and `tag`. Where such a page draws something only when it is interactive (the result line of a dialog, the section of the tags that removes one and moves focus), that part has no baseline.
- **Native pickers are not captured**: the list of a `select` and the calendar of a date field are drawn by the browser outside the page.
- **A demo that scrolls shows its first part only**, and a component page is captured in a window as tall as the page, so that the sticky header of the gallery is never over a demo. The `window` captures of the shells are taken in the real window.
- **Motion is not captured.** Animations are taken to their end, and the page is opened with reduced motion.
- **No wider matrix runs at night.** Each appearance alone, or each engine, would multiply the images a maintainer has to look at, for faults the three appearances and the nightly behaviour tests already catch.

## What keeps a capture the same

- **The browser** is the Chromium build of the Playwright package, pinned in `Directory.Packages.props`, started with `--disable-lcd-text`, `--font-render-hinting=none` and `--disable-skia-runtime-opts` so that two runners draw text and edges the same way, and with `--disable-partial-raster` so that two runs do. Without the last one the browser draws again only the part of a tile that changed, and an edge that the border of that part cuts comes out a level or more apart. Which parts change together is a matter of timing: a scroll shows new parts of a table, and Playwright adds a style that hides the caret for every capture, which draws the text fields again. In 30 captures of one page on one machine the scrolled state table of the combobox had five pictures and that of the text area four; with the argument each has one.
- **The environment is recorded.** `Baselines/environment.json` holds the system, the build of the browser and the fonts the browser found for the two font stacks. `InventoryTests.BaselinesWereTakenInThisEnvironment` fails with both records when a run is in another environment, so a changed runner is told apart from a changed component.
- **The window** is fixed, at a device pixel ratio of 1, with the locale `en-US`.
- **The sample data** is fixed: `SampleContent.Now` is a constant, and no page reads the clock.
- **A capture starts on a whole pixel.** Text above a demo wraps by fractions of a pixel, and the browser draws an edge that starts at a fraction differently. Before a demo or the control of a state is captured, the main region is moved by the fraction that is left, so a line added above a demo does not change its capture.
- **A demo is drawn by itself.** The browser draws a page in tiles, 254 pixels apart, and draws a curve that the edge of a tile cuts a little differently, so an icon would change with the whole pixels above its demo. And it does not draw a sticky box again when the box moves by a fraction of a pixel, so the box would stay as it was drawn where the page first put it. Once a demo is on its whole pixel it therefore gets a layer of its own, in which the tiles start at the demo, and its boxes are made anew, so all of it is drawn for where it is. The main region of `tokens`, which is captured whole, gets the same as a demo. Making the boxes anew also takes away a third fault: forced colours are switched on after the page is open, and the browser keeps the colour it drew before on the borders of a table whose borders are collapsed, as those of `.gallery-table` and `.gallery-spec` are, until the boxes are made anew. The `-end` capture is taken after its scroll without another redraw and needs none: what the scroll brings into view is drawn whole, since the browser is started with `--disable-partial-raster`. One kind of capture does not get all of this. The capture of the control of a state is a piece of the window and has neither the layer nor the new boxes, so it can also change with the height of the page above the control.
- **Focus** is nowhere: where the page is interactive the capture waits for the router to give focus to the heading, and takes it away. The caret is hidden. In forced colours the browser gives the caret its colour back, so an overlay that opens on a field is captured with a caret that does not blink.
- **Readiness** is checked before anything is compared: the response, the render mode and, where the page is interactive, that it has become so; the heading of the route; the theme, density, direction, forced colours and width asked for; every stylesheet, the fonts and the images loaded. Then the window is captured until two captures in a row are the same.
- **A capture that shows nothing is refused**: a demo with nothing drawn in it, and a capture of one flat colour when a baseline is made. That stops an empty frame. It does not stop a wrong picture: a new baseline is looked at by a person before it is committed, and nothing else decides that it is right.

A pixel differs when one of its channels is more than 4 of 255 from the baseline. A capture fails when more than 30 of its pixels differ, when one of them is more than 64 of 255 away, or when its size changed. The numbers come from what four processors of the CI runners did with the same commit: about one capture of thirty was a level or two apart at a few edges, and where an edge lay at a fraction of a pixel up to ten pixels at a rounded corner were up to 43 apart. A step of four cannot be seen, and a change of a token or of a rule moves hundreds of pixels. What this lets through is a change of thirty pixels or fewer by a shade: a dot of five by six pixels can change its colour a little and pass. The job log names the processor, the image of the runner and its fonts.

## Running

CI runs the job **Visual baselines (Chromium)** on every pull request, on `ubuntu-24.04`. It runs the namespace `FluentCMS.Components.Browser.Visual` with `FLUENTCMS_VISUAL=compare`, then checks that the committed baselines and the captures of the run are the same set of files, so a baseline that nothing captures any more fails too. Only the job makes that check: a run on your own machine does not.

Without `FLUENTCMS_VISUAL` the visual rows are skipped, which is what a plain `dotnet test` and the other CI jobs do. A baseline holds only in the environment it was taken in, so a run on a developer's machine cannot be compared with the committed ones. To try a change on your own machine, take baselines of your own into a folder outside the repository, then compare with them:

```powershell
$env:FLUENTCMS_VISUAL_BASELINES = "$env:TEMP\fluentcms-baselines"
$env:FLUENTCMS_VISUAL = "update"
dotnet test --project tests/FluentCMS.Components.Browser --filter-namespace FluentCMS.Components.Browser.Visual
# make the change, then:
$env:FLUENTCMS_VISUAL = "compare"
dotnet test --project tests/FluentCMS.Components.Browser --filter-namespace FluentCMS.Components.Browser.Visual
```

`FLUENTCMS_VISUAL_OUTPUT` moves the output, which is `artifacts/visual` otherwise.

## When the job fails

The message of a failed row names each capture that differs, the number of pixels and the furthest one. The job uploads the artifact **visual-baselines**, which is kept for 30 days:

- `failed/` holds three images for each capture that differs: `.expected.png` (the baseline), `.actual.png` (this run) and `.diff.png`, which is the capture in grey with every pixel that differs in red, and in magenta where the two images are not the same size.
- `changed/` holds only the captures that differ or have no baseline yet, in the layout of the baselines folder.
- `actual/` holds every capture of the run in the same layout.

```powershell
gh run download <run id> --name visual-baselines --dir artifacts/visual-ci
```

Then decide:

1. **The change was not meant.** Fix the code. The baselines stay.
2. **The change was meant.** Copy the changed captures over their baselines, and commit them in the same pull request as the change:

   ```powershell
   Copy-Item -Recurse -Force artifacts/visual-ci/changed/* tests/FluentCMS.Components.Browser/Visual/Baselines
   ```

   Only `changed/` is copied, so a capture that passed keeps its baseline and the pull request shows the pictures that changed and no others. A baseline that nothing captures any more is named by the step that compares the two sets of files; delete it by hand. Baselines are never taken on a developer's machine: only the captures of the CI job are committed.
3. **Many captures differ and the code did not change.** The environment did. `BaselinesWereTakenInThisEnvironment` fails when the browser or the font families changed; when it passes, compare the image of the runner and the font files in the log of the job with those of the last green run. Retake all baselines in a pull request of their own, with nothing else in it: delete the baselines folder and copy `actual/` in its place.

A new page, demo or state has no baseline yet, so its first run fails with "no baseline". Its captures are in `changed/` of the same artifact.

## Who reviews a baseline

The maintainer who merges the pull request. A changed baseline is reviewed like changed code: the maintainer opens the `diff` and `actual` images of the failed run that the new baselines came from, or the image diff of the pull request on GitHub, and confirms that each changed image is the change the pull request describes and nothing more. A pull request that changes baselines says in its description which captures changed and why; for new routes it names the routes. A baseline is not accepted to make a job green.

## Checking that the check fails

`tests/FluentCMS.Components.Browser/Samples/VisualFaultTests.cs` puts the comparison in front of the faults it must catch, in every run: a colour 8 of 255 away fails and leaves the three images, the same capture and a difference within the tolerance pass, a few pixels of a shade pass while a patch or a mark fails, another size fails, a capture with no baseline fails, a capture of one flat colour does not become a baseline, a page that lost a stylesheet is refused, a page drawn again in a part gives the capture of a fresh page, a capture does not change with a fraction of a pixel above it, whether it is snapped alone as the control of a state is or snapped and drawn again as a demo is, and a capture that holds a sticky box and an icon does not change with the height above it.

The last three rows also show the fault they guard against: without `--disable-partial-raster`, without the snap, and without the redraw, the capture changes. The row of the argument starts browsers of its own, one with the arguments of a visual run and one without that argument, so it holds the argument in every run and fails when a later browser no longer knows it. Two of the faults are only in a browser that draws without the graphics processor, as the browser of the Playwright package does: there a part drawn again leaves the curves beside it a shade apart, and the edge of a tile changes an icon. Chrome and Edge as installed draw with it and show neither, so with `FLUENTCMS_BROWSER_PATH` set those halves are left out. They have a fault of their own instead, which the redraw takes away: a curve of the page is drawn differently on an odd row than on an even one, so there the snap alone is held for the fractions and not for a whole pixel above.

To see the whole job fail, change a token or a rule on a branch that is thrown away, push it, and start the CI workflow on it from the Actions tab. The visual job fails on the routes that show the change, and its artifact holds the difference. The completion record on [#97](https://github.com/fluentcms/FluentCMS.Components/issues/97) describes the first two such runs: a moved token and a changed hover rule.
