# Slider

A number chosen along a range, where the place in the range matters more than the exact digits, such as a focal point or a volume. It is a native range input with its value beside it. A number that is typed, or a range too long to point at, is a number input.

- **Components:** `FlSlider`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The range moves with the pointer and the keys and posts its value. In static mode the library's script keeps the value beside the track in step with the thumb and drops a `ValueText` rendered for the old value; where scripting is off, that value shows what was rendered until the form is posted.

## Examples

### Parts

The value beside the track is the number the slider holds. `ValueText` is what a screen reader says for it, such as "40 per cent"; without it, the number is read.

```razor
<FlSlider @bind-Value="volume" aria-label="Volume" />
<FlSlider @bind-Value="opacity" Min="0" Max="1" Step="0.05m" aria-label="Opacity" ValueText="@($"{opacity * 100:0} per cent")" />

@code {
    private int volume = 40;
    private decimal opacity = 0.8m;
}
```

### In a form

This `EditForm` posts as an ordinary form in static mode: the browser posts the number with a dot, so .NET reads it the same in every culture. A read-only slider posts its value through a hidden input. The server refuses a quality under 30.

```razor
@using System.ComponentModel.DataAnnotations

<EditForm EditContext="editContext" FormName="image" OnValidSubmit="Save">
    <DataAnnotationsValidator />
    <FlField Label="Quality" Help="Higher is sharper and larger.">
        <FlSlider @bind-Value="Image!.Quality" ValueText="@($"{Image!.Quality} per cent")" />
    </FlField>
    <FlField Label="Width" Help="Set by the theme.">
        <FlSlider @bind-Value="Image!.Width" Min="320" Max="1920" Step="80" ReadOnly />
    </FlField>
    <FlButton Type="FlButtonType.Submit">Save</FlButton>
</EditForm>
<p role="status">@saved</p>

@code {
    [SupplyParameterFromForm(FormName = "image")] private ImageSettings? Image { get; set; }
    private EditContext editContext = default!;
    private string? saved;

    protected override void OnInitialized() =>
        editContext = new EditContext(Image ??= new()) { ShouldUseFieldIdentifiers = true };

    private void Save() => saved = $"Saved quality {Image!.Quality}, width {Image.Width} px.";

    public sealed class ImageSettings
    {
        [Range(30, 100, ErrorMessage = "Choose a quality of at least 30.")] public int Quality { get; set; } = 80;
        public int Width { get; set; } = 1280;
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value` | `TValue` | `default` | Bind with `@bind-Value`; it changes while the thumb moves. `TValue` is `int`, `long`, `short`, `float`, `double` or `decimal`; a range always holds a value, so a nullable type throws. |
| `Min` | `decimal` | `0` | The native `min`. |
| `Max` | `decimal` | `100` | The native `max`; greater than `Min`. |
| `Step` | `decimal` | `1` | The native `step`; greater than zero. |
| `ValueText` | `string?` | `null` | The `aria-valuetext`: the value as words, such as "40 per cent". |
| `ReadOnly` | `bool` | `false` | The value cannot change and is still posted; the range is disabled, and a hidden input carries the value. |
| `Disabled` | `bool` | `false` | Not focusable and not posted. |
| `ParsingErrorMessage` | `string` | `The {0} field must be a number.` | As on the framework's `InputNumber`: the message for a value that is not a number, which a range does not send. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the range input. It answers `false` where nothing took focus: the page is not interactive, or it is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | `class` goes on the wrapper; the rest on the input. A `name` of your own, in any case, replaces the one from the expression. A `form` also goes on the hidden input of a read-only value. |

## Keyboard and ARIA

- **ARIA and keys.** The slider pattern on the native range: arrow keys step, Page Up and Page Down take larger steps, Home and End go to the limits, and in right to left the arrows follow the direction. `ValueText` is the `aria-valuetext`. The value beside the track is `aria-hidden`, since the slider already says it. Read-only is `disabled`: the native range has no `readonly`, and a range that took focus but did not move would be a trap; a screen reader still reads its value.

## Spec

- **Element.** A `span` around a native `input type="range"` and an `output` with the value; when read-only, a hidden `input` with the same name.
- **Classes.** `fl-slider`, `--read-only`; parts `fl-slider__control`, `__value`.
- **Tokens.** `--fl-target-min` for the height of the input, `border-control` for the track, `accent` with its hover and pressed steps for the thumb, `danger-solid` when invalid, the disabled colours with `text-subtle` for a disabled value, `neutral-solid` when read-only, the focus ring around the thumb, and `--fl-slider-track-size`, `-thumb-size`, `-gap`, `-value-size` of its own. In forced colours the track is `CanvasText`, the thumb `Highlight`, and disabled `GrayText`.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlSlider takes int, long, short, float, double or decimal, not '…': a range always holds a value, so it cannot be null.
- The Max of a FlSlider (…) must be greater than its Min (…).
- The Step of a FlSlider must be greater than zero, not ….

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
