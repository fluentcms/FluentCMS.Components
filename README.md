# FluentCMS Components

[![NuGet](https://img.shields.io/nuget/vpre/FluentCMS.Components?label=nuget)](https://www.nuget.org/packages/FluentCMS.Components)
[![CI](https://github.com/fluentcms/FluentCMS.Components/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/fluentcms/FluentCMS.Components/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A small, opinionated Blazor component library built on native HTML: one stylesheet, one small script, no third-party dependency. It is the user interface layer of the [FluentCMS](https://github.com/fluentcms/FluentCMS) admin, and works without the CMS.

**[Documentation](https://components.fluentcms.com)** · [Gallery](https://components-gallery.fluentcms.com) · [Get started](#get-started) · [Components](#components) · [Guides](#guides) · [Contributing](CONTRIBUTING.md)

> **State.** Stable since `1.0.0`: every planned component is built, and the public API is reviewed, frozen and checked for compatibility on every build. Two manual passes have not been run yet and are not claimed: screen readers ([#99](https://github.com/fluentcms/FluentCMS.Components/issues/99)) and real Safari on macOS and iOS ([#142](https://github.com/fluentcms/FluentCMS.Components/issues/142)). The automated checks run in Chromium, Firefox and WebKit.

## Why this library

- **Every render mode.** Each component works in static server-side rendering, interactive server and interactive WebAssembly. The [reference](docs/components/README.md) says what each one does where no code runs.
- **Native first.** Dialogs are `<dialog>`, menus and popovers use `popover` and anchor positioning, disclosures are `<details>`. The browser does the work, so the script stays small.
- **Accessible by default.** WCAG 2.2 AA, full keyboard use and right-to-left layout, checked by tests in Chromium, Firefox and WebKit.
- **One look, yours to tune.** Light and dark, two densities, and tokens for accent, radius and typeface. The styles sit in cascade layers, so your own rules win without a fight over specificity.
- **Forms that post.** Inputs bind with `@bind-Value`, work inside an `EditForm` or without one, and post as ordinary fields with no script.
- **Small and documented.** Fewer than 40 components, prefixed `Fl`. The component reference ships inside the package, where a coding agent can read the version you installed.

## Get started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Start from the empty template, since the full one brings Bootstrap and sample rules that override the library:

```powershell
dotnet new blazor --empty -o MyApp
```

```powershell
dotnet add package FluentCMS.Components
```

Link the stylesheet in the `<head>` of `Components/App.razor`, before your own, and put `fl-root` on the `<body>`:

```razor
<link rel="stylesheet" href="@Assets["_content/FluentCMS.Components/fluentcms-components.css"]" />
…
<body class="fl-root">
```

Add the namespace to `_Imports.razor`:

```razor
@using FluentCMS.Components
```

Register the services in `Program.cs`, and in the `.Client` project's as well when components run in WebAssembly:

```csharp
builder.Services.AddFluentCmsComponents();
```

Then use the components. The script needs no tag: Blazor loads it. This dialog opens, closes and gives focus back with no code of yours, in every render mode:

```razor
<FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Pencil" command="show-modal" commandfor="rename">
    Rename project
</FlButton>

<FlDialog id="rename" Title="Rename project" Size="FlSize.Small">
    <ChildContent>
        <form id="rename-form" method="dialog">
            <FlField Label="Name" Required>
                <FlTextInput name="name" autofocus @bind-Value="_name" />
            </FlField>
        </form>
    </ChildContent>
    <Footer>
        <FlButton command="close" commandfor="rename">Cancel</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit" form="rename-form">Rename</FlButton>
    </Footer>
</FlDialog>

@code {
    private string? _name;
}
```

[Set up a host application](docs/guides/setting-up-a-host.md) has every step in full.

## Components

Each has a page on the [site](https://components.fluentcms.com), with live examples to copy, a page in the [gallery](https://components-gallery.fluentcms.com), with every variant, and a file in the [component reference](docs/components/README.md).

| Group | Components |
| --- | --- |
| Actions | Button, Split button, Menu, Command palette |
| Forms | Field, Text input, Text area, Number input, Select, Combobox, Checkbox, Radio, Switch, Checkbox grid, Segmented, Slider, Date and time, File drop zone, Problem summary |
| Overlays and feedback | Dialog, Drawer, Popover, Tooltip, Toast, Alert, Progress, Empty state |
| Data | Table, Pagination, Tree, Sortable list, Badge, Tag, Avatar, Card |
| Layout and navigation | App shell, Navigation, Breadcrumb, Tabs, Disclosure, Theme provider, Icon |

## Guides

- [Set up a host application](docs/guides/setting-up-a-host.md): the package, the stylesheet, the services, the library's own words and the supported browsers.
- [Theme a host application](docs/guides/theming.md): theme, density and direction, for the whole application and for one region, and the accent of the host.
- [Choose render modes](docs/guides/render-modes.md): the three modes, what each component does where no code runs, and what happens when a prerendered page becomes interactive.
- [Build forms](docs/guides/forms.md): with and without an `EditForm`, a form that posts with no script, field names and messages.
- [Own the state of an overlay](docs/guides/overlays.md): the `OverlayEvents` contract for a host that opens and closes a dialog, a drawer or a popover from .NET.

The [public API](src/FluentCMS.Components/PublicAPI.Shipped.txt) is one signature to a line, and the choices behind the design are in [docs/decisions](docs/decisions/README.md).

## Browsers

The last two releases of Chrome, Edge, Firefox and Safari. The library leans on recent HTML and CSS (`command` and `commandfor`, `closedby`, anchor positioning) and carries no polyfill for them.

## Icons

Use `<FlIcon Icon="FlIcons.Search" Label="Search" />` for a standalone image. Omit `Label` for a decorative icon next to text. A host may also construct a `FlIconDefinition` from trusted, noninteractive SVG drawing markup on the Lucide 24 by 24 grid. The markup is rendered as supplied, not sanitized or encoded; never pass user input to the constructor.

## Contributing

Issues and pull requests are welcome. To build and run the gallery from a checkout:

```powershell
dotnet build
```

```powershell
dotnet run --project gallery/Gallery
```

[CONTRIBUTING.md](CONTRIBUTING.md) says how work is done in this repository and [how a release is made](CONTRIBUTING.md#releasing). To add or change a component, read the [component implementation guide](docs/guides/implementing-a-blazor-component.md), which walks through the button. The [implementation plan](docs/planning/implementation-plan.md) sets the order of work.

## License

[MIT](LICENSE). The icons are a subset of [Lucide](https://lucide.dev); see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
