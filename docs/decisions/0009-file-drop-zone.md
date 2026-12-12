# 0009. The file drop zone: what is bound, who sends, and what the script adds

Status: accepted, 30 November 2026. A zone may have a trigger in place of its area, and its list may stand alone: [record 0021](0021-a-zone-without-its-area.md).

## Context

`FlFileDropZone` is the last form control of the [implementation plan](../planning/implementation-plan.md) (C-43, issue 95). The design system draws it on `design/system/forms.html`: a dashed area with a file input over all of it, and a list of files with a status, a progress bar and actions. Its spec names `Files` with `@bind-Files`, a `Name`, and a native `<progress>`. Three records already bind it:

- [Record 0004](0004-forms-model.md) gives every input one bound value on `InputBase<TValue>`, with a name that the framework derives or the host supplies.
- [Record 0003](0003-script-policy.md) gives the script one line for this component: `data-fl-dragover` while files are held over the area. It also says that for an Interactive component the script owns the focus and .NET owns the data.
- [Record 0001](0001-render-mode-contract.md) asks for a static fallback that is honest about what it does.

The issue adds what the component must not become: an upload transport, a security boundary in the browser, or a model of the media of a CMS.

## Decision

### One bound value, as every input

- `FlFileDropZone` derives from `InputBase<IReadOnlyList<FlFile>>`. `@bind-Value` holds the files of the zone in the order they came. The name of the input is the one the framework derives from the expression, or the `name` of the host, which wins. An `EditContext` hears each change and marks the input, and `FlField` names and describes it, as for any input.
- This is where the component leaves the drawn spec: `Value` in place of `Files`, and no `Name` parameter. Both follow record 0004, so that a host learns one way to bind and to name.
- `FlFile` has an `Id`, a `Name`, a `Size` and a `ContentType`, which never change, and a `Status`, a `Progress` and an `Error`, which the host sets while it sends the file. The host changes a file and renders again; the list is replaced only when a file comes or goes. The statuses are `Added`, `Sending`, `Done`, `Failed` and `Rejected`. The zone sets the last one and the host the others.
- A host lists a file it already holds by making an `FlFile` itself. Ids are unique in a zone, and a zone that is given two files with one id throws.

### The browser takes the files, the framework reads them, the host sends them

- In an interactive mode the input is the `InputFile` of the framework. A file the user chose is in `FlFile.BrowserFile`, and the host reads it with `OpenReadStream`, whose own size limit the host sets. The library has no script that reads a file and no code that sends one.
- `OnFilesAdded` hands over the files of one choice that were not refused. `OnRetry` says that the user asked for a failed file again; a failed file has that action only when the callback is set. `OnRemove` says that a file left the zone: removed, cancelled while it was sent, or replaced where the zone holds one file. The zone takes the file out of the bound value itself, so the button works with a plain `@bind-Value`, and then tells the host, which stops what it was doing with the file.
- **Each choice retires its input.** The script of the framework keeps the files of an `InputFile` on its element, and forgets them when that element takes new files. A file of an earlier choice could then not be read again, which is exactly what Try again does. So after a choice the zone renders a new input in the place of the one that took it, and keeps the old one in the page, hidden and disabled, for as long as the bound value holds a file it brought. The old input leaves once the host holds none of its files after it has held one. It also leaves when the host has answered the choice and holds none of its files: the handlers of the host for the choice, `ValueChanged` among them, are done, the host has rendered since, and the list it passed refuses the choice, filters out its refused files, or holds the files as data of its own with no `BrowserFile`. No later list brings those files back. A host that stores the new list after an await renders once more with the old one meanwhile, and that does not cost the choice, since the zone waits for the handler. A host that holds a file later, outside its handlers, must hold it before the handlers end. A browser test adds a file that fails, adds another, and tries the first again. Until the new input is in the page, the one that took the choice is busy: on a slow circuit a person could choose again in it, and the framework would forget the first choice. So the script opens no dialog for a busy input, refuses a drop on it, and keeps any later change of it from the framework. Each input raises its choices with its own generation, so a choice the server hears late is kept with the input that holds its files.
- The input of an interactive zone is therefore empty after each choice. It keeps its `name`, but **a form does not carry the files of an interactive zone**: the host sends them. The input is `required` only while the zone holds no file, so that the browser does not ask for a file the zone already has.

### What the zone checks, and what it does not

