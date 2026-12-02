# Tooltip

A short text for a control that already has a name, shown when the control is pointed at or takes focus from the keyboard. A touch cannot point, so a tooltip is never the only way to learn something. It is not the name of a button, not a menu and not a dialog: it holds text only, and focus never enters it.

- **Components:** `FlTooltip`
- **Level:** Native. Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.

## Level and the static fallback

- **Level.** Native, through interest invokers. A browser that has them shows and hides the tooltip with no script. In a browser without them the script of the library does it, found by the feature and never by the name of the browser, and it also hides the tooltip when the control is used. The script shows the tooltip as a popover with its control as the source, so the stylesheet places it in every browser.
- **With no script.** In a browser without interest invokers no tooltip appears. The control keeps its name and its description, which are in the markup. A shortcut that only the tooltip shows is not seen, so the control also carries it in `aria-keyshortcuts`.

## Examples

### On an icon-only button

The button keeps the name that its `Label` gives it; the tooltip does not replace it. A tooltip that only repeats that name is marked `RepeatsName`, so that the button does not list it as a description and a screen reader says the name once. A shortcut is shown after the text, and the button tells it to assistive technology in `aria-keyshortcuts`.

```razor
<FlTooltip Text="Bold" Shortcut="Ctrl+B" RepeatsName Context="trigger">
    <FlButton IconOnly Icon="FlIcons.Bold" Label="Bold" aria-keyshortcuts="Control+B" @attributes="trigger.Attributes" />
</FlTooltip>
```

### A description

A tooltip that adds something is the description of its control. The control lists it in `aria-describedby` from the first render, whether the tooltip shows or not, so the description does not depend on the script. The text wraps at 256 pixels, which is as long as a tooltip gets; anything longer belongs in the page or in a popover.

```razor
<FlTooltip Text="Copy a link to this project that every member of the workspace can open" Context="trigger">
    <FlButton IconOnly Icon="FlIcons.Link" Label="Copy link" @attributes="trigger.Attributes" />
</FlTooltip>
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Text` | `string` | | Required. Text only: no link and no button, since focus cannot enter a tooltip. |
| `Shortcut` | `string?` | | A shortcut, shown after the text as a key. The control tells it to assistive technology with `aria-keyshortcuts`. |
| `Placement` | `FlTooltipPlacement` | `Above` | `Above`, `Below`, `Start` or `End`. The browser takes the other side where the asked one has no room. |
| `RepeatsName` | `bool` | `false` | Set it when the text is the name of the control. The control then does not list the tooltip in `aria-describedby`. |
| `ChildContent` | `RenderFragment<FlTooltipTrigger>` | | Required. The control the tooltip belongs to: a button or a link, which is what `interestfor` works on. It takes the attributes of the context with `@attributes="trigger.Attributes"`: `interestfor` and, unless the text repeats the name, `aria-describedby`. A control that has references of its own writes `trigger.TooltipId` into them. |
| `id` | `string` | | Optional, as an attribute. Without one the id comes from the text, with a number for a text that is used again. Tooltips with the same text in separately rendered parts of one page, such as two interactive islands, cannot be told apart and each need an id. |

## Keyboard and ARIA

- **ARIA and keys.** The tooltip pattern. The control has a name of its own and lists the tooltip in `aria-describedby`. Shown after a short delay when the control is pointed at, and when it takes focus from the keyboard. Hidden when the pointer leaves, when focus leaves and on Escape, which is the browser's in every engine. It stays while the pointer is on the tooltip itself, so a magnified view can reach it.

## Spec

- **Element.** `<div class="fl-tooltip" role="tooltip" popover="hint">`, after its control. The control is a `<button>` or an `<a>` and names it with `interestfor`. A shortcut inside is a `<kbd>`. Nothing wraps the two, and the tooltip is a block element, so the pair belongs where a `<div>` may stand: a toolbar, a header or a cell, not the middle of a paragraph.
- **Touch.** A touch does not point. The script shows nothing for a touch, and what a browser with interest invokers does on a long press is its own.
- **Classes.** `fl-tooltip`; `fl-tooltip--below`, `--start`, `--end`; part `fl-tooltip__shortcut`
- **Tokens.** `--fl-tooltip-area`

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlTooltip needs a Text.
- FlTooltip needs its control as ChildContent; the control takes the attributes of the context.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
