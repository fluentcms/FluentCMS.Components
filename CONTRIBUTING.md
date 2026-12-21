# Contributing

Thank you for helping. This page says how work is done in this repository. The [implementation plan](docs/planning/implementation-plan.md) says what the library is and what comes next.

## Working rules

These are the rules of FluentCMS, kept here so that one habit serves both repositories.

1. **An issue first.** Every change starts from an issue that says what is wanted and when it is done. A small fix, such as a typo, may skip it.
2. **A branch per issue**, cut from `main` and named `<issue>-<slug>`, for example `29-scaffolding`. Nobody commits to `main` directly.
3. **A pull request into `main`.** Its description says what changed and why, and ends with `Closes #<issue>` so that the issue closes when the pull request merges. A pull request serves one issue.
4. **Short, imperative titles** for commits and pull requests: "Add the button", "Fix focus return in the dialog". No full stop, and no prefix such as `feat:`.
5. **Decision records.** A choice that is costly to reverse, or that a later reader would ask about, is written in [docs/decisions](docs/decisions/README.md) as a short record with a context, a decision and its consequences. A record is not edited to change history: a new record replaces it, and the old one says so.
6. **Tests with behaviour.** A change in behaviour comes with a test that fails without it. The rules for a component are in section 11 of the plan.
7. **No new dependency without saying so.** The library's only runtime package dependency is `Microsoft.AspNetCore.Components.Web`. Its public API analyzer runs at build time and is not shipped. A change that needs another package says so in its issue first.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Nothing else is needed to build the library.

```powershell
dotnet build
```

The build treats every warning as an error and runs the trim and AOT analyzers, so it must pass with no warning.

The build also joins the stylesheet files under `src/FluentCMS.Components/Styles/` into `wwwroot/fluentcms-components.css`. That file is generated and not committed: edit the source files, never the joined one.

Packages are restored from nuget.org only (`nuget.config`). The library requires the oldest patch of `Microsoft.AspNetCore.Components.Web` with no known security advisory, now 10.0.16, so it does not force a host onto a newer patch than it must. The gallery and tests use the current patch recorded in `Directory.Packages.props`. The library's own release version comes from the tag.

## Public API

When adding a public type or member to the library, add its signature to `src/FluentCMS.Components/PublicAPI.Unshipped.txt`, in sorted order. Include nullable annotations: `string` and `string?` are different contracts. `dotnet build` reports `RS0016` as an error if a public symbol is missing. `PublicAPI.Shipped.txt` holds the API frozen after the review before `1.0.0` ([api-review.md](docs/planning/api-review.md)); do not edit it to make a change pass. Removing or changing a shipped member is a breaking change: the build reports `RS0017`, and `dotnet pack` runs package validation, which fails on a break against the version named by `PackageValidationBaselineVersion` in the project file.

For a component change, follow [Implementing a Blazor component](docs/guides/implementing-a-blazor-component.md). It uses the merged `FlButton` to connect its markup and API to the gallery, tests and package checks. The visual and CSS rules remain in the design recipe below.

## The design system

The design system is static HTML under `design/system/`, with no build step. Its pages load the library's stylesheet files from `src/FluentCMS.Components/Styles/`, where the one copy of them lives. Serve the repository root over HTTP, because a browser does not load the icons from a `file://` page:

```powershell
python -m http.server 5600 --bind 127.0.0.1
```

Then open `http://localhost:5600/design/system/index.html`. The switches in the header set the theme, the density and the direction.

[design/README.md](design/README.md) lists what is in the folder, and [design/system/RECIPE.md](design/system/RECIPE.md) says how a component is drawn and written. The colour tokens are checked against WCAG AA with Node:

```powershell
node design/tools/contrast.mjs
```

`FlIcons` and the gallery's icon list are generated offline from the committed Lucide sprite. Run `node design/tools/generate-icons.mjs` after a sprite change, then `node --test design/tools/generate-icons.test.mjs` to check the naming rules and both generated files. The generator converts kebab-case to PascalCase (so a C# keyword such as `class` becomes `Class`) and prefixes a leading digit with `Icon`.

## The gallery

