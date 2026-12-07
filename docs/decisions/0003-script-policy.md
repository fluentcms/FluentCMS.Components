# 0003. Script policy

Status: accepted, 27 November 2026.

## Context

Section 4.3 of the [implementation plan](../planning/implementation-plan.md) proposes one script for the library, which adds only what HTML lacks, and a spike that sets which native features the script has to cover. The design system under `design/system/` was drawn before that spike. It leans on recent platform features (anchor positioning, invoker commands, interest invokers, `closedby`, `::details-content`, `light-dark()`), and it had only been seen in Chromium. Its page scripts stand in for the library's script, and some of their fallbacks were written without a browser that needed them.

This record holds the result of the spike (issue 28) and the policy that follows from it. The target browsers are the last two versions of Chrome, Edge, Firefox and Safari.

### What was run

Every probe ran against the design system pages, served over HTTP from `design/`, on Windows 11.

| Engine | Build | What it is |
| --- | --- | --- |
| Chromium | Chrome 158.0.8127.38 | The Chrome installed on the test machine. |
| Chromium | Edge 158.0.4370.45 | The Edge installed on the test machine. |
| Chromium | Chrome for Testing 159.0.8154.6 | The build that Playwright 1.65 brings. Chrome 159 was the stable version on the day of the test. |
| Chromium | Chromium 156.0.8078.4 and 153.0.8010.12 | The builds of Playwright 1.64 and 1.63, older than the target, to see since when a feature holds. |
| Firefox | Firefox 161.0 and 160.0.1 | The release builds of Mozilla, the two newest versions on the day of the test, driven over WebDriver BiDi. |
| Firefox | Firefox 159.0, 157.0 and 155.0 | The builds of Playwright 1.65, 1.64 and 1.63, older than the target. |
| WebKit | WebKit builds that report Safari 27.2 (two revisions) and Safari 26.6 | The WebKit builds for Windows of Playwright 1.65, 1.64 and 1.63. |

Four kinds of probe were used:

1. **Detection**: `CSS.supports()` and a property check on a prototype, for every feature, in every build.
2. **Interaction**: a real pointer and a real keyboard on the live examples of `actions-overlays.html`, `forms.html`, `layout-navigation.html` and the settings screen. Each overlay was opened, moved through, closed with Esc, closed with a click outside, and the element with focus was read after each step. Places and sizes were measured, also with the trigger at the bottom of the view and after scrolling.
3. **The same interaction with the page script removed**, to see what the browser does alone.
4. **A sweep of every page and reference screen** at 1280 by 800: console errors, sideways scroll, and the size of every element with an `fl-` class, compared with Chrome. The 69 colour tokens were painted on a canvas in both themes and compared as well.

### What could not be checked

- **Real Safari.** It needs a Mac, and the test machine runs Windows. The WebKit builds above share the engine with Safari but not the platform layer of Apple. Two differences were seen and belong to the build, not to Safari as documented: it has no `date`, `time` or `datetime-local` input (the type falls back to `text`), and it does not know `overscroll-behavior`. Everything in the WebKit column below is therefore "seen in a WebKit build", never "seen in Safari".
- **Safari on iOS and iPadOS, Chrome and Firefox on Android, and any touch input.** The tooltip, the menus and the native date and time pickers behave differently under touch.
- **Screen readers.** Focus was read from the page; what NVDA or VoiceOver announce was not heard.
- **The pickers of the native date and time inputs.** They are drawn by the browser outside the page, and the browsers ran without a window.
- **Entry transitions in Firefox 160 and 161.** The release builds ran with reduced motion, where the duration tokens are zero. The transitions were seen in the Firefox 159 and 157 builds.
- **Forced colours and print.** They are not part of this spike.

## What was seen

### Feature by browser

"Yes" means that the feature was seen working on the design system page that uses it, in every build of the column heading. The older builds are named only where they differ.

