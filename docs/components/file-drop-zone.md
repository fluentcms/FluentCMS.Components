# File drop zone

Takes one file or several, by a drop or through the dialog of the browser, and lists them while the host sends them. The control is a native file input, so the keyboard does everything a drop does. Without an interactive mode it is the plain file input, which posts with its form.

- **Components:** `FlFileDropZone`, `FlFileList`
- **Level:** Interactive. It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Level and the static fallback

- **Level.** The script of the package sets `data-fl-dragover` on the area while files are held over it, and keeps focus in the zone when a file leaves the list. It gives the files dropped or pasted on an element marked with `data-fl-file-drop` or `data-fl-file-paste` to the input of the zone that the element names, and sets `data-fl-dragover` on that element while files are held over it. A click in a trigger opens the dialog of its input, and `data-fl-file-drag` on the root of the page, while files are held over it, shows the area of `AreaOnDrag`. It reads, sends and refuses nothing. The files, their checks and their statuses are in .NET, and sending is the host's.

## Examples

### One file

Without `Multiple` the zone holds one file, and a new choice takes the place of the old one. A file that is refused leaves the one held where it is. This zone has no `OnFilesAdded`: the file waits, as it would for the form around it to be saved.

```razor
<FlField Label="Logo" Help="Shown in the header of the site.">
    <FlFileDropZone @bind-Value="_logo" name="logo" MaxSize="1048576"
                    Accept="image/png,image/svg+xml" Help="PNG or SVG, up to 1 MB" />
</FlField>

@code {
    private IReadOnlyList<FlFile> _logo = [];
}
```

### With no script

In static rendering the zone is a plain file input with its `name`, `accept`, `multiple` and `disabled`, and the browser sends its files with the form. The form needs `method="post"` and `enctype="multipart/form-data"`. This one posts to a test address of the gallery, which answers with the field, the name and the length of each file it was sent, and keeps nothing.

```razor
<form method="post" action="upload" enctype="multipart/form-data">
    <AntiforgeryToken />
    <FlField Label="Documents">
        <FlFileDropZone @bind-Value="_files" name="documents" Multiple Accept=".txt,.pdf" Help="TXT or PDF" />
    </FlField>
    <FlButton Type="FlButtonType.Submit" Variant="FlButtonVariant.Primary">Upload</FlButton>
</form>

@code {
    private IReadOnlyList<FlFile> _files = [];
}
```

### Files from outside the zone

A page can take files that are dropped anywhere on a surface of its own, or pasted while focus is in it, such as a screenshot. The host marks the element with `data-fl-file-drop` or `data-fl-file-paste`, or both, and gives each the `id` of the zone. The files go to the zone as a choice of the user does: `Accept`, `MaxSize`, `MaxFiles` and `Multiple` apply alike, and the host hears `OnFilesAdded`. Nothing is listened to for a zone: the script of the package has one listener on the document for each event, and finds the zone by its id when a file comes.

The innermost marked element whose zone takes files wins, so two zones never receive one drop. A disabled zone takes nothing and the next marked element around it does. Text pasted into a field, a text area or an editable element stays the field's, also when the clipboard holds a file as well; elsewhere a file goes before text. A file dropped on a marked element never opens in the page, also when no zone takes it, so an empty `data-fl-file-drop` only keeps the page where it is.

```razor
@* The surface takes drops and pastes for the zone whose id it names, while _on is true. *@
@* The element around it names no zone, as the main of a layout may: a file dropped there does not open in the page. *@
<div data-fl-file-drop>
    <FlButton Pressed="_on" OnClick="@(() => _on = !_on)">Take files on the surface</FlButton>
    <section tabindex="0" aria-label="Media"
             data-fl-file-drop="@(_on ? "media" : null)" data-fl-file-paste="@(_on ? "media" : null)">
        <p>Drop files anywhere in this section, or put focus on it and paste.</p>
        <FlField Label="Media">
            <FlFileDropZone id="media" @bind-Value="_files" Multiple MaxFiles="3" MaxSize="1048576"
                            Accept=".png,.jpg,.jpeg,.pdf,.txt" OnFilesAdded="Send" OnRetry="Retry" OnRemove="Cancel" />
        </FlField>
    </section>
    <p>The host heard: @_heard</p>
</div>

@code {
    private bool _on = true;
    private string _heard = "nothing";
    private IReadOnlyList<FlFile> _files = [];

    // A host sends the files here: it reads file.BrowserFile, and sets Status, Progress and Error as it goes.
    private void Send(IReadOnlyList<FlFile> added) => _heard = $"added {string.Join(", ", added.Select(file => file.Name))}";
    private void Retry(FlFile file) => _heard = $"retry {file.Name}";
    private void Cancel(FlFile file) => _heard = $"removed {file.Name}";
}
```