The gallery is the documentation of the library and the target of its browser tests. `gallery/Gallery` is the host, for static server-side rendering and interactive server mode. `gallery/Gallery.Client` holds the layout and the pages, and is the WebAssembly build.

```powershell
dotnet run --project gallery/Gallery
```

Then open `http://localhost:5610`.

### Addresses

- **The first part of an address is the render mode**: `/static/tokens`, `/server/tokens` and `/wasm/tokens` are the one page that declares `@page "/tokens"`. The host takes that part off as the base of the application (`Program.cs`), and `App.razor` sets the render mode from it. That is the only place where a mode is set: a page never names one, and the library never does. An address with no mode goes to the static one.
- **A link to another mode leaves the base**, so the browser loads a new document. Links inside the gallery are relative, with no slash in front (`tokens`, not `/tokens`), so they stay in the mode.
- **Theme, density and direction are in the query string**: `?theme=dark&density=compact&dir=rtl`, with `auto`, `light` or `dark`, `comfortable` or `compact`, and `ltr` or `rtl`. They become `data-fl-theme`, `data-fl-density` and `dir` on `<html>`. The switches in the header are links that change them, so they work with no script, and every link the gallery writes keeps them. A link to another page inside a page is a `<PageLink>` for that reason.
- **For a test**, `<main>` carries `data-render-mode` (`static`, `server` or `wasm`) and `data-interactive`, which turns to `true` once the page is interactive. On a page that brings its own shell, the shell carries them.

### Writing a page

A page is one file in `gallery/Gallery.Client/Pages` and one line in `GalleryPages.cs`, which is the list of pages in the header. Here is an abridged version of the existing Button page; choose an unused route for a new page.

```razor
@page "/button"
@using FluentCMS.Components

<GalleryPage Title="Button" Level="ComponentLevel.Static">
    <Lede>Starts an action, or goes somewhere when it is a link.</Lede>

    <Section Title="Variants">
        <Demo>
            <FlButton>Secondary</FlButton>
            <FlButton Variant="FlButtonVariant.Primary">Primary</FlButton>
        </Demo>
        <Example Code="@Variants" />
    </Section>

    <Section Title="Parameters">
        <ParameterTable>
            <ParameterRow Name="Variant" Type="FlButtonVariant" Default="Secondary">The weight of the button.</ParameterRow>
        </ParameterTable>
    </Section>
</GalleryPage>

@code {
    private const string Variants = """
        <FlButton>Secondary</FlButton>
        <FlButton Variant="FlButtonVariant.Primary">Primary</FlButton>
        """;
}
```

| Component | For |
| --- | --- |
| `GalleryPage` | The frame: the title, the level of a component, the list of sections |
| `Lede` | The sentence or two under the title |
| `Section` | One section; its title goes in the list of sections |
| `Demo` | A frame around library markup: `Column`, `Canvas`, `Scroll` |
| `Example` | The source of a demo, to be copied |
| `StateMatrix`, `StateRow` | The table of states: variants down, states across |
| `ParameterTable`, `ParameterRow` | The parameters of the component |
| `SpecTable`, `SpecRow` | The element, the ARIA attributes and keys, the classes and the tokens |
| `PageLink` | A link to another page of the gallery |

- **The component reference is generated from the pages.** A page of a component is also a file of [docs/components](docs/components/README.md), made from its `GalleryPage`, `Lede`, `Section`, `ParameterTable`, `SpecTable` and `Example`, and from the exceptions that the component's source throws. Keep what a reader of the reference needs in those: a demo and the markup around it are not part of it. A new component adds its page to `ReferencePages.cs` in `tests/FluentCMS.Components.Tests/Reference`. After a change to a page or a component, regenerate the files and commit them; a test, and the **Component reference** check, fail while they differ:

  ```powershell
  $env:FLUENTCMS_WRITE_REFERENCE = '1'; dotnet test --project tests/FluentCMS.Components.Tests --filter-class "*ComponentReferenceTests"
  ```

  The package carries the files in its `docs` folder, so they match the installed version.