| Feature | Used by | Chromium 158 and 159 | Firefox 160 and 161 | WebKit 26.6 and 27.2 |
| --- | --- | --- | --- | --- |
| `<dialog>` with `showModal()`: modal, the page behind it inert, Esc closes | Dialog, drawer, command palette, drawer of the narrow app shell | Yes | Yes | Yes |
| Focus on open goes to the control with `autofocus` | The same | Yes | Yes | Yes |
| Focus goes back to the opener on close | The same, and menu and popover | Yes | Yes | Only after a keyboard opening. After a pointer opening, focus falls to the `<body>` (see below). |
| `closedby="any"`: a click on the backdrop closes; a dialog without it stays | Dialog, drawer, command palette, drawer of the app shell | Yes | Yes | Yes |
| Invoker commands: `command="show-modal"` and `command="close"` with `commandfor` | The same | Yes | Yes | Yes |
| `popover` (auto) with `popovertarget` and `popovertargetaction="hide"`: light dismiss, Esc | Menu, popover, split button | Yes | Yes | Yes |
| `popover="manual"` | Toast region, list of the combobox | Yes | Yes | Yes |
| `popover="hint"`: a hint that opens leaves an open menu open | Tooltip | Yes | Yes | Yes |
| Interest invokers: `interestfor` | Tooltip | Yes | **No** | **No** |
| Anchor positioning with the implicit anchor (from `popovertarget`, from `showPopover({ source })`, from `interestfor`), `position-area` and `position-try-fallbacks` | Menu, popover, tooltip | Yes | Yes | Yes |
| `anchor-name`, `position-anchor`, `anchor()`, `anchor-size()` and `anchor-scope` | Combobox | Yes | Yes | Yes |
| `::details-content`, as a grid item and as `display: contents` | Disclosure, with and without actions | Yes | Yes | Yes |
| `<details name>`: one open at a time | Disclosure | Yes | Yes | Yes |
| Scroll-driven animation: `animation-timeline: scroll()` | Fade of the tabs | Yes | Yes. Firefox 159 has it; 157 and 155 do not. | Yes |
| `light-dark()`, `color-scheme` and `color-mix(in oklab, …)` | Tokens | Yes | Yes. All 69 colour tokens paint as in Chrome, in both themes. | Yes. The same. |
| `@layer`, native nesting, `:has()`, container queries | Every stylesheet | Yes | Yes | Yes |
| `1lh` | Alert, checkbox, field, menu, radio group, switch, text area, toast, timeline | Yes | Yes | Yes |
| `:dir()` | Icon, disclosure, drawer, navigation, number input, progress, tabs, tree | Yes | Yes | Yes |
| `field-sizing: content` | Text area that grows | Yes | Yes | Yes |
| `@starting-style` and entry transitions | Dialog, drawer, menu, popover, tooltip, toast, command palette | Yes | Yes, in the 159 and 157 builds (see "What could not be checked") | Yes |
| Exit transitions: `overlay`, and `display` with `allow-discrete` | The same | Yes | **No** | **No** |
| First baseline of a `<textarea>` in a grid | Horizontal field | Yes | Yes | Yes |
| A floated `<legend>` as a grid item of its `<fieldset>` | Field around a group of controls | Yes | Yes | **No**: the legend keeps its place above the grid (see below). |
| Native `date`, `time` and `datetime-local` inputs in the box of the text input | Date input, time input | Yes, with the icon of the library on the button | Yes, with the buttons that Firefox draws | Not seen: the build has no such inputs |
| `overscroll-behavior: contain` | Lists inside overlays | Yes | Yes | Not in the build; Safari is documented to have it |
| `text-wrap: balance`, `100dvh` and `100svh`, `100vi` and `100vb`, `scrollbar-width`, `content-visibility`, `mask` without a prefix, `resize: block`, `rotate` and `translate` as properties | Several | Yes | Yes | Yes. `resize: block` is reported as known, but the build draws no handle. |

Details that the table cannot hold:

- **Placement.** A menu opens 4 px under its button and in line with its start edge, a menu with `--end` in line with its end edge, a tooltip centred over its control or on the side that its modifier names, and the list of the combobox under its box and as wide as it. With the trigger at the bottom of the view the menu and the list of the combobox flip to the other side, and both follow their trigger when the page scrolls. The numbers were the same in every build, within 2 px.
- **Baseline.** The baseline of the label lies 16 px under the top of its control for a text input and for a text area alike, in Firefox and in WebKit; in Chromium the two figures are 16.7 and 16.3 px.
- **Text area.** A text area with `fl-textarea--auto` grew from 73 to 174 px for eight lines, in every build, and did not scroll inside.
- **Date and time inputs in Firefox.** The box, the type, the three sizes and the states hold. Firefox draws its own calendar button and its own clock button, in its own colour; `::-webkit-calendar-picker-indicator` does not reach them.
- **Layout.** The sweep found no sideways scroll and no console error on any page, in any build. In Firefox 160 and 161 no element differs from Chrome in height, apart from text that wraps one line earlier or later; widths differ by 2 to 6 px where a label is set in the medium weight, which Firefox draws as regular on Windows while Chrome and WebKit draw it as semibold. In both WebKit builds one thing differs: the field on a `<fieldset>`.
- **The legend of a field in WebKit.** `field.css` floats the `<legend>` so that it lays out as a grid item of the `<fieldset>`. Chromium and Firefox do that. WebKit drops the float of a grid item, so the legend stays the legend of the fieldset and sits above the grid. A stacked field loses the 6 px between its label and its control. A horizontal field shows its label on a line of its own, and the control starts one line lower, level with the help text and not with the label.

### Without the feature

A feature has a row here when a build of a target browser lacks it. The middle column is what the reader gets with the page script removed.

| Feature | Missing in | What the reader gets without script | Verdict |
| --- | --- | --- | --- |
| `interestfor` | Firefox, WebKit | No tooltip appears, on hover or on focus. The control keeps its name, since `aria-label` carries it, but a shortcut that only the tooltip shows is lost. With the stand-in script of the page the tooltip opens on hover and on keyboard focus, closes on leave, blur, click and Esc, and sits where Chromium puts it, because `showPopover({ source })` sets the implicit anchor in every engine. | Degraded but usable. The script covers it. |
| Focus back to the opener after a pointer opening | WebKit | A click does not give focus to a button in WebKit, so the browser has no opener to return to, and focus lands on `<body>` when a dialog, a drawer, a menu or a popover closes. The next Tab goes on from the place of the overlay in the document, not from the opener: for a menu or a popover that follows its button that is the next control, and for a dialog it is wherever its markup lies. After a keyboard opening focus returns as elsewhere. | Degraded a little: nothing is lost, but the rule of the plan, focus back on the opener, does not hold. The script covers it. |
| Exit transitions | Firefox, WebKit | An overlay that closes disappears at once. Opening still fades and rises. Nothing is left on the screen and nothing jumps. | A working fallback. No script. |
| Scroll-driven animation | Firefox 157 and older, which are outside the target | The list of tabs has no fade at the end that hides tabs. It still scrolls, and a tab that takes focus scrolls into view. | Degraded but usable. No script. |
| The button of a native date or time input | Firefox | Firefox shows its own button in place of the icon of the library. | A working fallback. No script. |
| A floated `<legend>` as a grid item | WebKit | The label of a field on a `<fieldset>` sits above the grid, as described above. Every control is in its place and has its name. | Degraded in look only. No script: the markup or the rule of the field changes in a later issue. |
| Native date and time inputs | The WebKit build for Windows only | A text box that shows the value as `2026-11-24`. It says nothing about Safari. | Not a verdict on a target browser. |

No build of a target browser lacked anchor positioning, invoker commands, `closedby`, `popover="hint"`, `::details-content`, `<details name>` or `field-sizing`. The fallbacks that the design system wrote for them were therefore never seen at work: the `@supports (position-area: …)` branch in the menu, the popover and the tooltip, which lets the browser centre the popover in the view, and the click handlers for `commandfor` and `closedby` in the page scripts.

### With no script at all

With the page scripts removed, in every engine: a dialog and a drawer open from their button, hold focus, close with Esc, with a click on the backdrop and with their close button, and give focus back, in WebKit after a keyboard opening only; a menu and a popover open, sit at their button, and close with Esc and with a click outside; a disclosure opens and closes, and a named group keeps one open. What is lost is what HTML does not have: the arrow keys and the first focus of a menu, the state of `aria-expanded`, the shortcut of the command palette, the toasts, and, by their markup, the tabs, the tree and the combobox.

### One fault that every engine shares

A modal dialog makes everything outside it inert, and that includes a popover in the top layer. The toast region is such a popover. It is drawn over the backdrop of a dialog, as intended, but a toast in it cannot be pressed while the dialog is open: a click on its Undo button went to the dialog, and closed it where the dialog has `closedby="any"`. This is the behaviour of the platform, seen alike in Chromium, Firefox and WebKit. It is listed under the consequences, since the script places the region.

