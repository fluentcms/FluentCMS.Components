# Toast

A short report of something that just happened, which lies over a corner of the view for a moment. Code raises it through `IFlToastService`, and one `FlToastRegion` draws it. It may offer one way back, such as Undo, and it never holds the only copy of something: what must be read is an alert in the page.

- **Components:** `FlToastRegion`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** Interactive: a toast is raised by code while the page lives. Where nothing is interactive the region renders nothing, and the result is an alert in the page that comes back.

## Examples

### Raise a toast

Each button raises one toast in the region at the corner of this view. The icon carries the tone. A toast of one line has its action beside the text, and a toast with a second line has it under the text. An error is read at once and stays until it is closed; the others are read when the reader is free. Nothing runs where the page is not interactive, so the buttons are disabled there: see [the static result](toast.md).

To look at them side by side, this button raises every tone and every shape, each until it is closed.

```razor
@inject IFlToastService Toasts

<p>Projects: @string.Join(", ", _projects)</p>
<FlButton Disabled="@(!RendererInfo.IsInteractive || _projects.Count == 0)" OnClick="Delete">Delete</FlButton>
<FlButton Disabled="@(!RendererInfo.IsInteractive)" OnClick="Failed">Save without a connection</FlButton>

@code {
    private readonly List<string> _projects = ["Website", "Handbook"];

    private void Delete()
    {
        string project = _projects[^1];
        _projects.Remove(project);
        Toasts.Show(new FlToastMessage
        {
            Title = "Project deleted",
            ActionLabel = "Undo",
            OnAction = EventCallback.Factory.Create(this, () => _projects.Add(project)),
        });
    }

    private void Failed() => Toasts.Show(new FlToastMessage
    {
        Title = "The changes were not saved",
        Text = "The connection was lost. What you typed is still in the form.",
        Tone = FlTone.Danger,
    });
}
```

### While a dialog is open

A modal dialog makes the page behind it inert, and that would include the toasts: they could be seen and not pressed. So while a modal dialog is open the script of the package puts the region inside that dialog, over it, and puts it back when the dialog closes. Undo and the close button work with the pointer and with the keyboard: Tab reaches them after the last control of the dialog. This one is given twenty seconds.

```razor
@inject IFlToastService Toasts

<FlButton command="show-modal" commandfor="team">Edit the team</FlButton>
<FlDialog id="team" Title="Edit the team" @bind-Open="_open">
    <ChildContent>Undo ran @_restored times.</ChildContent>
    <Footer>
        <FlButton OnClick="RemoveMember">Remove a member</FlButton>
        <FlButton Variant="FlButtonVariant.Primary" OnClick="Save">Save and close</FlButton>
    </Footer>
</FlDialog>

@code {
    private bool _open;
    private int _restored;

    // Raised while the dialog is open: the region is in the dialog, and Undo can be pressed.
    private void RemoveMember() => Toasts.Show(new FlToastMessage
    {
        Title = "Member removed",
        ActionLabel = "Undo",
        OnAction = EventCallback.Factory.Create(this, () => _restored++),
    });

    // The dialog closes in the same render: the toast is drawn in the page.
    private void Save()
    {
        _open = false;
        Toasts.Show(new FlToastMessage { Title = "Team saved", Tone = FlTone.Success });
    }
}
```

### Region

An application has one region, in its layout or its shell, inside what is interactive. `Position` names its corner; the edges are logical, so the end is the left in a right-to-left page. The service belongs to one scope, which is one circuit or one WebAssembly application: the toasts of one user are never drawn for another. The service holds the toasts, so a region that leaves the page loses none: their time runs on, and a region that comes back draws what is left.

```razor
@* Program.cs, of the server and of the client: builder.Services.AddFluentCmsComponents(); *@

@* The layout, inside what is interactive, after the shell. One region for the application. *@
<FlToastRegion Position="FlToastPosition.BottomEnd" />
```

### Limit

Errors stay until they are closed, so a run of failures stacks them without an end. `Limit` is the most toasts the region draws at once. When one more comes, the oldest leaves, whatever its tone, and its action is not run: the newest is the one a reader has just heard of. A toast that was drawn was read when it came. One that leaves before it was ever drawn, because several came in one moment, still has its words read in its list, unseen, as an announcement. By default there is no limit.

```razor
@* At most three toasts: the oldest leaves when a fourth comes. *@
<FlToastRegion Limit="3" />
```

## Parameters