- A page has no `@rendermode`, no inline `style` attribute and no inline script, so the gallery runs under the content security policy the library is made for.
- The gallery's own classes start with `gallery-` and are in `wwwroot/gallery.css`. The `fl-` prefix is the library's.
- What a page shows must hold in the three modes, in dark, in compact density, in right to left and at 320 pixels wide.
- A reference screen is a page that brings its own shell, so its line in `GalleryPages.cs` is marked `Bare`. [Reference screens](docs/guides/reference-screens.md) says what the dashboard, the content list, the entry editor and the settings share, and lists the parts that stand in for later components.

### The static site

```powershell
dotnet publish gallery/Gallery.Client -c Release -o artifacts/gallery
```

`artifacts/gallery/wwwroot` is then a static site that runs the gallery in WebAssembly alone, from `index.html`. The client tells the two cases apart by the base of the address: under the host it ends with a mode, such as `/wasm/`. So the static site must not be served from a folder named `static`, `server` or `wasm`.

The gallery is online at <https://components-gallery.fluentcms.com>, served by a Cloudflare Worker that has static assets and no script ([decision record 0023](docs/decisions/0023-gallery-on-a-cloudflare-worker.md)). It had `components.fluentcms.com` until the public site took that address ([decision record 0024](docs/decisions/0024-the-site-takes-the-address.md)). `gallery/wrangler.jsonc` describes it: the folder of the site, the custom domain, and `single-page-application` for an address that is no file, which answers `index.html` with 200, so the address of every page opens the application. The site is at the root of its domain, so `index.html` keeps `<base href="/" />`. A link from one page of the gallery to another is still relative, never one that starts with `/`, so that the site also works from a folder.

The **Gallery** workflow builds the site on every pull request and deploys nothing. Before it uploads anything, it serves the published files on the runner and runs the `PublishedStandalone` browser tests against them (see **The script**), so a site that fails them is never deployed. A push to `main`, or a manual run on `main`, builds it and deploys it with a pinned version of Wrangler. Only the deploy job runs in the repository's `gallery` environment, which may deploy from `main` alone and holds two secrets that no other job sees:

- `CLOUDFLARE_API_TOKEN`: an API token of the Cloudflare account that holds the `fluentcms.com` zone, with two permissions and nothing else: **Account · Workers Scripts · Edit** for that account, and **Zone · Workers Routes · Edit** for the `fluentcms.com` zone. The first deploy creates the Worker and attaches the domain; Cloudflare then creates the DNS record and the certificate itself.
- `CLOUDFLARE_ACCOUNT_ID`: the ID of that account.

A maintainer sets these up once. When the token is replaced, only the secret changes. The `workers.dev` address and the preview addresses of the Worker are off, so the gallery has one address.

## The script

`src/FluentCMS.Components/wwwroot/FluentCMS.Components.lib.module.js` is the package's JavaScript initializer. A Blazor host does not add a script tag for it. A plain HTML page can import `_content/FluentCMS.Components/FluentCMS.Components.lib.module.js` as an external module. The initializer enhances existing HTML; it does not select a render mode or restore focus across prerendering.

Start with the native element and its attributes. If a browser already performs the interaction, do not implement it again. Where an event suffices, listen on the document so that replacement markup and enhanced navigation do not require new listeners. Use `data-fl-*` for a library state that HTML cannot express. Prefer a bubbling native `input` or `change` event over a .NET call per interaction.

The first behaviours keep a popover trigger's `aria-expanded` in sync, set a checkbox's `indeterminate` property from `data-fl-indeterminate`, and operate the two step buttons of a number input. In the interactive number example, `data-fl-value` mirrors the bound model so a render can tell the initializer to recheck the limits. The live input remains the source of the number. If plain JavaScript assigns `.value` directly, dispatch a bubbling `input` event; a property assignment by itself raises no event and does not change the HTML attribute.

The tabs show where the line between the script and .NET runs when both change the same state. `FlTabs` renders jump links and every panel, so the page works with no script. The initializer adds `role`, `aria-selected`, `tabindex`, `hidden` and the panel's `aria-labelledby`, and never writes an attribute that the component renders. It shows a press at once and passes it on as a `click`; a press on the tab already shown goes no further, so .NET hears each change the user saw exactly once. In an interactive mode the component counts in `data-fl-tabs` the presses whose decision is complete, including a host that awaits it. Once that count reaches the number of presses the script sent, the script shows the panel marked `data-fl-selected`, and moves focus to it if focus is still in the list. A host that refuses a change therefore wins, and a late answer to an earlier press cannot draw an older tab back. After an enhanced navigation the initializer makes the tabs again from the server's markup.

