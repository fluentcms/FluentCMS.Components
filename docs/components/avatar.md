# Avatar

A person, or a thing that acts like one, as initials, an image or an icon. Beside a name it is decoration. Alone it carries the name, spoken once. It never takes focus: put it in a link or a button when it should do something.

- **Components:** `FlAvatar`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** It renders the same markup in every render mode; the category comes from the name by a fixed rule, so it does not change at interactive takeover.

## Examples

### Content

Initials on a category colour, an image over its initials, an icon, and the neutral fill. When the image fails to load, the initials underneath show. The failed one here points at a file that does not exist.

```razor
<FlAvatar Person="Jonas Weber" Category="1" />
<FlAvatar Person="Ada Lindqvist" Src="/people/ada.png" />
<FlAvatar Person="Automation" Icon="FlIcons.Bot" />
```

### Beside a name

Beside the name it stands for, the avatar is `Decorative`: hidden from assistive technology, so the name is not read twice. A name over a quieter line is a `span` with `fl-avatar__text` after the avatar, or on its own in a row of a list, a table cell or a menu: the name first, then a `small`. It needs no avatar. It takes the room the row leaves, and each line is cut where the row ends.

When the avatar is the only thing in a link, name the link with hidden text and keep the avatar decorative. An `aria-label` would not contain the initials a person sees, which voice control needs. The link has the name and the focus ring.

```razor
<span class="fl-cluster fl-cluster--nowrap">
    <FlAvatar Person="Jonas Weber" Size="FlAvatarSize.Small" Decorative />Jonas Weber
</span>
<a href="/people/jonas">
    <FlAvatar Person="Jonas Weber" Decorative />
    <span class="fl-visually-hidden">Profile of Jonas Weber</span>
</a>
```

### In a group

A group is the existing `fl-avatar-group` class on markup you write, not a component. It overlaps its avatars and ends with a count of the rest. Name the group with how many there are, and the count avatar with what it stands for. `Initials` sets the text of that count.

```razor
<span class="fl-avatar-group" role="group" aria-label="Members: 7">
    <FlAvatar Person="Jonas Weber" />
    <FlAvatar Person="3 more members" Initials="+3" Category="0" />
</span>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Person` | `string?` | `null` | The accessible name, and the source of the initials and the category. Required unless the avatar is decorative. |
| `Initials` | `string?` | `null` | Text to show in place of the initials taken from the name, such as `+3`. |
| `Src` | `string?` | `null` | An image over the initials, from an address your content security policy allows. Use a square picture. The initials stay visible while it loads and if it fails. The image is decorative: the avatar is already named. |
| `Icon` | `FlIconDefinition?` | `null` | A drawing in place of initials. Not with `Initials`. An `Src` image may cover it. |
| `Size` | `FlAvatarSize` | `Medium` | Small, Medium, Large or ExtraLarge. |
| `Category` | `int?` | `null` | 1 to 6, or 0 for neutral. When absent, chosen from the name for initials, and neutral for an icon. |
| `Decorative` | `bool` | `false` | Hide it from assistive technology. Use beside the name or inside a named link. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the span. Its role, name, hidden state and focus stay the component's. Your classes are added to its own. |

## Keyboard and ARIA

- **ARIA and keys.** Alone: `role="img"` with the name in `aria-label`, so the initials and the image are not spoken again. Decorative: `aria-hidden="true"`. It takes no focus and has no keys.

## Spec

- **Element.** A `span` around the initials, which are in a `span` of their own, or an icon, with an optional `img.fl-avatar__image` that has an empty `alt`. The image sizes itself to the width of the avatar and is centred: a square picture fills the avatar, a taller one is cropped, a wider one leaves a band of the avatar's fill. It has no height of its own because, in measured runs, an `img` with a definite height drew the browser's broken-image glyph over the initials when it failed, and in WebKit a box that hid them; one that sizes itself drew nothing. It uses no inline style, so it paints under a policy of `style-src 'self'; style-src-attr 'none'; img-src 'self'` with script off. Checked in the Playwright builds of Chromium, Firefox and WebKit, not Safari.
- **Classes.** `fl-avatar`; `--s`, `--l`, `--xl`; `--category-1` to `--category-6`; part `fl-avatar__image`; `fl-avatar__text` beside it, for your own name and line; `fl-avatar-group` for your own group markup.
- **Tokens.** Neutral and category colours, and `--fl-avatar-size`, `-font-size`, `-bg` and `-fg`; `--fl-avatar-group-ring` for a group on another surface.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- Category must be 0 (neutral) or from 1 to 6.
- Show Initials or an Icon, not both.
- A decorative avatar still needs a Person or Initials, an Icon or a Src to show.
- Supply a nonblank Person: it is the accessible name. Use Decorative beside a visible name.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
