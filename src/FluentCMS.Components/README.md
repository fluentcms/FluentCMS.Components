# FluentCMS Components

An opinionated, minimal Blazor component library: native HTML, one stylesheet, one small script. It is the user interface layer of the [FluentCMS](https://github.com/fluentcms/FluentCMS) admin, and works without the CMS.

- **Every render mode.** Static server-side rendering, interactive server and interactive WebAssembly.
- **Native first.** Built on `<dialog>`, `popover`, `<details>` and `<select>`, with no third-party dependency.
- **Accessible by default.** WCAG 2.2 AA, full keyboard use, right-to-left layout, light and dark.
- **One look**, themed through tokens: accent, radius, density and typeface.

The API is stable since `1.0.0` and follows semantic versioning. A pass with screen readers and one in real Safari on macOS and iOS have not been run yet.

## Use it

The package targets `net10.0`. Start from `dotnet new blazor --empty`: the full template brings Bootstrap and sample rules that override the library.

```text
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

Then use a component. The script needs no tag: Blazor loads it.

```razor
<FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Plus" Href="projects/new">New project</FlButton>
```

## Find out more

- [The component reference](https://github.com/fluentcms/FluentCMS.Components/blob/main/docs/components/README.md): a file for each component with its level, parameters, examples, keys and what makes it throw. The same files are in this package, in its `docs` folder, so they match the version you installed.
- [The site](https://components.fluentcms.com): the documentation, with a page for each component, live examples to copy, and the same documents as Markdown for a coding agent.
- [The gallery](https://components-gallery.fluentcms.com): a page for each component, with every variant and state.
- [The public API](https://github.com/fluentcms/FluentCMS.Components/blob/main/src/FluentCMS.Components/PublicAPI.Shipped.txt), one signature to a line.
- [Set up a host application](https://github.com/fluentcms/FluentCMS.Components/blob/main/docs/guides/setting-up-a-host.md), then [theming](https://github.com/fluentcms/FluentCMS.Components/blob/main/docs/guides/theming.md), [render modes](https://github.com/fluentcms/FluentCMS.Components/blob/main/docs/guides/render-modes.md) and [forms](https://github.com/fluentcms/FluentCMS.Components/blob/main/docs/guides/forms.md).
- Supported browsers: the last two releases of Chrome, Edge, Firefox and Safari.

[MIT](https://github.com/fluentcms/FluentCMS.Components/blob/main/LICENSE). The icons are a subset of [Lucide](https://lucide.dev); see `THIRD-PARTY-NOTICES.md` in the package.