- `Accept` is the `accept` of the input. The dialog of a browser filters by it, and a drop does not, so the zone checks every file against the same list and refuses one that does not match: an extension against the end of the name, and a media type or a family such as `image/*` against the type the browser reports. A browser may report another type than the one its dialog filtered by, or none at all, so a list of extensions is the more reliable.
- `MaxSize` is the largest file in bytes, and `MaxFiles` is how many files the zone holds when it takes several. A file that is too large, or one too many, is refused. Refused files do not count towards `MaxFiles`.
- A refused file is added to the bound value with the status `Rejected` and the reason in `Error`. It is drawn as a failed row with one action, Remove, and is never handed to the host: it is not in `OnFilesAdded`, and removing it raises no `OnRemove`. The user sees which file was refused and why, which a file that silently disappears would not tell.
- Without `Multiple` a new file takes the place of the one held. A refused file leaves the held one where it is.
- **These checks are a courtesy.** They spare the user a wait. The name, the size and the type of a file are what the browser says, and a request can be made without the page. A server checks the type, the size and the number of what it is sent, and the host passes its own limit to `OpenReadStream`.

### Without an interactive mode: the plain input

- Where no code runs and none will, the block holds the file input alone, with its `id`, `name`, `accept`, `multiple`, `disabled` and `required`, and the hint under it. The browser writes the chosen names beside its button, and the files go with the form, which needs `method="post"` and `enctype="multipart/form-data"`. Nothing pretends to be a drop area: an area whose input is unseen would take a file and show nothing.
- The files the host passes in `Value` are still listed, without buttons, so that a page that comes back after a post can say what was received.
- In the prerender of an interactive mode the area is rendered, so the first interactive render changes nothing. A file chosen in that moment is lost with the rest of the prerendered page, as record 0001 says of every uncaptured edit.
- The gallery proves the post with an address of its own, `upload-check`, which answers with the field, the name and the length of each file. It keeps nothing, and refuses a body over 48 KB, which is less than ASP.NET Core holds of a posted file in memory.

### Progress and what is read

- The bar is an `FlProgress` with the class the zone draws, `fl-file-drop-zone__progress`. The rules of the zone win over those of the bar, so it has the boxes of the design page; from the bar come the name ("Sending site-plan.pdf"), the value, and the travelling fill of a file whose end is not known, which stands still under reduced motion. This is the one place where the markup differs from the drawing, which has a bare `<progress>`. `file-drop-zone.css` sets the track with `background-color`, so that it does not reset the travelling fill of the bar, and gives the bar no outline, so that it has one border in forced colours. The fill of a bar without a value still relies on `progress.css` coming after `file-drop-zone.css`, as it does in the joined stylesheet.
- `Progress` is a fraction from 0 to 1, or null.
- The list is named and is a polite live region, and it is in the page before any file. A file that is added is read. The figure beside the bar is hidden from assistive technology, since the bar says the same, so a file on its way does not speak at every step. A file that is being sent has `aria-busy`.

### What the script adds

Record 0003 keeps its line, and gains one.

- **`data-fl-dragover`** is set on the area while a drag that carries files is over it and the input is not disabled, and is taken away when the drag leaves the area or ends in a drop. The stylesheet shows the second icon and title of the area for it. The drop itself is the browser's: the input lies under the pointer.
- **Focus stays in the zone.** A choice retires the input that had focus, and Remove takes away the button that had it. The script moves focus to the file that is now in the place of the removed one, or to the input when none follows, and from a retired input to the new one. It does so only when focus was on the element that went. This is focus, which record 0003 gives to the script; a call from .NET for each press is what that record forbids.
- The script reads, sends and refuses no file, and holds no list.

## Consequences

- A host has one question to answer: how to send. The zone gives it the file and the three moments, and draws what the host says. Nothing in the library has to change when a host moves from a form post to a chunked upload.
- The bound value holds refused files. A host that counts files, or validates the value, filters on `Status`.
- A page with several choices holds several inputs. They are hidden, disabled and without a name, so they are no controls of a form, and they leave when their files do.
- The area has two classes more than the design page lists: `fl-file-drop-zone__icon--over` and `fl-file-drop-zone__title--over`. The drawing of files held over the area changes the icon and the words in its markup; a component cannot change markup at a drag without a call to .NET, so both pairs are rendered and the stylesheet shows one.
- **Still to be heard.** A file that the host starts to send at once enters the list already busy, and a file that ends changes only the line under its name. Whether a screen reader then reads the new file, and names the file that ended or failed, is a case for the screen reader pass; the markup may need `aria-atomic` on the row or a hidden status that names the file.
- **Not run.** A person dragging files from the desktop with a mouse, a touch drag, and any screen reader. In browser tests the drag events carry a real file, and in Chromium the protocol of the browser performs a real drop of a file from disk; neither is a hand on a pointer. Real Safari was not at hand, as for every record since 0003.