`FlToastRegion`:

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Position` | `FlToastPosition` | `BottomEnd` | The corner of the view: `BottomEnd`, `BottomStart`, `TopEnd` or `TopStart`. The newest toast is the one nearest to the corner, and the errors lie beyond the others. |
| `Label` | `string?` | `null` | The name of the region. By default the text of `FlText.ToastRegionNotifications`. |
| `Limit` | `int?` | `null` | The most toasts drawn at once, 1 or more. One more makes the oldest leave without its action; one that was never drawn is still read. Announcements do not count. With none, every toast is drawn. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Other attributes go on the region. Your classes are added to its own. The role, the name, `popover` and the live attributes are the component's. |

`FlToastMessage`, which `IFlToastService.Show` takes:

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Title` | `string` | `required` | What happened, in a few words. |
| `Text` | `string?` | `null` | A second line. With it the action goes under the text. |
| `Tone` | `FlTone` | `Neutral` | `Neutral`, `Info`, `Success`, `Warning` or `Danger`. `Danger` is an error: it is read at once and stays until it is dismissed. |
| `ActionLabel` | `string?` | `null` | The words of the one action, such as Undo. It goes with `OnAction`. |
| `OnAction` | `EventCallback` | `None` | What the action runs. It is called once at most, and the toast leaves when it is pressed. A toast with an action stays until it is closed or its action is used, unless it has a `Duration` or is not `Dismissible`. Make it with `EventCallback.Factory.Create(this, Undo)`, so that your component renders again afterwards. |
| `Duration` | `TimeSpan?` | `null` | How long the toast stays: five seconds by default, until it is closed when it has an action, and `Timeout.InfiniteTimeSpan` for one that stays until it is closed. An error takes none, and a timer counts 49 days at most. |
| `Dismissible` | `bool` | `true` | Whether the toast has a close button. A toast that stays always has one. |

`IFlToastService` has three methods. `long Show(FlToastMessage)` raises the toast and returns its number; a message that contradicts itself throws an `ArgumentException`, and after the scope has ended it does nothing and returns 0. `bool Dismiss(long)` takes a toast away before its time without running its action, and returns false when the toast has left already. `bool Announce(string, bool assertive = false)` puts the words, unseen, in the polite or the assertive list of the region, with no toast, for five seconds; it returns false, and adds nothing, where no region is drawn. Decision record 0012 has the rules, and decision record 0022 those of `Limit`.

## Keyboard and ARIA

- **ARIA and keys.** The list of errors has `aria-live="assertive"` and the other `aria-live="polite"`, so a toast is read once, when it is added, and nothing is read when it leaves. A toast has no role of its own. Focus does not move to a toast. Tab reaches the action and the close button of each toast in the order of the page, where the region stands; inside a modal dialog they come after its last control. Enter and Space press them. The close button is named Close. When a toast that had focus leaves, focus goes back to the control that had it before.

## Spec

- **Element.** The region is a `div` with `role="region"`, a name and `popover="manual"`, which the script of the package keeps shown, so that it lies in the top layer. It holds two lists, each a live region that is in the page before a toast is. A toast is a `div` with its icon, its title in a `p`, an optional second `p`, an optional small `FlButton` for the action and a `button` that closes it. Around the region is a `div` that is no box and keeps the place of the region in the page.
- **Announcements.** An announcement is a `p` with `fl-toast-region__announcement` and `fl-visually-hidden` in the list of its politeness. It has no role and nothing to press, and is read once, when it is added. The same words announced twice are read twice. Whether a screen reader says it is checked by hand (issue 99) and in real Safari (issue 142), not by the browser tests.
- **Modal dialogs.** While a modal dialog is open the region is a child of that dialog, the topmost if there are several, so that it is neither inert nor behind the backdrop. It returns to its place when the dialog closes or is removed. Decision record 0008 has the reasons.
- **Motion.** A toast fades in and rises by 8 pixels. It leaves at once. Under reduced motion it appears in place.
- **Classes.** `fl-toast-region` with `--top` and `--start`, its parts `__list` and `__announcement`, and `fl-toast-region-home` around it. `fl-toast` with `--info`, `--success`, `--warning` and `--danger`; parts `__content`, `__title`, `__text`, `__actions` under the text, `__action` beside it and `__close`.
- **Tokens.** Raised surface, border and text colours, the text colour of each tone, the medium shadow, the large radius and the normal duration. Own: `--fl-toast-region-width`, `-margin`, `-block-start`, `-block-end`, `-inline-start`, `-inline-end` and `-flow`; `--fl-toast-icon` and `--fl-toast-rise`.
- **Not here.** No list of past notifications, no sound, no logging and no delivery to another user or device. A toast lives in one scope and is gone when it leaves.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlToastRegion draws the toasts of the service that AddFluentCmsComponents() registers. Call it where the services of the application are set up.
- FlToastRegion draws the toasts of the library's own IFlToastService. Another implementation is registered, so it has nothing to draw: render your own region for that service, or register none.
- Limit must be 1 or more; omit it to draw every toast.
- An announcement needs words. (`ArgumentException`)
- A toast needs a Title: it says what happened. (`ArgumentException`)
- Text must contain text; omit it for a toast of one line. (`ArgumentException`)
- A toast has no Accent or Pending tone; use Neutral, Info, Success, Warning or Danger. (`ArgumentException`)
- ActionLabel and OnAction go together: the action needs its words and what it runs. (`ArgumentException`)
- Duration must be more than zero, or Timeout.InfiniteTimeSpan for a toast that stays. (`ArgumentException`)
- Duration is longer than a timer can count; use Timeout.InfiniteTimeSpan for a toast that stays. (`ArgumentException`)
- An error stays until it is dismissed; it takes no Duration. (`ArgumentException`)
- A toast that stays needs its close button; leave Dismissible set. (`ArgumentException`)

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