The combobox draws the same line from the other side, since nearly all of its state is .NET's. `FlCombobox` renders the input, the list as a manual popover, every option and one hidden input for each chosen value, and keeps the options, the filter, the selection and the answers of a search. The initializer opens and closes the list, marks the active option with `data-fl-active` and names it in `aria-activedescendant`, and keeps focus in the input; it holds no value. `aria-expanded` follows the popover's `toggle` event, as on the button of a popover. A choice reaches .NET as a `click` on the option, and Backspace as a `click` on the last tag's button, so a pointer and a key take one path. The list says in `data-fl-query` which text it answers, and after typing the first option becomes active only once that is the text in the input. Without an interactive mode the component renders a native select or a group of checkboxes, and the script has nothing to do.

The tree keeps all of its state in .NET, because that state needs code. `FlTree` renders every role and state: what is open, selected, current, disabled or loading. The initializer owns only `tabindex` and focus. It moves focus with the keys at once, and asks .NET for each change of state with one `fltreerequest` event that names what is wanted, such as `expand:<id>` and never "toggle", so a key pressed twice before the answer cannot undo itself. When a render removes the item that has focus, the initializer puts focus on the nearest item above it that is left. Where no code runs, the component renders nested lists of links, and the initializer leaves them alone.

The overlays leave nearly everything to the browser, for a dialog, a drawer, a menu and a popover alike. Opening and closing from an invoker, modality, dismissal and focus back to the control that had it are the browser's, and work with no script. The initializer adds the opener where the browser falls short: after a press that gave the button no focus, when the opener is hidden, disabled or removed, and when an open overlay is taken out of the page. A component that owns the open state renders `data-fl-overlay-open` and hears `floverlaytoggle`, as a bound disclosure does under its own names. [Decision record 0006](docs/decisions/0006-overlay-contract.md) holds the rules, and the Overlays page of the gallery has a specimen of each. `FlDrawer` is the first component on those rules, and the drawer of the app shell is one: when the shell grows wide while it is open, the initializer gives up its modality and leaves focus where it is, since the same dialog is then the sidebar.

The menu adds its keys to that and keeps no state. `FlMenu` renders a popover with `role="menu"`, and each item as a button, a submit button or a link, so a menu opens, closes and acts with no script. The initializer puts focus on the first item when the menu opens, also when that item is disabled, moves it with the arrow keys, Home, End and a typed letter, closes the menu on Tab and after an action, and takes the items of an open menu out of the tab order: `tabindex` on an item is the script's, and the component renders none. It never writes `aria-checked`. A checked item or a choice tells the host through `CheckedChanged` or the `ValueChanged` of its group, the host renders the new state, and the menu stays open. [Decision record 0007](docs/decisions/0007-menu-keys-and-checked-state.md) holds the keys and the reasons.

The tooltip is where a missing feature decides which code runs. `FlTooltip` renders a hint popover after its control, and the control names it with `interestfor` and lists it in `aria-describedby`, so its description never waits for the script. A browser with interest invokers shows and hides the hint by itself, and the initializer adds no listener for that. In any other browser the initializer shows the hint when the control is pointed at or takes focus from the keyboard, and hides it on leave, on blur and when the control is used. It shows it with the control as the `source`, so the stylesheet places it. Escape, a press elsewhere and the order over a dialog or a popover are the browser's on both paths. The check is `'interestForElement' in HTMLButtonElement.prototype`, never the name of a browser. Chromium takes the native path, so the tooltip tests reach the fallback only in Firefox and WebKit: run them there by hand when the tooltip code changes. The [update to record 0003](docs/decisions/0003-script-policy.md#update-the-tooltip-and-the-popover) says what each path was seen to do.

