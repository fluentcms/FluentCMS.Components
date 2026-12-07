# Card

A bordered surface around one group of content. Use a section for a settings group or a dashboard panel, and a linked card when the whole surface is one destination. Everything works without a render mode.

- **Components:** `FlCard`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** It renders the same markup in every render mode.

## Examples

### A section with a title

The title names the section. The host sets the heading level, here `h3` under the section heading of this page. Give the card an `id` and its title takes the id `…-title`, the same on first render and when the page becomes interactive.

```razor
<FlCard id="card-identity" Title="Identity" HeadingLevel="3">
    <ChildContent>…the fields…</ChildContent>
    <Footer>
        <FlButton Variant="FlButtonVariant.Primary">Save</FlButton>
    </Footer>
</FlCard>
```

### A status beside the title

`Status` is a slot after the title, for the state of the feature the card names, such as a badge. `Actions` stay at the far end of the header.

```razor
<FlCard Title="Two-factor sign-in">
    <Status><FlBadge Tone="FlTone.Success">On</FlBadge></Status>
    <ChildContent>…</ChildContent>
</FlCard>
```

### Running text

A paragraph that is a direct child of the body has no browser margins, and two have a gap. In a flush card, `fl-card__intro` is a padded, muted part above the flush content: one sentence before a table or a list. It is a class, put on a `p` inside the body.

In a padded card, `fl-card__intro` is a muted lead with a gap under it, before the content of the body.

```razor
<FlCard Title="Sessions" Flush>
    <p class="fl-card__intro">Devices that signed in to your account.</p>
    <ul>…</ul>
</FlCard>

<FlCard Title="Sign-in methods">
    <p class="fl-card__intro">Accounts of other services that can sign you in.</p>
    <p>…</p>
</FlCard>
```

### Flush body

A flush body has no padding, so a list or a table reaches the border and is clipped to the corners. A card with no title is named by `aria-label`. These rows stand in for the table of a later release.

```razor
<FlCard Title="Members" Flush>
    <Actions><FlButton Size="FlSize.Small">Invite</FlButton></Actions>
    <ChildContent><ul>…</ul></ChildContent>
    <Footer>Showing 3 of 14 members</Footer>
</FlCard>
```

### A card that is one link

Give the card an `Href` and the whole surface is one link and one Tab stop. It has no title, actions, footer or flush body parameter. The card does not inspect what you put in `ChildContent`: you keep it free of links, buttons and other controls, and give it text that names the destination. With no visible text, supply `aria-label` or `aria-labelledby`.

```razor
<FlCard Href="/projects">
    <strong>Projects</strong>
    <span>Plan the work and follow it.</span>
</FlCard>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Title` | `string?` | `null` | The heading of a section. Without it the card has no header. |
| `HeadingLevel` | `int` | `2` | The level of the heading, 1 to 6. The host knows where the card sits in the page. |
| `Status` | `RenderFragment?` | `null` | A status beside the title, such as a badge. Needs a `Title`. |
| `Actions` | `RenderFragment?` | `null` | Controls or a short text at the end of the header. Needs a `Title`. |
| `Flush` | `bool` | `false` | Remove the padding of the body for a list or a table. |
| `Footer` | `RenderFragment?` | `null` | Text or the actions of a form, below the body. |
| `Href` | `string?` | `null` | Make the whole card one link. Cannot be combined with `Title`, `Status`, `Actions`, `Footer` or `Flush`. Needs `ChildContent` or a nonblank `aria-label` or `aria-labelledby`. |
| `ChildContent` | `RenderFragment?` | `null` | The body. On a linked card it becomes the link's name, so it needs meaningful text and must hold no interactive element; the card cannot check this. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the section or the link. Your classes are added to its own. A titled section keeps its own name; an untitled one needs `aria-label` or `aria-labelledby`. |

## Keyboard and ARIA

- **Keyboard.** A linked card is one Tab stop; Enter follows it. A section adds none of its own.

## Spec

- **Element.** A `section` with a header, a body and a footer, or one `a` holding a body `span`.
- **Name.** A section is named by its heading through `aria-labelledby` when it has an `id`, or by `aria-label` when it has not. The component never makes up an id. A blank `Title` or a blank `aria-label` is rejected. A link takes its name from its content, or from a nonblank `aria-label` or `aria-labelledby`.
- **Your content.** Content you pass is yours. The card renders it as is and does not check it for meaningful text, nested links or buttons, or an `aria-labelledby` id that exists. Keep a linked card's content non-interactive.
- **Classes.** `fl-card` with `--link`. Parts: `fl-card__header`, `__title`, `__status`, `__actions`, `__body` with `--flush` and, in it, `__intro`, and `__footer`.
- **Tokens.** Radius, border, surface, text and spacing tokens. The card exposes `--fl-card-padding` and `--fl-card-border`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- A linked card is one link and cannot nest other controls; remove ….
- A linked card needs ChildContent, or an aria-label or aria-labelledby with text, to have a name.
- Title must contain text; omit it for a card with no header.
- HeadingLevel must be from 1 to 6.
- Actions and Status sit beside the Title; supply a Title.
- A card section needs a Title, or an aria-label or aria-labelledby.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