### A button in place of the area

A zone with child content draws it in place of its area: the button of the host opens the dialog of the browser, and Tab and Enter reach it as any button. The zone then draws no list. A `FlFileList` lists its files where the host puts it, with the same statuses, progress and actions, bound to the same value. `AreaOnDrag` shows the area over the page while files are held over it, and a drop there goes to the zone; it is off here until Area over the page turns it on, since it takes every drop on the page. A label of the zone, here an `aria-label`, names the plain input of static rendering.

```razor
<FlButton Pressed="_overlay" OnClick="@(() => _overlay = !_overlay)">Area over the page</FlButton>
<div class="fl-card" data-fl-file-drop="library">
    <div class="fl-card__header">
        <h3 class="fl-card__title">Media library</h3>
        <FlFileDropZone id="library" aria-label="Upload" @bind-Value="_files" Multiple MaxFiles="3" MaxSize="1048576"
                        AreaOnDrag="_overlay" OnFilesAdded="Send" OnRetry="Retry" OnRemove="Cancel">
            <FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Upload">Upload</FlButton>
        </FlFileDropZone>
    </div>
    <div class="fl-card__body">
        <FlFileList @bind-Files="_files" OnRetry="Retry" OnRemove="Cancel" />
        <p>The host heard: @_heard</p>
    </div>
</div>

@code {
    private bool _overlay;
    private string _heard = "nothing";
    private IReadOnlyList<FlFile> _files =
    [
        new("invoice", "invoice-2026-11.pdf", 188416) { Status = FlFileStatus.Done },
        new("photo", "team-photo.png", 734003) { Status = FlFileStatus.Failed, Error = "The connection was lost." },
    ];

    // A host sends the files here: it reads file.BrowserFile, and sets Status, Progress and Error as it goes.
    private void Send(IReadOnlyList<FlFile> added) => _heard = $"added {string.Join(", ", added.Select(file => file.Name))}";
    private void Retry(FlFile file) => _heard = $"retry {file.Name}";
    private void Cancel(FlFile file) => _heard = $"removed {file.Name}";
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Value / ValueChanged / ValueExpression` | `IReadOnlyList<FlFile>` | | Use `@bind-Value`. The files the zone holds, in the order they came. The zone adds a file for each one the user chooses and takes one out when it is removed; the host changes the status of a file and renders again. |
| `Multiple` | `bool` | `false` | Several files. Without it a new choice takes the place of the file held. |
| `Accept` | `string?` | `null` | The `accept` of the input: extensions, media types or a family such as `image/*`, separated by commas. A drop is not filtered by the browser, so the zone refuses a file that does not match: an extension by the end of the name, a media type by the type the browser reports. That type can be another one than the dialog filtered by, or none, so extensions are the more reliable. |
| `MaxSize` | `long?` | `null` | The largest file, in bytes. A larger one is listed as refused. |
| `MaxFiles` | `int?` | `null` | How many files the zone holds, with `Multiple`. Further ones are listed as refused; refused files do not count. |
| `MaxBatch` | `int` | `100` | How many files of one choice the zone looks at, with `Multiple`. The rest get no row and reach no callback; a line under the area counts them: 12 more files were not added. It bounds the work of a choice, such as a folder of photos, and not the files the zone holds, which is `MaxFiles`. It is no limit on what the host is sent: the server caps the number of files and the length of each stream it reads, and on Interactive Server a very large choice still meets the size limit of a SignalR message. |
| `Title` | `string?` | `Drop files here, or browse` | The words in the area. |
| `Help` | `string?` | `null` | What the zone takes, under the title, and part of the description of the input. |
| `Disabled` | `bool` | `false` | The input and the actions of the files are off, and the input is not posted. |
| `OnFilesAdded` | `EventCallback<IReadOnlyList<FlFile>>` | | The files of one choice that were not refused. The host starts to send them here, or leaves them for later. A file the host does not hold once its handlers for the choice are done can no longer be read. |
| `OnRetry` | `EventCallback<FlFile>` | | The user asked for a failed file again. A failed file has the action only when this is set. |
| `OnRemove` | `EventCallback<FlFile>` | | A file left the zone: removed, cancelled while it was sent, or replaced. The host stops sending it. |
| `ChildContent` | `RenderFragment?` | `null` | A trigger in place of the area, such as a button: a click in it opens the dialog of the browser. The zone then draws no list; place a `FlFileList`. The trigger is the control for the keyboard and for assistive technology, so name it, and disable it with the zone. |
| `AreaOnDrag` | `bool` | `false` | With a trigger: the area shows over the page while files are held over it, and a drop on it goes to the zone. |
| `FocusAsync(bool preventScroll = false)` | `ValueTask<bool>` | | Method. Moves focus to the file input of the zone. With `ChildContent` the input is out of the tab order and it answers `false`: focus the button of the host. It answers `false` where nothing took focus: the page is not interactive, or the zone is disabled, or the element is gone. It never runs by itself. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | An `id`, a `name` and label and description references go to the input. A host `name` wins; your class goes on the block. A `form` names the form the files post with. |

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `FlFileList.Files / FilesChanged` | `IReadOnlyList<FlFile>` | `empty` | Use `@bind-Files`, on the value the zone is bound to. The list takes a file out when it is removed. |
| `FlFileList.Disabled` | `bool` | `false` | The actions of the files are off. |
| `FlFileList.OnRetry` | `EventCallback<FlFile>` | | As on the zone: a failed file has Try again only when this is set. |
| `FlFileList.OnRemove` | `EventCallback<FlFile>` | | As on the zone: a file left the list. A refused file leaves without it. |
| `FlFileList.AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the list. An `aria-label` takes the place of its name, Files. |

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `FlFile.Id` | `string` | | Unique in the zone. The zone makes one for a chosen file. |
| `FlFile.Name, Size, ContentType` | `string, long, string?` | | What the browser says about the file. None of it is proof of what the file holds. |
| `FlFile.BrowserFile` | `IBrowserFile?` | `null` | The file in the browser, to read with `OpenReadStream`, whose own size limit the host sets. It is null on a file the host listed itself. |
| `FlFile.Status` | `FlFileStatus` | `Added` | Added, Sending, Done, Failed or Rejected. The host sets the first four; the zone sets Rejected. |
| `FlFile.Progress` | `double?` | `null` | From 0 to 1 while the file is sent, or null when the end is not known. |
| `FlFile.Error` | `string?` | `null` | Why the file failed or was refused. |
| `FlFile (any property)` | `class` | | A file is a class the host changes in place. A change to it, such as `Status`, `Progress` or `Error`, is seen at the next render of the zone, so the host calls `StateHasChanged` after it sets one. |

## Keyboard and ARIA

- **ARIA and keys.** The control is the native file input, named by the label of its field, with the hint in `aria-describedby`. Tab moves to it; Space or Enter opens the dialog of the browser. The list has a name and `aria-live="polite"`, and the count of the files beyond `MaxBatch` has `role="status"`. A file that is being sent has `aria-busy`, and its progress bar is named after it. Each action is a button named after its file: Cancel, Remove, Try again. After a file is removed, focus moves to the file that follows it, or to the input. With a trigger the input is out of the tab order and hidden from assistive technology, and the button of the host is the control; in a list of its own, focus moves to the last file when none follows.

## Spec

- **Element.** A block with the area, which holds an icon, a title, a hint and the `input type="file"` that lies over all of it, and a list with one item for each file. The progress of a file is a `FlProgress`, and its actions are icon buttons. In static rendering the block holds the input alone, and the hint under it. With a trigger, the block holds the trigger with the input unseen in it, the hint, and the area for files held over the page; the list is a `FlFileList` of its own.
- **Classes.** fl-file-drop-zone; parts fl-file-drop-zone__area, \_\_icon, \_\_title, \_\_browse, \_\_hint, \_\_more, \_\_input, \_\_list, \_\_file (with --done and --failed), \_\_status, \_\_name, \_\_meta, \_\_error, \_\_progress and \_\_actions. The icon and the title for files held over the area carry --over. A zone with a trigger has \_\_trigger, and the area over the page \_\_area with --page. `FlFileList` is the \_\_list on its own.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- MaxSize and MaxFiles must be greater than 0, or omitted.
- MaxBatch must be greater than 0.
- A FlFileDropZone takes one file unless Multiple is set, so MaxFiles needs Multiple.
- AreaOnDrag shows the area of a FlFileDropZone that has a trigger in its place, so it needs ChildContent.
- The files of a FlFileDropZone must have unique ids.
- FlFileDropZone takes its files from the browser, not from text. (`NotSupportedException`)
- The files of a FlFileList must have unique ids.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)