The toasts leave everything but their place to .NET. `IFlToastService` is scoped, and holds each message, its action and its time; `FlToastRegion` draws them in two live regions and tells the service when the pointer or focus holds a toast, through events that Blazor already has. The initializer shows the region, which is a manual popover, and keeps it shown, so that its live regions are in the page before a toast arrives. A modal dialog makes everything outside it inert, a popover in the top layer too. So while one is open the initializer moves the region into that dialog, and moves it back when the dialog closes or leaves the page. Only the region moves: the `fl-toast-region-home` element around it stays where Blazor rendered it, and the region is its only child, so nothing that Blazor inserts or removes is led astray. When a toast that held focus leaves, the initializer gives focus back to the control that had it before. [Decision record 0008](docs/decisions/0008-toasts.md) holds the rules and the cases that a screen reader still has to confirm.

The file drop zone leaves the files to the browser and to .NET. `FlFileDropZone` renders a native file input over its drop area, so a click, a key and a drop reach the input with no script, and the framework's `InputFile` hands the files to .NET. The initializer sets `data-fl-dragover` on the area while files are held over it, and does nothing else with a file: it reads, sends and refuses none. It also keeps focus in the zone. The component puts a new input in place of the one that took a choice, and takes a file out of the list when it is removed; where that takes away the element that had focus, the initializer moves focus to the file now in its place, or to the input. A host can let a wider surface take files: an element marked `data-fl-file-drop` or `data-fl-file-paste` with the id of a zone gives a dropped or pasted file to the active input of that zone, as a choice does, from one listener on the document. [Decision record 0009](docs/decisions/0009-file-drop-zone.md) holds the reasons, the rules of that hook, and says why a form carries the files only in static rendering.

The command palette is a dialog like any other, with a search in it that .NET answers. `FlCommandPalette` renders the input, the list and every option, and keeps the items, the filter and the answers of a search, as the combobox does. The initializer has one listener for the shortcut: it finds a palette by its `data-fl-shortcut` when the key is pressed, so no component registers anything and a navigation adds no listener. It also writes `aria-selected` and `aria-activedescendant` for the active result, which the component does not render, runs that result on Enter as a click, and keeps focus in the input. Where no code runs the palette is a search form in the same dialog, and the form is the browser's.

The sortable list keeps its order in .NET, and its two move buttons need no script at all. `FlSortableList` renders which item is lifted and what the status says. The initializer turns the keys of a lifted handle, focus that leaves it and the path of a pointer into `flsortablerequest` events, each of which names what is wanted of one item, and lets the dragged item follow the pointer. A render that moves an item takes focus from the button inside it, so the initializer puts focus back on that button. [Decision record 0010](docs/decisions/0010-command-palette-and-sortable-list.md) holds the rules of both, and what a host hears when an item moves.

If the native event does not carry the data a component needs, register a distinct custom event name with `blazor.registerCustomEventType`, and declare its `on…` name and argument type with `[EventHandler]` on an `EventHandlers` class in scope for the Razor page. The gallery's `Gallery.Client.lib.module.js` and `EventHandlers.cs` show `flsamplechange` mapped to native `change` and `ChangeEventArgs`. This example is not part of the library package.

To add a behaviour, include a real specimen and a browser test of the interaction, both on direct entry and after navigation. Run it in static SSR, interactive server and WebAssembly. For an interactive binding, assert the value received by .NET, not just the value in the input. Verify custom event arguments in a trimmed publish as well.

For the standalone check, publish the gallery as described above under **The static site**, and serve the publish as the Worker does, with index.html for an address that is no file:

```powershell
python .github/scripts/serve_site.py artifacts/gallery/wwwroot --port 5080
```

Set `FLUENTCMS_PUBLISHED_URL` to `http://127.0.0.1:5080/`, then run the tests one at a time, since in parallel they time out now and then: `dotnet test --project tests/FluentCMS.Components.Browser -c Release --explicit only --filter-method "*PublishedStandalone*" --minimum-expected-tests 1 --parallel none`. Install Chromium for the Release build first, with `bin/Release` in the path of the install script. These tests require the published site; a normal browser run reports them as explicitly skipped. The **Gallery** workflow runs them in the same way before it uploads the site.

## Tests

There are two test projects, both xUnit v3 on the Microsoft Testing Platform. `global.json` switches `dotnet test` to that platform, which the .NET 10 SDK needs for xUnit v3. Both run from the root, and building is part of the run:

```powershell
dotnet test
```

### Component tests

`tests/FluentCMS.Components.Tests` renders components with bUnit and checks their markup, parameters, ARIA attributes and texts. It needs nothing but the SDK.

```powershell
dotnet test --project tests/FluentCMS.Components.Tests
```

### Browser tests

`tests/FluentCMS.Components.Browser` uses Playwright for .NET against the gallery. The fixture starts the built gallery once, on a free port, and stops it when the run ends, whether the tests passed or not. Install the browsers once, after the first build (the script needs PowerShell 7, `pwsh`; Windows PowerShell works with `-ExecutionPolicy Bypass`):

```powershell
pwsh tests/FluentCMS.Components.Browser/bin/Debug/net10.0/playwright.ps1 install chromium
```

Install `firefox` or `webkit` the same way to run those. Then:

```powershell
dotnet test --project tests/FluentCMS.Components.Browser
```

- **One render mode**: leave `FLUENTCMS_MODES` unset to run all three, or list the modes to run (`static`, `server`, `wasm`), separated by commas. A configured list must select at least one mode. Modes deliberately left out are reported as skipped.
- **One browser**: `FLUENTCMS_BROWSER` is `chromium` (the default), `firefox` or `webkit`. `FLUENTCMS_BROWSER_PATH` runs a browser program of your own in place of the one Playwright installed.
- **One test**: `--filter-class` and `--filter-method` take a name, with `*` at either end. A row of a theory shows its mode and page in its name, so `--filter-display-name "*mode: Wasm*"` runs the WebAssembly rows.

```powershell
$env:FLUENTCMS_MODES = "wasm"
$env:FLUENTCMS_BROWSER = "firefox"
dotnet test --project tests/FluentCMS.Components.Browser --filter-class "*AccessibilitySamples"
```

A test is written once for the three modes. The mode comes from `[ModeData]`. `OpenAsync` requires a successful document response at the address it asked for (a redirect fails), extends a query that the path brings, and waits for the requested mode; in an interactive mode it also waits for `data-interactive="true"` and for the router to put focus on the `h1`, which can come later. Before an axe scan starts, the fixture checks that the document's computed colour scheme and direction, and its density, match the request. A 404 page or a second LTR scan in place of RTL fails the test.

For example:

```csharp
[Theory]
[ModeData(Pages = ["", "tokens"])]
public Task PageHasNoAxeViolations(RenderMode mode, string page) =>
    Accessibility.AssertNoViolationsAsync(gallery, mode, page);
```

`[ModeData(RenderMode.Static)]` limits a test to the modes it names. A test that checks only markup, CSS or layout (density, target size, reflow, forced colours) sets `Check = PageCheck.Look` and names its page with `Page` or `Pages`. On a page listed in `Harness/StaticPages.cs` it then runs in static alone, since that page's prerender test proves the first interactive render matches. `Check = PageCheck.Axe` keeps static and one server row, which scans in light only. A test that presses keys, clicks or checks a callback leaves `Check` unset and keeps every mode. Add a page to `StaticPages` only when its component is declared Static, its markup is the same in every mode, and a prerender test covers it.

The helpers are in `tests/FluentCMS.Components.Browser/Harness`:

| Helper | Checks |
| --- | --- |
| `Accessibility.AssertNoViolationsAsync` | axe-core finds nothing, in light, dark and right to left (light only in an interactive mode on a page in `StaticPages`). A failure names the rule, the target and the help address |
| `page.Keys()` | Drives the page with the keyboard. `AssertFocusNameAsync` checks the accessible name of `document.activeElement` with Playwright (Firefox can leave `:focus` on an element that lost focus); `TabToAndAssertPaintChangeAsync` checks that a known point on its focus indicator changes by at least 3:1 |
| `Wcag.AssertTargetSizesAsync` | Every operable target is at least 24 by 24 CSS pixels in both densities. This is the [project rule](design/system/RECIPE.md), not a check that permits smaller targets if they are spaced apart. A box is measured as a pointer can reach it: an ancestor that clips its overflow cuts it, and an open tree item is its row. A checkbox or a radio counts with its label. A box under the minimum passes only if a pointer hits the element across the whole square, as when a pseudo-element widens it |
| `Wcag.AssertNoHorizontalScrollAsync` | The page does not scroll sideways at 320 pixels (1.4.10) |
| `Wcag.AssertNoMotionAsync` | Watches for movement under reduced motion before and during the supplied interaction: boxes that move, and animations or transitions of a property that moves or resizes, also on a pseudo-element, a travelling background, or one that waits for its delay. A colour or opacity change alone is not movement |
| `Overlay.IsOpenAsync`, `IsModalAsync`, `IsInertAsync`, `AssertTabStaysInsideAsync` | A dialog or a popover is open, is modal, leaves the page behind it inert, and keeps Tab inside. `Overlay.SettledAsync` waits past the event of a close before a test says that focus stayed where it was |
| `Scrolling.AtRestAsync`, `IntoViewAsync`, `AssertInWindow` | Waits until the page has stopped scrolling, which Firefox and WebKit may do over several frames after a key or a call; brings an element into view; checks that a point a pointer is sent to lies in the window |

For a focus ring drawn on a wrapper, pass the wrapper as `indicator` and choose a point on the ring: the offset is measured from the left edge, halfway down. The change at that point must be at least 3:1, which the recipe asks of a mark that is needed; it is not focus contrast across the whole control. Choose a point where the ring lies on the background, not on a border it covers. For motion, pass the action itself, for example `Wcag.AssertNoMotionAsync(page, () => button.HoverAsync())`. Checking only after the action can miss a transition that has already finished.

In an interactive mode, let .NET remove what .NET rendered. A test that takes such an element out with script leaves Blazor with a page it no longer knows, and what follows fails for that reason alone. The overlay tests remove an element with script in static mode only.

`tests/FluentCMS.Components.Browser/Samples` holds working examples and regressions that put each helper in front of the fault it should catch. The gallery itself holds no deliberate fault. The fixture passes the gallery none of the host settings of its own environment (`ASPNETCORE_*`, `Kestrel__*`, `Logging__*`, and the `DOTNET_*` names that are host settings or configuration), and sets what the gallery needs. To check gallery startup with a non-default build path and under a parent that sets a production environment, quiet logging, console logging settings or addresses of its own, run the separate regression from the repository root; the nightly workflow runs it too:

```powershell
node tests/FluentCMS.Components.Browser/test-startup.mjs
```

In the WebKit build that Playwright installs on Windows, links are left out of the Tab order, so a keyboard test that needs a link fails there.