## Decision

### The policy

1. **One script.** It is a JavaScript initializer of the package (`FluentCMS.Components.lib.module.js`), which Blazor loads in every render mode with no setup by the host. It enhances the HTML that is already on the page, found by `data-fl-*` attributes and by the native attributes below, and it works again after an enhanced navigation. Where it can, it listens on the document and finds its component from the target of the event, so that markup added later needs no setup of its own.
2. **The native attribute is the contract.** A component renders `command` and `commandfor`, `popovertarget`, `popover`, `closedby`, `interestfor`, `autofocus` and `name` on a `<details>`, and the browser acts on them. The script never does again what every target browser does.
3. **It adds only what HTML lacks.** That is two short lists: what a target browser lacks today, and what no browser offers. Both are below, each item tied to its component.
4. **A fallback is tested on the feature, never on the name of the browser.** The check is a property on a prototype (`'interestForElement' in HTMLButtonElement.prototype`) or `CSS.supports()`. A fallback enters the script only for a feature that was seen missing in a target browser, and it leaves when the last two versions of every target browser have the feature.
5. **No call from .NET per interaction.** In the interactive modes .NET state is the source of truth, and the script reports a change through a DOM event that the component listens to. There is no synchronous interop, which exists in WebAssembly only.
6. **No inline script and no injected style**, so that the library runs under a content security policy that allows scripts from the site alone.

### What the script does not cover

These are native in every build that was run, and the script holds no code for them:

- Opening and closing a dialog or a drawer from a button, modality, keeping focus inside, Esc, and the click on the backdrop.
- Opening and closing a menu or a popover from its button, light dismiss and Esc.
- The place of a menu, a popover, a tooltip and the list of a combobox, and their flip at the edge of the view.
- Showing and hiding the content of a disclosure, and one open at a time in a named group.
- The theme, the growth of a text area, and the fade of the tabs.

Two items of section 4.3 of the plan leave the script for this reason: "placement of a popover where the browser has no anchor positioning" and "the dismissal rules of overlays". The click handlers for `commandfor` and `closedby` in the page scripts of the design system are not carried into the library.

### What the script covers because a target browser lacks it

| Component | What the script adds | Until |
| --- | --- | --- |
| `FlTooltip` | Where `interestfor` is missing: shows the tooltip of a control when it is pointed at or takes focus from the keyboard, and hides it on leave, blur, press and Esc. It opens it with `showPopover({ source })`, so the stylesheet places it. | Firefox and Safari have interest invokers. |
| `FlDialog`, `FlDrawer`, `FlCommandPalette`, the drawer of `FlAppShell`, `FlMenu`, `FlPopover` | Focus back to the opener when the browser left it on `<body>`. The opener is the `source` of the `toggle` event, which every engine reports. This covers the pointer opening in WebKit, and the rule of section 5 of the plan for an opener or an overlay that is removed while open. The focus ring shows only when the overlay was closed from the keyboard, as `:focus-visible` decides. | A real Safari shows that it is not needed there. |

### What the script covers because no browser has it

| Component | What the script adds |
| --- | --- |
| `FlMenu`, `FlSplitButton` | `aria-expanded` on the button, from the `toggle` event. Focus on the first item on open. Arrow up and down, Home and End between the items, and a typed letter. Arrow down on the button opens. Tab closes. A press on an item closes the menu; on a checkbox or radio item it sets `aria-checked` and the menu stays. |
| `FlPopover` | `aria-expanded` on the button, from the `toggle` event. |
| `FlTabs` | Roving `tabindex`, the arrow keys in the direction of the text, Home and End, the selection that follows focus, and the panel that shows. |
| `FlTree` | Roving `tabindex`, the arrow keys, Home and End, opening and closing a branch, and selection. |
| `FlTable` | Focus that moves between rows with the arrow keys, Space that selects the row, and the mixed state of the checkbox in the header. |
| `FlCombobox` | Opening and closing the list as a manual popover, the active option under the arrow keys with `aria-activedescendant`, Enter, Esc and Backspace, keeping focus in the input when the list is pressed, and closing when focus leaves. |
| `FlCommandPalette` | The shortcut that opens it, the active option under the arrow keys, and Enter. |
| `FlToastRegion` | Showing the region as a manual popover, showing it again when a dialog opens after it so that it stays on top, and the time of a toast, which stops while it is pointed at or holds focus. |
| `FlNumberInput` | The two step buttons, which call `stepUp()` and `stepDown()` and are disabled at the limits. |
| `FlSlider` | In static rendering, the value beside the range follows the thumb, and a value text rendered for the old value is dropped. |
| `FlFileDropZone` | `data-fl-dragover` while files are held over the area. |
| `FlSortableList` | The move buttons, the handle that lifts an item for the arrow keys and Esc, and the words for the live region. |
| `FlAppShell`, `FlNavigation` | The sidebar as a rail, a group that opens the sidebar when it is opened in the rail, and closing the drawer when the window grows wide. |
| `FlBreadcrumb` | Showing the levels that a long trail left out, and focus on the first of them. |
| `FlCheckbox` | The `indeterminate` property, which has no attribute. |
| Search field (a pattern) | The clear action, and the shortcut that brings focus to the global search. |

