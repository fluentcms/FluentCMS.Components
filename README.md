# FluentCMS Components

An opinionated, minimal Blazor component library: the user interface layer of the [FluentCMS](https://github.com/fluentcms/FluentCMS) admin, usable with or without the CMS.

> **State.** A preview. Every component of the plan is built, and each has a page in the gallery, which is not online yet and [runs from a checkout](CONTRIBUTING.md#the-gallery). Before `1.0.0` a minor version may change the API. The [implementation plan](docs/planning/implementation-plan.md) sets the order of work; the choices made so far are in [docs/decisions](docs/decisions/README.md).

## Using it in an application

The package is [FluentCMS.Components](https://www.nuget.org/packages/FluentCMS.Components) on nuget.org, for `net10.0`:

```powershell
dotnet add package FluentCMS.Components --prerelease
```

Five guides take an application from a new project to working pages:

- [Set up a host application](docs/guides/setting-up-a-host.md): the package, the stylesheet, the services, the library's own words and the supported browsers.
- [Theme a host application](docs/guides/theming.md): theme, density and direction, for the whole application and for one region, and the accent of the host.
- [Choose render modes](docs/guides/render-modes.md): the three modes, what each component does where no code runs, and what happens when a prerendered page becomes interactive.
- [Build forms](docs/guides/forms.md): with and without an `EditForm`, a form that posts with no script, field names and messages.
- [Own the state of an overlay](docs/guides/overlays.md): the `OverlayEvents` contract for a host that opens and closes a dialog, a drawer or a popover from .NET.

The [component reference](docs/components/README.md) has a file for each component: what it is for, its level and what it does where no code runs, its parameters, examples, keys and what makes it throw. It is generated from the gallery, ships in the package under `docs/`, and is the document a coding agent reads first.

To add or change a component of the library itself, start with [CONTRIBUTING.md](CONTRIBUTING.md) and the [component implementation guide](docs/guides/implementing-a-blazor-component.md), which walks through the button.

## Icons

Use `<FlIcon Icon="FlIcons.Search" Label="Search" />` for a standalone image. Omit `Label` for a decorative icon next to text. A host may also construct a `FlIconDefinition` from trusted, noninteractive SVG drawing markup on the Lucide 24 by 24 grid. The markup is rendered as supplied, not sanitized or encoded; never pass user input to the constructor.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build
```

The design system is static HTML and CSS, to be served over HTTP. [CONTRIBUTING.md](CONTRIBUTING.md) says how, how work is done in this repository, and [how a release is made](CONTRIBUTING.md#releasing).

## What it is

- **One look.** The FluentCMS design system, themed through tokens: accent, radius, density, typeface, light and dark.
- **Native first.** Built on HTML elements such as `<dialog>`, `popover` and `<select>`, with one small script and no third-party dependency.
- **Every render mode.** Static server-side rendering, interactive server and interactive WebAssembly.
- **Accessible by default.** WCAG 2.2 AA, full keyboard use, right-to-left layout.
- **Small.** Fewer than 40 components, prefixed `Fl`, in the package `FluentCMS.Components`.
- **Designed from scratch.** Its components and API come from the design system and from HTML, not from an earlier library.

## License

[MIT](LICENSE)