Firefox keeps one capture of the mouse for all the pages of a browser, so a drag that captures the pointer can take the presses of a test running beside it. A test that drags opens its page with `CapturesPointer = true`, which gives that page a browser of its own in Firefox. [#148](https://github.com/fluentcms/FluentCMS.Components/issues/148) lists what each row of the first full nightly run turned out to be.

In a Firefox page opened with JavaScript off, a promise in the page's own world never settles: an `evaluate` of async code there never returns, and neither does an expect on a selector engine of that world, whatever its timeout. The engine of `page.Keys()` runs in Playwright's isolated world for that reason ([#241](https://github.com/fluentcms/FluentCMS.Components/issues/241)).

### Visual baselines

`tests/FluentCMS.Components.Browser/Visual` compares a picture of every demo of the gallery, of the reference screens and of the open overlays with the baselines committed under `Visual/Baselines`, in three appearances. The rows are skipped unless `FLUENTCMS_VISUAL` is set, since a baseline holds only on the platform it was taken on: the CI job compares, and a developer's machine does not. A new page of the gallery adds its line to `Visual/VisualInventory.cs`, as a route with baselines or with the reason it has none; a test fails until it does.

[Visual baselines](docs/guides/visual-baselines.md) lists what is captured and its limits, and says how to look at a failed comparison, how a meant change is accepted from the captures of the CI job, and who reviews it.

## Continuous integration

Every pull request and push to `main` runs these checks in parallel on Ubuntu: **Build, pack and size check**, **Component tests (bUnit)**, **Component reference**, **Browser tests (Chromium)**, **Visual baselines (Chromium)** and **Design system**. The browser check is a job per render mode: static SSR, interactive server and WebAssembly. The WebAssembly rows take the longest, so they run as two jobs, the forms and the reference screens in one and every other test in the other; a test in a new namespace joins the second. The visual job compares the gallery with the committed [baselines](docs/guides/visual-baselines.md) and, when a capture differs, uploads the expected, actual and diff images as the artifact `visual-baselines`. The nightly workflow runs the same four browser jobs for each of Firefox and WebKit, since one job for all three modes of an engine ran into its limit; a Linux WebKit run is not a Safari run. The **Gallery** workflow builds [the static site](#the-static-site) beside them. All three workflows can also be started from the Actions tab. A new push to a pull request cancels the run still going for its older commit; runs on `main` are never cancelled.

All jobs share one NuGet package cache per SDK version and set of project files. A job that misses it restores the whole solution, so the cache holds every package no matter which job saves it.

To repeat the PR checks locally, install the Chromium engine as described above, then run from the repository root:

```powershell
dotnet build -c Release -warnaserror
dotnet pack src/FluentCMS.Components -c Release --no-build -o artifacts/package
dotnet test --project tests/FluentCMS.Components.Tests
dotnet test --project tests/FluentCMS.Components.Browser
node design/tools/contrast.mjs
npx --yes markdownlint-cli2@0.24.2 "**/*.md" "#**/bin" "#**/obj"
```

The build summary reports gzip bytes for the shipping stylesheet, initializer and assembly, not the size of the whole NuGet archive. To reproduce it, pass the packed `.nupkg` to `python .github/scripts/package_size.py`. The SDK can put a fingerprint in the initializer's filename; the report identifies the actual archive entry. A missing or ambiguous initializer fails the check.

Each of the three has a budget, in `BUDGETS` at the top of that script, and the check fails past it. The budgets were set on 2 December 2026 from the sizes of that day, with about a tenth of room. A change that needs more room raises the number in its own pull request and says why.

## Releasing

A version is published by a maintainer's tag, never by a merge: a version on nuget.org can be unlisted but not deleted. The version comes from the tag. The project file holds `0.0.0-dev`, so that a pack with no version is never taken for a release.

1. Choose the commit of `main` to release, and wait for its CI to pass.
2. Tag it `v` and the version, and push the tag:

   ```powershell
   git tag v0.1.0-preview.1 <commit>
   git push origin v0.1.0-preview.1
   ```

3. The **Publish** workflow checks that the tag is on `main` and that CI passed on its commit. It then builds, runs the component tests, packs at that version, checks the size budget, and installs the package into a new application (`.github/scripts/check-package.sh`), which must serve a page with `FlButton`, the stylesheet and the script.
4. The push to nuget.org waits in the `release` environment, and signs in with trusted publishing: no key is stored. The package goes with its symbols.
5. A version with no preview part, such as `v0.1.0`, also gets a GitHub release, with notes made from the pull requests since the release before. Edit them to say what breaks: since `1.0.0` only a major version may.
6. Once nuget.org lists the version, raise `PackageValidationBaselineVersion` in the project file to it, and move the lines of `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`, in one pull request.

A tag that is not `v` and a version publishes nothing. To rehearse a release, start the workflow from the Actions tab with the tag it would have: it does everything but the push. A pull request that changes the packaging rehearses one as well.

The workflow needs two things from a maintainer, once: a trusted publishing policy on nuget.org for this repository, the workflow `publish.yml` and the environment `release`; and that environment in the repository, with the secret `NUGET_USER`, the name of the nuget.org account that owns the policy.

## Markdown

Every Markdown file passes markdownlint with the rules in `.markdownlint-cli2.jsonc`:

```powershell
npx --yes markdownlint-cli2 "**/*.md"
```

## Style

- Clear code over clever code. A comment says why, not what, and only where the reason is not plain.
- No XML documentation comments in the source.
- `.editorconfig` holds the formatting of C#, Razor, CSS, JavaScript, JSON and Markdown. Most editors read it with no setup.
- Documents are written for a maintainer who has not seen the work: full sentences, plain words.

## License

By contributing you agree that your work is under the [MIT license](LICENSE) of the repository.