For the Interactive components (table, combobox, tree, file drop zone, sortable list, command palette, toasts) the script owns the keys, the focus and the attributes that must change at once; the data, the filter and the selection stay in .NET, as point 5 of the policy says. Where exactly that line runs is settled in the issue of each component.

### What is accepted without script

- An overlay closes without an exit transition in Firefox and in WebKit. The stylesheet already asks for it, so it arrives by itself when those browsers implement what Chromium has.
- The tabs have no fade in a Firefox older than 159.
- The parts of a native date or time input that the stylesheet cannot reach are drawn by the browser.

## Consequences

- The script is smaller than section 4.3 expected. It holds no positioning code, no dismissal code and no stand-in for the dialog, which were the parts most likely to go wrong.
- The tooltip and the focus return run different code in Chromium than in Firefox and WebKit. Their browser tests have to run in all three engines, and the nightly run of section 7 of the plan is where a regression would otherwise hide for a day. These two tests are candidates for every pull request.
- The library depends on the last two versions for real. A browser from before these features loses the placement of every overlay, the commands of every dialog and the light dismiss of `closedby` at once, and the script will not catch it. The guide for hosts has to say so.
- The two fallbacks have an end. When Firefox and Safari ship interest invokers, the tooltip code is deleted, and the "Until" column above is what to check at each release.
- Section 4.3 of the plan still lists the two items that this record removes. The plan is to be brought in line when it is next edited; until then this record is the newer word.
- **A pass in real Safari is owed**, on macOS and on iOS, before the overlays are called done in milestone C3. It has to look at: the native date and time inputs and the icon of their button, focus after an overlay closes, `overscroll-behavior` in the lists of overlays, the handle of a text area, the tooltip under touch, and the place of an anchored popover while the on-screen keyboard is up.
- **A toast under a modal dialog cannot be pressed**, in any browser. The issue of `FlToastRegion` has to settle it, for example by moving the region into the dialog that is open, and the "showing it again" item above changes with that choice.
- **The field on a `<fieldset>` needs another way to place its legend** before `FlField` is built in milestone C1, since no rule on the legend alone was found that holds in all three engines. A wrapper inside the fieldset, or a group with `aria-labelledby`, are the two candidates.
- The pickers of the native date and time inputs, and what a screen reader says in each overlay, remain for the pass by hand of section 7.

## Update: the field around a group, and the medium weight

Issue 42 settled the two points of this record that touch the stylesheet.

