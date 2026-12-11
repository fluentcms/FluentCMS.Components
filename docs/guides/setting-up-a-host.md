# Set up a host application

A host is the application that uses FluentCMS Components: it references the package, loads its stylesheet and decides how its pages render. This guide takes a new Blazor Web App to its first page with a library component on it. Three more guides follow from it: [theming](theming.md), [render modes](render-modes.md) and [forms](forms.md).

What each component takes and does is in the [component reference](../components/README.md). It is in the package too, in its `docs` folder.

The guide for someone who adds a component to the library itself is [Implementing a Blazor component](implementing-a-blazor-component.md).

## What you need

- The [.NET 10 SDK](https://dotnet.microsoft.com/download). The library targets `net10.0`, and its only package dependency is `Microsoft.AspNetCore.Components.Web` 10.0.16 or later.
- An application that renders Razor components. The steps below start from the empty Blazor Web App template, with or without a `.Client` project: `dotnet new blazor --empty`, and `--interactivity Auto` for the `.Client` project. [What the template brings](#what-the-template-brings) says why the empty one.
- A browser from the supported set: **the last two releases of Chrome, Edge, Firefox and Safari**. The library leans on recent features of HTML and CSS and carries no polyfill for them. An older browser loses the commands that open and close a dialog (`command` and `commandfor`), the dismissal of a dialog by a press outside it (`closedby`) and the placement of every menu, popover and tooltip (anchor positioning), all at once, and the script does not step in. [Decision record 0003](../decisions/0003-script-policy.md) holds the list of features and what was seen in each engine.

## Get the package

The package is [FluentCMS.Components](https://www.nuget.org/packages/FluentCMS.Components) on nuget.org. Until `1.0.0` every version is a preview, so the command names that:

```powershell
dotnet add package FluentCMS.Components --prerelease
```

A host that needs a change that is not released yet builds the package from a checkout of this repository, in one of two ways.

### A package packed on your machine

From the root of a checkout, pack the library into a folder of your choice. The version is a name of your own for this local build:

```powershell
dotnet pack src/FluentCMS.Components -c Release -o ../local-feed -p:Version=0.0.0-local.1
```

Tell the host where that folder is, in a `nuget.config` beside its solution. The path is relative to the file:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="fluentcms-local" value="../local-feed" />
  </packageSources>
</configuration>
```

Then reference the package by that version:

```powershell
dotnet add package FluentCMS.Components --version 0.0.0-local.1
```

NuGet keeps the first package it saw under a version. When you pack again after a change, raise the number at the end (`0.0.0-local.2`) and reference the new one.

### A reference to the project

A host that sits beside a checkout can reference the library's project instead, and then builds it with every build of its own. The path is relative to the project file that holds the reference, so it changes with where the host and that project are:

```xml
<ItemGroup>
  <ProjectReference Include="..\FluentCMS.Components\src\FluentCMS.Components\FluentCMS.Components.csproj" />
</ItemGroup>
```

### Which project takes the reference

In a Blazor Web App with a `.Client` project, add the reference to the `.Client` project. The server project already references that one, so it gets the library, its stylesheet and its script with it. In an application of one project, that project takes the reference.

## Load the stylesheet

The package ships one stylesheet as a static web asset. Link it in the `<head>` of `Components/App.razor`, before your own stylesheet, and put the class `fl-root` on the `<body>`:

```razor
<head>
    …
    <link rel="stylesheet" href="@Assets["_content/FluentCMS.Components/fluentcms-components.css"]" />
    <link rel="stylesheet" href="@Assets["app.css"]" />
    …
</head>

<body class="fl-root">
    <Routes />
    <script src="@Assets["_framework/blazor.web.js"]"></script>
</body>
```

- The path is `_content/FluentCMS.Components/fluentcms-components.css`. `@Assets[…]` adds the fingerprint that the framework gives the file; the plain path works too.
- `fl-root` takes the margin of the page away and gives it the canvas colour, the text colour, the typeface and the line height of the design system. It may also stand on the root element of one region of a page.
- The stylesheet styles no element that has no `fl-` class, so it sits beside the styles a host already has. The one thing it sets outside its own elements is on the root of the document: the tokens, and `color-scheme: light dark`, so that the browser's own colours, form controls and scroll bars follow the system setting for light and dark as the library does. A host whose own pages are light only puts `data-fl-theme="light"` on `<html>`.
- Its rules are in cascade layers, so a rule of your own wins without a fight over specificity. That holds for every rule of yours that reaches an element of the library, whether you meant it to or not: a rule for `a` or `button` in your stylesheet changes the links and buttons of the library as well. [Theming](theming.md#your-own-rules-and-the-cascade-layers) says what to do when your stylesheet has layers too.

### What the template brings

**Without `--empty`, the Blazor template brings Bootstrap and sample rules that override the library.** Its `App.razor` links `bootstrap.min.css`, and its `app.css` sets a typeface on `html, body` and a colour on every `a`. None of these is in a layer, so they win: in a host made from that template the page keeps Bootstrap's white background and the template's typeface in both themes, and a primary `FlButton` that is a link has blue, underlined text. Start from `--empty`, or take the Bootstrap link and those rules out.

The empty template has one thing to remove as well. Its `app.css` styles the classes `valid`, `modified` and `invalid`, which the framework puts on an input inside an `EditForm`. The inputs of the library are such inputs, so these rules draw a second, green or red outline around them:

```css
.valid.modified:not([type=checkbox]) {
    outline: 1px solid #26b050;
}

.invalid {
    outline: 1px solid #e50000;
}
```

Remove both rules. The library shows an invalid control from its `aria-invalid` attribute, and has no mark for a valid one.

## The script needs no step

The package carries one script, a JavaScript initializer. Blazor finds and loads it in every render mode, so a host adds no script tag for it. The `blazor.web.js` tag of the template is what loads it, and stays.

The script adds what HTML lacks, such as the arrow keys of a menu or of a tree. Dialogs, drawers, menus and popovers open and close through native HTML and work where no script runs at all. [Render modes](render-modes.md#what-works-with-no-interactive-mode) says what each component needs.

Neither the library nor its script writes an inline script or a `<style>` element, so it runs under a content security policy that allows scripts from the site alone. The template's `<ImportMap />` renders an inline script. A host with such a policy leaves that component out, as the [gallery host](../../gallery/Gallery/Components/App.razor) does.

## Add the namespace

Every component, enumeration and service is in the namespace `FluentCMS.Components`. Add it to `_Imports.razor`, in the server project and in the `.Client` project:

```razor
@using FluentCMS.Components
```

## Register the services

One call registers what the library offers through dependency injection. It goes in `Program.cs`, and in the `Program.cs` of the `.Client` project as well when components run in WebAssembly:

```csharp
builder.Services.AddFluentCmsComponents();
```

It registers two things, each only when the host has not registered its own:

| Service | Lifetime | For |
| --- | --- | --- |
| `IFlTextProvider` | Singleton | The library's own words, in English. |
| `IFlToastService` | Scoped | Raising toasts from code. |

**The call is optional for everything but toasts.** A component that finds no text provider uses the built-in English, so a host that never raises a toast may leave the call out. `FlToastRegion` and a page that injects `IFlToastService` need it. Without it an interactive region throws an exception that names the call, and the injection fails with the framework's message that no such service is registered.

### The library's own words

The library owns a few words: the name of a close button, "Loading", the labels of a pagination, the message for a number that cannot be read. Each is a member of the enumeration `FlText`. To translate them, implement `IFlTextProvider` and return a text for the keys you want to change. **Return `null` for the rest: each key falls back to the built-in English by itself**, so a provider never has to be complete.

```csharp
using FluentCMS.Components;

public sealed class FrenchTexts : IFlTextProvider
{
    public string? GetText(FlText text) => text switch
    {
        FlText.Close => "Fermer",
        _ => null,
    };
}
```

```csharp
builder.Services.AddSingleton<IFlTextProvider, FrenchTexts>();
builder.Services.AddFluentCmsComponents();
```

Register the provider before `AddFluentCmsComponents()`, or with `Replace` after it: the call adds the English provider only where none is registered. Register it wherever components render: in both programs when the server and the WebAssembly client render them. [Text keys](text-keys.md) lists every key with its value, its English text and its arguments, and the Texts page of the gallery (`texts`, [source](../../gallery/Gallery.Client/Pages/Texts.razor)) shows them.

A text with a place, such as `Remove {0}`, is formatted by `string.Format`, also where the component draws what goes in the place: double a brace to show it (`{{` and `}}`), and a text that leaves the place out shows no value there. A text that cannot be formatted falls back to English.

Some texts hold a number, such as the range of a pagination, and format it with the current UI culture. Where a page is rendered on the server first and then runs in WebAssembly, give both the same culture, or the two renders can differ. The gallery sets one culture at the top of both of its `Program.cs` files for that reason.

### Toasts

A toast is raised from code and drawn by one `FlToastRegion` for the application. The region must be in a part of the page that is interactive, and where that is depends on how the host sets its render modes:

- **One mode for the whole application**, set on `Routes`: the layout is interactive, and the region goes there.
- **A mode on each page or component**: the layout is static, and a region in it draws nothing and reports nothing. Put the region in the interactive page or component itself.

[Render modes](render-modes.md#the-three-modes) shows both ways of setting a mode. Then inject the service where something happens:

```razor
@inject IFlToastService Toasts

<FlButton OnClick="Save">Save</FlButton>
<FlToastRegion />

@code {
    private void Save()
    {
        Toasts.Show(new FlToastMessage { Title = "Project saved", Tone = FlTone.Success });
    }
}
```

A toast needs code that runs in the browser or over a circuit. Where a page is not interactive the region renders nothing, and the page that comes back after a form post says the same words in an `FlAlert`. [Render modes](render-modes.md#choosing-in-your-own-code) shows the test that tells the two cases apart. The Toast page of the gallery (`toast`, [source](../../gallery/Gallery.Client/Pages/Toast.razor)) has every parameter, and [decision record 0008](../decisions/0008-toasts.md) has the rules, among them how a toast stays usable while a modal dialog is open.

## A command palette for the application

`FlCommandPalette` is the other component that an application has once. It needs no service. It needs an `id`, and throws without one, because the button that opens it names it:

```razor
@inject NavigationManager Navigation

<FlButton command="show-modal" commandfor="palette" aria-keyshortcuts="Control+K">Search</FlButton>

<FlCommandPalette id="palette" Items="_items" OnRun="Run" SearchAction="search" />

@code {
    private readonly FlCommandPaletteItem[] _items =
    [
        new("projects", "Projects") { Group = "Go to", Icon = FlIcons.FileText, Href = "projects" },
        new("new-project", "New project") { Group = "Commands", Icon = FlIcons.Plus },
    ];

    // Called for every chosen result, after the palette has closed. A result with an Href is a link as well.
    private void Run(FlCommandPaletteItem item)
    {
        if (item.Id == "new-project")
        {
            Navigation.NavigateTo("projects/new");
        }
    }
}
```

- **The shortcut is Ctrl+K**, and Cmd+K on a Mac. `Shortcut` takes another one, written as `aria-keyshortcuts` writes it, and `null` leaves the palette without one. The library's script listens for it; nothing is registered by the host.
- **Where the palette is interactive** it lists `Items`, filters them by what is typed, and runs the chosen one. Give it `Search` to ask your own code for results instead.
- **On a static page it is a search form.** With `SearchAction` the same dialog holds a field that sends the typed text, as `q`, to that address: a page of results that the host writes. Without `SearchAction` the palette renders nothing on a static page, so leave its button out there.
- **Where it goes follows the same rule as the toast region.** In the layout of an application with one mode it is interactive on every page. In a static layout it is the search form on every page, and never lists `Items` or calls `OnRun`.
- The palette shows what the host hands it. Which results a reader may see is the host's rule.

The Command palette page of the gallery (`command-palette`, [source](../../gallery/Gallery.Client/Pages/CommandPalette.razor)) has a search of its own and the parameters, and [decision record 0010](../decisions/0010-command-palette-and-sortable-list.md) has the rules.

## A first page

```razor
@page "/"

<PageTitle>Projects</PageTitle>

<h1>Projects</h1>
<FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Plus" Href="projects/new">New project</FlButton>
```

Run the application. The page has the canvas colour and the typeface of the design system, and the button is a link in the accent colour with a plus icon. Nothing on this page needs an interactive render mode: a button with an `Href` is a link.

## Where to look things up

- **The gallery** is the documentation of the components: one page for each, with every variant, a table of parameters and examples to copy. It is not published on the web yet. Run it from a checkout with `dotnet run --project gallery/Gallery` and open `http://localhost:5610`. The first part of an address is the render mode, so `/static/button`, `/server/button` and `/wasm/button` are one page. The guides name a gallery page by its route and link to its source.
- **The public API** is listed, one signature to a line, in [PublicAPI.Shipped.txt](../../src/FluentCMS.Components/PublicAPI.Shipped.txt), frozen since `0.1.0-preview.6`, and [PublicAPI.Unshipped.txt](../../src/FluentCMS.Components/PublicAPI.Unshipped.txt), what was added after the last release.
- **Whole screens** built from the components, with sample data, are in the gallery too: a dashboard (`dashboard`), a content list (`content-list`), an entry editor (`content-list/entry`) and a settings form (`settings`). [Reference screens](reference-screens.md) describes them. The classes that need no component, such as `fl-stack` and `fl-page-header`, are in [Composing screens with CSS patterns](css-patterns.md).
- **The reasons** for what the library does and does not do are in the [decision records](../decisions/README.md).
