# Alert

A message that stays in the page until it is no longer true, or until it is closed. It speaks about the page, or about the part of the page it sits in. The tone goes with an icon and with words that say the same thing, so the colour is never the only sign.

- **Components:** `FlAlert`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The close button posts a form, or calls the host in an interactive mode; with neither it is not drawn.

## Examples

### Tones

Neutral, info, success, warning, danger and pending: the soft fill of the tone, its border, and its text colour for the icon and the words. These alerts are part of the page when it loads, so they are content of the page, not updates.

```razor
<FlAlert Tone="FlTone.Warning">The workspace has 48 of its 50 members.</FlAlert>
```

### Parts

An icon, a title, a text and actions as small buttons. Each part but the words is optional. The text is a block, so a paragraph or two may go in it.

```razor
<FlAlert Tone="FlTone.Warning" Title="The plan reaches its limit">
    <ChildContent>A new member cannot be invited once the limit is reached.</ChildContent>
    <Actions><FlButton Size="FlSize.Small" Href="/plans">See the plans</FlButton></Actions>
</FlAlert>
```

### Routine and urgent

A routine alert has `role="status"`, a polite live region. An urgent one has `Assertive`, which gives it `role="alert"`, an assertive one. Keep urgent for an error that appears after an action. How a screen reader speaks either differs between readers and browsers, and this page does not claim any speech: it shows which elements exist and when.

An alert that is in the page from the start is content of the page, not an update. These two are such alerts; a reader finds them where they stand.

A message that arrives later is an update, and a live region reports changes to what it holds, so the region has to be in the page before the message. The host puts the region in, empty and with no box of its own, and puts alerts into it with `Announce="false"`, which leaves the alert without a role: the region is the only live element in this markup. A region holds the current message, and the host replaces it with the next one instead of adding to a list, so a reader is not handed earlier messages again. Whether and how any of it is spoken depends on the screen reader and the browser, and is not checked here. The buttons need an interactive mode and are disabled in static mode.

```razor
@* In the page from the start: content, found where it stands. *@
<FlAlert Tone="FlTone.Danger" Assertive Title="The changes were not saved">The connection was lost.</FlAlert>

<FlButton Disabled="@(!RendererInfo.IsInteractive)"
          OnClick="@(() => saved = [new(++next, $"The changes were saved (update {next}).")])">Save</FlButton>
<FlButton Disabled="@(!RendererInfo.IsInteractive)"
          OnClick="@(() => failures = [new(++next, $"The connection was lost (attempt {next}).")])">Fail</FlButton>

@* Updates: the region is in the page before any message and holds the current one; the alert inside has no role of its own. *@
<div role="status">
    @foreach (var message in saved)
    {
        <FlAlert @key="message.Id" Announce="false" Tone="FlTone.Success">@message.Text</FlAlert>
    }
</div>
<div role="alert">
    @foreach (var message in failures)
    {
        <FlAlert @key="message.Id" Announce="false" Tone="FlTone.Danger">@message.Text</FlAlert>
    }
</div>

@code {
    private Message[] saved = [];
    private Message[] failures = [];
    private int next;

    private sealed record Message(int Id, string Text);
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Tone` | `FlTone` | `Neutral` | Neutral, Info, Success, Warning, Danger or Pending. Accent is rejected. |
| `Title` | `string?` | `null` | The first line, in a heavier weight. With an `id` on the alert, the title is its name through `aria-labelledby`, with the id `…-title`. |
| `ChildContent` | `RenderFragment?` | `null` | The text, in a block. An alert needs a title or a text. |
| `Actions` | `RenderFragment?` | `null` | Small buttons or links under the text. |
| `Icon` | `FlIconDefinition?` | `the icon of the tone` | Another icon. `NoIcon` leaves it out. |
| `Assertive` | `bool` | `false` | `role="alert"` in place of `role="status"`. Cannot go with `Announce="false"`. |
| `Announce` | `bool` | `true` | With `false` the alert has no role: plain content for a live region the host has put in the page, or a lasting fact that is not an update. |
| `Dismissible` | `bool` | `false` | Draw a close button. Needs `OnDismiss` or `DismissSubmit`. |
| `OnDismiss` | `EventCallback` | `None` | Run when the button is pressed. The button is drawn only in an interactive mode. |
| `DismissSubmit` | `bool` | `false` | Make the button submit the form it is in. Works in static rendering. |
| `DismissAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Attributes for the button, such as `name`, `value`, `form` or `formaction`. Its type, class and name (`aria-label` and `aria-labelledby`) stay the component's. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the alert; your classes are added. The role is set by `Assertive` and `Announce`. A name you give with `aria-label` or `aria-labelledby` stays, unless the title, through an `id`, names the alert. |

## Keyboard and ARIA

- **Keys.** The close button is named Close (`FlText.Close`), and takes Enter and Space. Focus after it closes is the host's. Actions are buttons or links with their own names.

## Spec

- **Element.** A `div` with `role="status"`, or `role="alert"`, or no role with `Announce="false"`. The icon is an `fl-icon` hidden from assistive technology, the title is a `p`, the text a `div`, and the close button a `button`.
- **Announcing.** The alert is the live region, unless `Announce="false"` puts it inside one of the host's. Content that is in the page from the start is not an update. A message that comes later is reported by a region that was already in the page, and how it is spoken depends on the screen reader. The component never wraps or nests a live region, takes no part in the host's, and ignores `aria-live`, `aria-atomic` and `aria-relevant` on the alert, so the host's region stays the one owner. A region should hold one current message.
- **Classes.** `fl-alert` with `--info`, `--success`, `--warning`, `--danger`, `--pending`; parts `fl-alert__content`, `__title`, `__text`, `__actions`, `__close`.
- **Tokens.** The soft, border and text colours of each tone, hover and pressed, the inset, gap and radius, the focus ring. Own: `--fl-alert-bg`, `-border`, `-fg`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- An alert has no Accent tone; use Neutral, Info, Success, Warning, Danger or Pending.
- Title must contain text; omit it for an alert with only a message.
- An alert needs a Title or ChildContent: the words say what the tone means.
- An urgent alert has to announce itself; Assertive and Announce=false cannot go together.
- Choose Icon or NoIcon, not both.
- … is for a dismissible alert; set Dismissible.
- Choose OnDismiss or DismissSubmit, not both.
- A dismissible alert needs OnDismiss (interactive) or DismissSubmit inside a form (static); otherwise its button does nothing.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