- **The candidate taken is the group with `aria-labelledby`.** A field around a group of controls is `<div class="fl-field" role="group" aria-labelledby aria-describedby>`, and its label is a `<div class="fl-field__label">` with an `id`. There is no `<fieldset>` and no `<legend>`. Around radios the role is `radiogroup`, which also takes `aria-required` and `aria-invalid`, and the `fl-radio-group` inside carries no role, so that the group is announced once.
- **Why not the wrapper inside the fieldset.** The wrapper keeps the `<legend>`, which each engine lays out by rules of its own, and it gives the field two shapes: the grid on the `<div>` for one control, and the same grid one level down for a group. With the role, one grid serves both forms and the label is a grid item like any other child. The float and the resets for the fieldset left `field.css`.
- **What is lost** is `<fieldset disabled>`. A component disables each control of its group.
- **What was seen.** In Chromium 159 the new markup and the new rules draw every page as before, to the pixel: 257 pictures of fields and of whole sections are the same, and none of the 77,346 boxes that were measured moved. The pages differ only where their words changed. In the Firefox 159 build and in the WebKit build that reports Safari 27.2, each of the 32 fields on a group lies within 1 px of Chromium, stacked and horizontal, at 1280 and at 320 px, in dark, compact and right to left. What remains is the baseline of the label of a horizontal field, 0.7 to 0.9 px higher than in Chromium, as for every horizontal field. The row "A floated `<legend>` as a grid item" of the two tables above describes the stylesheet as it was.
- **The medium weight is 600.** No engine draws a medium of its own with the system stack on Windows, so `--fl-font-weight-medium` is now the same number as the semibold. The text of a label in that weight is 100.27 px wide in Chromium, 100.13 px in Firefox and 100.25 px in the WebKit build; before, Firefox drew it 96.77 px wide. A host that serves a typeface with a true medium sets the token to 500.
- **Not seen**: real Safari, and what a screen reader says for the group.

## Update: the checked state of a menu

[Record 0007](0007-menu-keys-and-checked-state.md) replaces one line of the table "What the script covers because no browser has it". For `FlMenu` the script does not set `aria-checked`: whoever rendered the attribute owns it, which is the host in an interactive mode and the server in static rendering. The menu still stays open after a press on a checkbox or radio item that is a plain button. The same record holds the keys of the menu and the rule for a disabled first item.

## Update: the tooltip and the popover

Issue 90 built `FlPopover` and `FlTooltip` on this record and on [record 0006](0006-overlay-contract.md). The popover needed no new script: `aria-expanded`, focus back and a bound state were there. The tooltip is the first component whose code path depends on a feature, and this is what was seen of each path, on Windows 11.

| Engine | Build | Path |
| --- | --- | --- |
| Chromium | 156.0.8078.4 (Playwright 1.64.1) and Chrome 158.0.8127.38 | Native: interest invokers |
| Firefox | 157.0 (Playwright 1.64.1) | Fallback: the script |
| WebKit | The build for Windows that reports Safari 27.2. It is not Safari. | Fallback: the script |

### What holds on both paths

- The control names the tooltip with `interestfor` and lists it in `aria-describedby`. Both are in the markup that .NET renders, and the script writes no attribute on the control, so the description is the same before the script runs, with no script, and whether the tooltip shows or not. Chromium adds no description of its own for `interestfor`: a control whose tooltip only repeats its name leaves `aria-describedby` out and has no description in the accessibility tree.
- The tooltip shows about half a second after the control is pointed at, and when the control takes focus from the keyboard. It hides when the pointer leaves, and stays while the pointer is on the tooltip itself. It hides when focus leaves.
- A tooltip is a `popover="hint"`. It lies over an open popover or a modal dialog and leaves it open; a popover that opens closes it, so the tooltip on the button of a popover goes when the popover opens. One tooltip shows at a time. A disabled control shows none.
- The stylesheet places it. The script shows it with `showPopover({ source })`, which gives the same implicit anchor as `interestfor`, so each placement and its flip at the edge of the view measure the same on both paths, in both directions.
- A tooltip goes when its control leaves the page.

### Where the paths differ

| Case | Native (Chromium 156, Chrome 158) | Fallback (the script) |
| --- | --- | --- |
| Escape while a tooltip shows over a popover or a dialog | The tooltip and the layer under it close with the one key. The browser takes its interest back at the key, and the key still reaches the layer. | The tooltip is the popover on top, and the browser closes it alone. The layer stays for the next Escape. |
| The control is used | The tooltip stays until the pointer or the focus leaves. | The tooltip hides, as the table above says, and does not come back while the pointer rests on the control. |
| The control is disabled while its tooltip shows | The tooltip stays until focus leaves. | The tooltip hides. |
| A touch | Not seen. | No tooltip: the script ignores a pointer of the touch kind. |

The script holds no code for Escape on either path. It is the browser's in every engine, and the first row is therefore two behaviours of browsers and not a fault of the fallback. If the one-key close is not wanted in a dialog, the place to change it is a decision of its own, since it means handling a key that the browser handles.

### What the script adds beyond the first table

