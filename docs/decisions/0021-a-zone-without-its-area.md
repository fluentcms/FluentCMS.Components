# 0021. A file drop zone without its area, and a list of files on its own

Status: accepted, 6 December 2026. Adds to [record 0009](0009-file-drop-zone.md), which still holds.

## Context

Issue 281: a page that takes files dropped anywhere or pasted, which `data-fl-file-drop` and `data-fl-file-paste` already allow (record 0009, update for issue 155), wants the dialog of the browser behind a plain button in its header and the list of files in a card of its own. `FlFileDropZone` always drew its area and its list under it, so a host kept a hidden file input of its own and drew the list on the classes of the zone. The issue left open whether the zone takes a `ShowArea` or the list becomes a component of its own. It also asks, as an option, for the area to show only while files are held over the page.

## Decision

### The trigger is child content

- A zone with `ChildContent` draws it in place of its area: a trigger, such as an `FlButton`. It draws no list. Its file inputs, the active one and the retired ones of record 0009, are in the trigger, unseen, with `tabindex="-1"` and `aria-hidden="true"`. The trigger and the area are one element, which changes its class, so a host that adds or takes away `ChildContent` keeps the retired inputs and the files they hold. The button of the host is the control for the keyboard and for assistive technology, so the host names it and disables it with the zone.
- **A click in the trigger opens the dialog** of the active input. The script does that, in the click of the user, so the browser lets the dialog open. It is one listener on the document, as for the surfaces of record 0009, and it opens nothing while the input is busy with a choice that has not been replaced yet, or before the framework listens on it.
- No `ShowArea`. Child content says what takes the place of the area, and a zone with no area and no trigger would have no control at all.
- No `BrowseAsync()`. It would be the first call from .NET to the script, and section 4.3 of the plan has no call from .NET for an interaction. A call that comes back from the server after the click may also find that the browser no longer counts the click, and then the dialog does not open.
- A button inside a `<label>` does not open the input of the label, and a label is no button, so the native ways do not fit a button of the host. The script stays the smallest addition.

### The list is a component of its own

- `FlFileList` draws the list that the zone drew, with the same markup, statuses, progress, actions and texts. The zone draws it under its area. A host places one for a zone with a trigger and binds it to the same value: `@bind-Files`. `Disabled`, `OnRetry` and `OnRemove` mean what they mean on the zone: the list takes a removed file out of `Files` and then raises `OnRemove`, and a refused file leaves without it.
- In static rendering a list without files is not drawn, and one with files has no buttons, as under the zone.
- The list keeps the class `fl-file-drop-zone__list` and its parts, so nothing in the markup of the zone changed. Its rules in `file-drop-zone.css` no longer need the block around them.
- After a removal, focus goes to the file that is now in that place. A list on its own has no input to fall back on, so focus goes to the last file, or stays where the browser leaves it when the list is empty.

### The area while files are held over the page

- `AreaOnDrag`, with a trigger, draws the area over the page (`fl-file-drop-zone__area--page`), fixed, above sticky parts, and hidden. It has the rules of the area, in the look of files held over it. The script sets `data-fl-file-drag` on the root of the page while a drag that carries files is over it, and takes it away at the drop, at the end of the drag, or when the drag leaves the window. The stylesheet shows the area then, unless the input of the zone is disabled.
- A drop on that area goes to the zone by the path of a marked surface (record 0009): the files are given to the active input as a choice, and the zone checks and lists them.
- The area covers the page, so it takes every drop there, also one meant for another zone. A page with several zones turns it on for one.
- `AreaOnDrag` without child content throws: the zone already has its area.

### Without an interactive mode

A zone with a trigger is the plain file input of record 0009, in the place of the trigger, which is not drawn, and it posts with its form. There is no area over the page.

## Consequences

- One parameter more on the zone (`AreaOnDrag`) and child content, and one component (`FlFileList`) with the parameters of the zone that concern the list.
- The `EditContext` hears the changes of the zone. A removal in a list on its own changes the bound value only, so a validation message that depends on it shows at the next validation.
- The input of a zone with a trigger is out of the accessibility tree: the field's label, its description and `aria-invalid` are on an element no one reaches. A host that needs them on the trigger puts them there.
- **Not run.** A drag from the desktop over the page by hand, Firefox, WebKit and real Safari. Safari gives a `dragleave` without a `relatedTarget` between elements, so the area may flicker there until the next `dragover` sets the mark again.