A requirement that would change this record: a form that must carry the files of an interactive zone in a native post. The zone would then keep one input and give up reading an earlier choice again.

## Update: files from outside the zone

Issue 155 asked for files that are dropped on a wider surface of a page, or pasted there, such as a screenshot, to reach a zone by the same path as a drop on its area. A host that looked for "the file input of the zone" could find an input that a choice had retired.

- **The host marks the surface.** `data-fl-file-drop="<id>"` takes drops, and `data-fl-file-paste="<id>"` takes pastes, on that element and in it. The value is the `id` of the zone, which is the `id` of its input. Only the active input has that id: a retired one has none, and the zone renders no other. So the hook depends on no class, no order of inputs and no element kept from before. A surface is turned off by rendering it without the attribute.
- **The files go in as a choice.** The script puts them in the active input and raises `input` and `change`, as the browser does when the user chooses. The framework reads them, and the zone checks `Accept`, `MaxSize` and `MaxFiles` and lists them as for any choice, then retires that input. Without `Multiple` the input gets the first file, as the dialog gives one. A file of an earlier choice is still read from the input it came in, so Try again works after a drop or a paste.
- **One zone for one event.** The innermost marked element whose zone has an active input takes the files. A disabled zone and a zone that is not on the page take nothing, and the next marked element around takes them if its zone can. A zone that is busy for a moment, because its input has just taken a choice and has not been replaced yet, or because the framework does not listen on its new input yet, takes nothing either, and no zone around it does: the files were meant for it. A drop on the area of a zone or on any file input is left to the browser, so it is not taken twice; only a drop on a busy input is refused.
- **A dropped file never opens in the page on a marked element**, also when no zone takes it: the drop is cancelled and nothing is added. An empty `data-fl-file-drop` therefore only keeps the page where it is, for the layout of a page that takes files somewhere.
- **Paste.** In an `input` that takes text, a `textarea` and an editable element, a paste is the control's, also when the clipboard holds files: a field keeps its words and an editor may put in a picture. On any other element in a marked surface, files go before text, and a clipboard with words alone is left alone. The surface needs focus to hear a paste, so it is focusable or holds controls.
- **No listener for a zone.** The script has one listener on the document for each of the drag events and one for `paste`, made once. It finds the zone by its id when a file comes, so a zone that leaves, or a page that is navigated away, leaves nothing listening.
- `data-fl-dragover` is set on a marked surface while files that a zone would take are held over it, for the stylesheet of the host.
- In static rendering the active input is the plain one, and the files a drop or a paste puts in it go with its form. With no script the surface does nothing and the input works as before.

The checks are still a courtesy, and the bar of a file is still indeterminate unless the host gives a fraction.

What was tested, and how: the browser tests run in Chromium in the three render modes. A drop is a real drop of files from disk through Chromium's protocol, and a paste with Control+V reads the browser's real clipboard, written with the async clipboard; the other cases dispatch drag and paste events that carry real files, which shows what the script took or left but runs no default action of the browser. The framework starts to listen on a new input after the render that drew it, a round trip later on the server; the script tells that by the mark the framework puts on the input when it starts, which is not a public contract, and a test fails if a later framework drops it. A hand dragging from the desktop, a paste from another program, a touch drag, Firefox, WebKit and real Safari were not tried.

## Update: a bound on one choice

Issue 351 found that `MaxFiles` bounds the files a zone holds and not the files of one choice. The zone read every file of a choice and made a row for each, refused ones too, so a folder of photos gave hundreds of rows to a host that took three.

- **`MaxBatch` bounds a choice.** The zone looks at the first `MaxBatch` files of a choice, 100 by default, and checks and lists them as before. The rest get no row, are in no `ValueChanged` and no `OnFilesAdded`, and do not keep the input of the choice. The zone counts them in one line over the list, "12 more files were not added.", with `role="status"`. The next choice replaces the line, or takes it away.
- **It is a parameter, not a figure taken from `MaxFiles`.** `MaxFiles` is null by default, so a bound taken from it would leave most zones without one, and a bound as small as `MaxFiles` would hide why the other files of a choice were refused. `MaxFiles` keeps its meaning, and a zone keeps listing refused files up to the bound.
- Without `Multiple` the zone looks at one file, as before, and counts nothing.
- **Still no protection.** The framework has already sent the names and sizes of all the files to .NET when the zone hears of the choice, and on Interactive Server a choice whose description passes the receive limit of SignalR breaks the circuit before that. A server still caps the number of files it takes and passes its own limit to `OpenReadStream`.
- Whether a screen reader reads the line when it appears is not heard yet, as for the list.