- **A layer that closes closes the tooltips inside it**, on both paths. A dialog that closes takes a tooltip inside it out of sight at once, but a tooltip that Chromium showed itself stayed open there and showed again, unasked, when the dialog next opened. This was seen with the tooltip on the close button of a dialog.
- **An enhanced navigation closes every tooltip**, on both paths, since it keeps the nodes and a tooltip would stay over a page that changed.
- **The same controls on both paths.** The fallback serves a `<button>`, an `<a>` and an `<area>` that carry `interestfor`, which are the elements an interest invoker may be. Any other element with the attribute shows no tooltip on either path.
- **The delay.** The fallback waits 500 ms before it shows a tooltip for the pointer and before it hides one, which is what Chromium does with no `interest-delay` set. Keyboard focus shows it at once.

### Still owed in real Safari

No Apple hardware was at hand, so none of this was run. It joins the pass of the consequences above (issue 93):

1. macOS Safari, pointer: a tooltip shows on hover and hides on leave, and stays while the pointer is on it.
2. macOS Safari, keyboard: with "Press Tab to highlight each item" on, a tooltip shows when its button takes focus and hides on blur and on Escape.
3. macOS Safari: Escape with a tooltip over a popover and over a dialog closes the tooltip alone.
4. iOS and iPadOS Safari, touch: a tap on a button with a tooltip runs the button and shows no tooltip that stays; a long press shows none and brings up no callout that hides the button's action.
5. iOS and iPadOS Safari with a hardware keyboard: focus shows the tooltip.
6. iOS and iPadOS Safari, on-screen keyboard: a popover that holds a text field, opened near the bottom of the view, stays against its button and inside the visible area while the keyboard is up, and its field is not covered.
7. iOS and iPadOS Safari: the placements and their flips at the edges of the view, in both directions, and at 320 CSS pixels.
8. Both: whether Safari has interest invokers by then. If it has, the fallback is not what runs there, and rows 1 to 5 describe the browser.

## Update: the toasts

[Record 0008](0008-toasts.md) settles the toast under a modal dialog and replaces the line for `FlToastRegion` in the table "What the script covers because no browser has it". The script shows the region as a manual popover and keeps it shown, moves it into the modal dialog that is open and back to its place when that dialog closes, and gives focus back when a toast that held it leaves. It does not time a toast: the time, and what stops it, are the service's in .NET.

## Update: the pass in real Safari

Issue 93 ended the engineering work of milestone C3 without the pass in real Safari that this record and [record 0006](0006-overlay-contract.md) owe, since no Apple hardware was at hand. The pass is [issue 142](https://github.com/fluentcms/FluentCMS.Components/issues/142). It lists every case as not run: the six of the consequences above, the eight of "Still owed in real Safari", and the manual cases of records 0006, 0007 and 0008. Where this record names issue 93 for that pass, read issue 142. No run of a WebKit build on Windows or Linux counts for it.

The pass was postponed on 30 November 2026 to milestone C6: it is owed before `1.0.0`, and milestone C3 no longer waits for it ([plan, section 7](../planning/implementation-plan.md#7-testing)). Until it is run, nothing in this record is a Safari result.

## Update: the file drop zone

[Record 0009](0009-file-drop-zone.md) adds to the line for `FlFileDropZone` in the table "What the script covers because no browser has it". The script sets `data-fl-dragover` only for a drag that carries files, over a zone that is not disabled. It also keeps focus in the zone when the component takes away the element that had it: the input that took a choice, or the button of a file that was removed. It reads, sends and refuses no file.

## Update: the checkbox grid

[Record 0020](0020-checkbox-grid.md) adds a line to the table "What the script covers because no browser has it". For `FlCheckboxGrid`, the script ticks the boxes of a row or a column, shows the boxes that tick all and keeps their mixed state, puts the boxes back as .NET has them after each proposal, and cancels the click of a locked box, which keeps its focus with `aria-disabled`.

## Update: a file drop zone with a trigger

[Record 0021](0021-a-zone-without-its-area.md) adds to the line for `FlFileDropZone`: a click in the trigger of a zone opens the dialog of its input, in the click of the user, and `data-fl-file-drag` is on the root of the page while files are held over it, for the area of `AreaOnDrag`. After a removal in a `FlFileList` on its own, focus goes to the file in that place or to the last one. There is still no call from .NET.
