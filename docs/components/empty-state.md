# Empty state

What a page, a table or a card shows when it has nothing to show. It says what is missing, why, and what to do next, in that order, and offers one main action at most.

- **Components:** `FlEmptyState`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The same markup in every render mode.

## Examples

### In a page

First use: the main action of the page, and a quieter way to learn more. The title is a heading of the level the page asks for, here `h3` under the section heading; the host knows that level.

```razor
<FlEmptyState HeadingLevel="3" Icon="FlIcons.FolderOpen" Title="No projects yet"
              Text="Create the first one to start.">
    <Actions><FlButton Variant="FlButtonVariant.Primary" Href="/projects/new">New project</FlButton></Actions>
</FlEmptyState>
```

### A page that is only a state

Not found, no access, signed out: when the empty state is all a page has, its title is the one heading of the page, so it is the `h1`, and a page header above it would say the same words twice. It looks as it does at any other level. At level 1 the title has `tabindex="-1"`, and the id `{id}-title` when the empty state has an id, so the host can move focus to it after a navigation; it is no stop of Tab.

```razor
@* The one heading of the page; the host moves focus to #not-found-title after a navigation. *@
<main>
    <FlEmptyState id="not-found" HeadingLevel="1" Icon="FlIcons.Search" Title="Page not found"
                  Text="The address may be mistyped, or the page was moved or deleted.">
        <Actions><FlButton Variant="FlButtonVariant.Primary" Href="/">Go to the dashboard</FlButton></Actions>
    </FlEmptyState>
</main>
```

### Waiting

Something is being done in the place of the content, such as a sign-in or the first load of an application. With `Busy` a spinner stands where the icon does, in the same frame, so nothing moves when the result takes its place. The title says what is being done, and `Announce` makes it a status; the spinner adds nothing to it and stands still under reduced motion. A table and a button have their own way to wait.

```razor
@* The spinner stands in the place of the icon; when the work is done the icon takes it back and nothing moves. *@
<FlEmptyState HeadingLevel="1" Busy="@signingIn" Icon="FlIcons.CircleCheck" Announce
              Title="@(signingIn ? "Signing you in" : "You are signed in")"
              Text="The page opens by itself." />
<FlButton OnClick="@(() => signingIn = !signingIn)">@(signingIn ? "Finish signing in" : "Sign in again")</FlButton>

@code {
    private bool signingIn = true;
}
```

### In a table

Inside a table it fills the one cell that spans the columns, so the table keeps its header and its single row, and the title is a paragraph, not a heading inside a cell.

```razor
<FlTable Label="Members" Rows="members" RowId="@(row => row.Id)" Columns="columns">
    <Empty>
        <FlEmptyState Size="FlSize.Small" Title="No members" Text="Invite people to work on this project." />
    </Empty>
</FlTable>

@code {
    private readonly IReadOnlyList<Member> members = [];
    private readonly IReadOnlyList<FlColumn<Member>> columns =
    [
        new("name", "Name", row => @<text>@row.Name</text>) { RowHeader = true },
        new("role", "Role", row => @<text>@row.Role</text>),
    ];

    private sealed record Member(string Id, string Name, string Role);
}
```

### Empty and populated by the host

The host decides what to show, and the empty state is simply not rendered once there is something. The empty state sits in a status region that was in the page first, so an update is a change inside a region the page already had; the state itself has no role here. Whether and how it is spoken depends on the screen reader. These buttons need an interactive mode and are disabled in static mode.

```razor
<FlButton Disabled="@(!RendererInfo.IsInteractive)"
          OnClick="@(() => members.Add(people[members.Count % people.Length]))">Add a member</FlButton>
<FlButton Disabled="@(!RendererInfo.IsInteractive)" OnClick="@(() => members.Clear())">Remove all</FlButton>

@* The status region is in the page from the start; the empty state comes and goes inside it. *@
<div role="status">
    @if (members.Count == 0)
    {
        <FlEmptyState Size="FlSize.Small" Title="No members" />
    }
</div>
@if (members.Count > 0)
{
    <ul>@foreach (var member in members) { <li>@member</li> }</ul>
}

@code {
    private static readonly string[] people = ["Ada Lindqvist", "Jonas Weber", "Priya Nair"];
    private readonly List<string> members = [];
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Title` | `string` | `required` | What is missing, or what failed. It is the heading. |
| `HeadingLevel` | `int?` | `null` | 1 to 6: the title is that heading. Level 1 is for a page that is only a state, where the title is the one heading of the page; it then has `tabindex="-1"`, and the id `{id}-title` when the empty state has an id. With none it is a paragraph, for a table cell or a card that has a heading. |
| `Text, ChildContent` | `string?, RenderFragment?` | `null` | Why, and what to do next. Both go in one paragraph, so put only text-level content in `ChildContent`. |
| `Actions` | `RenderFragment?` | `null` | Buttons or links, one main at most. |
| `Icon` | `FlIconDefinition?` | `null` | A decorative drawing above the title. |
| `Busy` | `bool` | `false` | A waiting state: a spinner is drawn in the place of the icon, at its size, whether or not there is an `Icon`. It is decoration and sets no role; add `Announce` when the title is a status. |
| `Size` | `FlSize` | `Medium` | Medium for a page, Small inside a table, a card or a panel. Large is rejected. |
| `Announce` | `bool` | `false` | Add `role="status"`: the intent of a polite message when the empty state is the content of its own live region. How it is spoken depends on the reader, and a status region that was in the page first is the more dependable owner, as in the host example. Do not use it inside another live region. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the root; your classes are added. |

## Keyboard and ARIA

- **Keys.** None of its own: the actions are buttons or links. A title of level 1 can take focus from a script and is no stop of Tab.

## Spec

- **Element.** A `div` with an optional icon, a title, a paragraph and actions. The icon is hidden from assistive technology.
- **Classes.** `fl-empty-state` with `--s`; parts `fl-empty-state__icon`, `__title`, `__text`, `__actions`. Own: `--fl-empty-state-padding`, `-icon`, `-title`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Title must say what is missing.
- An empty state is Medium, for a page, or Small, inside a table, a card or a panel.
- HeadingLevel must be from 1 to 6; omit it where the place has a heading already or is a table cell.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
