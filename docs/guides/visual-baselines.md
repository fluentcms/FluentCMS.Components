# Visual baselines

The browser test project holds a picture of every specimen of the gallery and compares each pull request with it. The pictures are the baselines. They catch a change of the look that nobody meant: a token that moved, a rule that reached one component too many, a layout that broke in right to left.

A baseline judges pixels and nothing else. It does not say that a control works, that axe finds nothing or what a screen reader says. Those have their own tests, and the screen reader pass is done by a person ([#99](https://github.com/fluentcms/FluentCMS.Components/issues/99)).

## What is captured

`tests/FluentCMS.Components.Browser/Visual/VisualInventory.cs` lists every route in the header of the gallery, either with the way it is captured or with the reason it has no baseline. `InventoryTests` fails when the gallery has a page the inventory does not know, so a new page cannot be forgotten.

| Framing | Routes | What one capture holds |
| --- | --- | --- |
| Demos | Every component page: `icon`, `button`, `split-button`, `menu`, `badge`, `tag`, `avatar`, `card`, `alert`, `dialog`, `command-palette`, `toast`, `empty-state`, `progress`, `navigation`, `breadcrumb`, `disclosure`, `table`, `pagination`, `tree`, `sortable-list`, `tabs`, `field`, `text-input`, `text-area`, `number-input`, `select`, `combobox`, `file-drop-zone`, `choices`, `segmented`, `date-time`, `form-post`, `theme-provider`, `patterns`, `render-modes`, `overlays`, `drawer`, `popover`, `tooltip`, `script` | One demo of the page, or one state table. The header of the gallery, the prose, the source of an example and the parameter tables are in no baseline, so a new page in the header or an edited sentence changes none. |
| Main | `tokens` | The whole main region, since the swatches and scales of the tokens are not in demos. |
| Window | `app-shell` | The window as it opens, since the page is a shell of its own. |
| Screen | `dashboard`, `content-list`, `content-list/entry`, `settings`, `search` | Two captures: `window`, the window as it opens, with the frame; and `content`, the page of the screen in full, without the frame and without the notes of the gallery at its end. A change of the frame is then a change of the `window` captures alone. |

A demo is named by the id of its section and its place in it, for example `button/variants-1`. A new demo therefore renames only the demos after it in the same section.

Left out, with the reason:

| Route | Reason |
| --- | --- |
| Start page | Prose and links, with no specimen. |
| `texts` | A table of words, with no specimen. |

### States

The states that a pointer or a key gives a control (hover, focus, pressed, selected, disabled, busy) are in the state tables of the gallery pages. The gallery forces them with `data-force` and its own script, which is not in the package, and the captures of the demos hold them.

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
| `toast/state-shown` | The button that raises every variant | server |
| `command-palette/state-open` | A press on its button | server |

A menu, a popover, a tooltip and the list of a combobox are captured together with their control, so the capture also holds where the overlay opens. After the press the pointer is moved to the corner of the window, so no capture depends on what lies under it. A dialog, a drawer and the command palette are captured alone: a modal overlay has the whole page behind it. The toasts lie over the page with gaps between them, so the backdrop of their layer is painted for the capture and the page does not show through. Before a state is opened the capture waits until the script of the library listens, which the `aria-expanded` of the button says.

### Render modes

A component page is captured in static rendering. For a page in `StaticPages` its prerender test proves that the first interactive render is the same markup. The seven components declared Interactive (`combobox`, `command-palette`, `file-drop-zone`, `sortable-list`, `table`, `toast`, `tree`) draw other markup where the page is interactive, so their pages are also captured in interactive server mode, in light. A reference screen is captured in interactive server mode, which is how it is used, and in static rendering in light, which is its fallback. WebAssembly is not captured: it runs the same components as the server mode and would only add the time of its start.

### Appearances

Every capture is taken in three appearances:

| Name | Theme | Density | Direction | Window | Colours |
| --- | --- | --- | --- | --- | --- |
| `light` | light | comfortable | left to right | 1280 by 800 | normal |
| `dark-compact-rtl` | dark | compact | right to left | 1280 by 800 | normal |
| `forced-320` | light | comfortable | left to right | 320 by 800 | forced |

## Limits

- **The five variants share two captures.** Dark, compact and right to left are one capture, and forced colours is one with the 320 pixel window. Each of the five is therefore seen on every route, but not alone: a fault that shows only in dark with the comfortable density, or only at 320 pixels with normal colours, is not seen. Theme, density and direction are independent in the stylesheet (colour tokens, size tokens, logical properties), which is why they can share a capture.
- **Forced colours are those Chromium emulates**, with its default palette. A contrast theme of Windows was not captured.
- **Chromium on Linux only.** The baselines say nothing about Firefox, WebKit or Safari. The behaviour tests run in Firefox and WebKit every night; the real Safari gate is [#142](https://github.com/fluentcms/FluentCMS.Components/issues/142).
- **The fonts are those of the CI runner**, since the library ships no font: DejaVu Sans for text and Liberation Mono for code. A page drawn with Segoe UI or San Francisco has other widths. The reflow tests, not the baselines, cover that.
- **The screens are captured as they open.** A filtered list, an entry in another locale, a dirty form and the answer to an action have no baseline; the behaviour tests of the screens cover them.
- **Native pickers are not captured**: the list of a `select` and the calendar of a date field are drawn by the browser outside the page.
- **A demo that scrolls shows its first part only**, and a component page is captured in a window as tall as the page, so that the sticky header of the gallery is never over a demo. The `window` captures of the shells are taken in the real window.
- **Motion is not captured.** Animations are taken to their end, and the page is opened with reduced motion.
- **No wider matrix runs at night.** Each appearance alone, or each engine, would multiply the images a maintainer has to look at, for faults the three appearances and the nightly behaviour tests already catch.

## What keeps a capture the same

- **The browser** is the Chromium build of the Playwright package, pinned in `Directory.Packages.props`, started with `--disable-lcd-text`, `--font-render-hinting=none` and `--disable-skia-runtime-opts` so that two runners draw text and edges the same way.
- **The environment is recorded.** `Baselines/environment.json` holds the system, the build of the browser and the fonts the browser found for the two font stacks. `InventoryTests.BaselinesWereTakenInThisEnvironment` fails with both records when a run is in another environment, so a changed runner is told apart from a changed component.
- **The window** is fixed, at a device pixel ratio of 1, with the locale `en-US`.
- **The sample data** is fixed: `SampleContent.Now` is a constant, and no page reads the clock.
- **A capture starts on a whole pixel.** Text above a demo wraps by fractions of a pixel, and the browser draws an edge that starts at a fraction differently. Before a demo or the control of a state is captured, the main region is moved by the fraction that is left, so a line added above a demo does not change its capture.
- **Focus** is nowhere: where the page is interactive the capture waits for the router to give focus to the heading, and takes it away. The caret is hidden. In forced colours the browser gives the caret its colour back, so an overlay that opens on a field is captured with a caret that does not blink.
- **Readiness** is checked before anything is compared: the response, the render mode and, where the page is interactive, that it has become so; the heading of the route; the theme, density, direction, forced colours and width asked for; the fonts and the images loaded. Then the window is captured until two captures in a row are the same.
- **A capture of one flat colour is refused** when a baseline is made, so an empty frame cannot become a baseline.

A pixel differs when one of its channels is more than 4 of 255 from the baseline, and a capture fails when more than 30 of its pixels differ or when its size changed. Both numbers come from what two runners of CI did with the same commit: about one capture of thirty was a level or two apart at a few edges, and in the 320 pixel window, where edges lie at fractions of a pixel, a few captures had up to ten pixels at a rounded corner that were further apart. A step of four cannot be seen, and thirty pixels are a square of five by six: a change of a token or of a rule moves hundreds. The job log names the processor of the run.

## Running

CI runs the job **Visual baselines (Chromium)** on every pull request, on `ubuntu-24.04`. It runs the namespace `FluentCMS.Components.Browser.Visual` with `FLUENTCMS_VISUAL=compare`, then checks that the committed baselines and the captures of the run are the same set of files, so a baseline that nothing captures any more fails too.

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

The message of a failed row names each capture that differs, the number of pixels and the furthest one. The job uploads the artifact **visual-baselines**:

- `failed/` holds three images for each capture that differs: `.expected.png` (the baseline), `.actual.png` (this run) and `.diff.png`, which is the capture in grey with every pixel that differs in red, and in magenta where the two images are not the same size.
- `actual/` holds every capture of the run in the layout of the baselines folder.

```powershell
gh run download <run id> --name visual-baselines --dir artifacts/visual-ci
```

Then decide:

1. **The change was not meant.** Fix the code. The baselines stay.
2. **The change was meant.** Replace the baselines with the captures of the run, and commit them in the same pull request as the change:

   ```powershell
   Remove-Item -Recurse tests/FluentCMS.Components.Browser/Visual/Baselines
   Copy-Item -Recurse artifacts/visual-ci/actual tests/FluentCMS.Components.Browser/Visual/Baselines
   ```

   Baselines are never taken on a developer's machine: only the captures of the CI job are committed.
3. **Every capture differs and the code did not change.** The environment did: `BaselinesWereTakenInThisEnvironment` says what. Retake all baselines the same way in a pull request of their own, with nothing else in it.

A new page, demo or state has no baseline yet, so its first run fails with "no baseline". Its captures come from the same artifact.

## Who reviews a baseline

The maintainer who merges the pull request. A changed baseline is reviewed like changed code: the maintainer opens the `diff` and `actual` images of the failed run that the new baselines came from, or the image diff of the pull request on GitHub, and confirms that each changed image is the change the pull request describes and nothing more. A pull request that changes baselines says in its description which captures changed and why. A baseline is not accepted to make a job green.

## Checking that the check fails

`tests/FluentCMS.Components.Browser/Samples/VisualFaultTests.cs` puts the comparison in front of the faults it must catch, in every run: a colour 8 of 255 away fails and leaves the three images, the same capture and a difference within the tolerance pass, another size fails, a capture with no baseline fails, and a capture of one flat colour does not become a baseline.

To see the whole job fail, change a token or a rule on a branch that is thrown away, push it, and start the CI workflow on it from the Actions tab. The visual job fails on the routes that show the change, and its artifact holds the difference. [#97](https://github.com/fluentcms/FluentCMS.Components/issues/97) records the first such run.
