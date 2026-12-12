# Build forms

The inputs of the library are Blazor inputs. Each derives from the framework's `InputBase<TValue>`, so it binds with `@bind-Value`, works inside an `EditForm` and without one, and posts as an ordinary form field where no .NET code runs in the browser. This guide shows the three ways to build a form and the rules they share: names, messages and the one constraint on binding. It assumes the host is set up as [Set up a host application](setting-up-a-host.md) describes. [Decision record 0004](../decisions/0004-forms-model.md) holds the reasons.

**The library validates no value.** The rules are the host's: data annotations, a validator of your choice, or code in a handler. The library shows the result.

## The inputs and the field

| Component | Binds to | Gallery page |
| --- | --- | --- |
| `FlTextInput` | `string?` | `text-input`, [source](../../gallery/Gallery.Client/Pages/TextInput.razor) |
| `FlTextArea` | `string?` | `text-area`, [source](../../gallery/Gallery.Client/Pages/TextArea.razor) |
| `FlNumberInput<TValue>` | `int`, `long`, `short`, `float`, `double` or `decimal`, or one of them nullable | `number-input`, [source](../../gallery/Gallery.Client/Pages/NumberInput.razor) |
| `FlSelect` | `string?`, the value of an `FlSelectOption` | `select`, [source](../../gallery/Gallery.Client/Pages/Select.razor) |
| `FlCombobox<TValue>` | `string` for one choice; `string[]` or `List<string>` for several | `combobox`, [source](../../gallery/Gallery.Client/Pages/Combobox.razor) |
| `FlFileDropZone` | `IReadOnlyList<FlFile>` | `file-drop-zone`, [source](../../gallery/Gallery.Client/Pages/FileDropZone.razor) |
| `FlCheckbox`, `FlSwitch` | `bool` | `choices`, [source](../../gallery/Gallery.Client/Pages/Choices.razor) |
| `FlRadioGroup` | `string?`, the value of an `FlRadioOption` | `choices`, [source](../../gallery/Gallery.Client/Pages/Choices.razor) |
| `FlSegmented` | `string?`, the value of an `FlSegmentedOption` | `segmented`, [source](../../gallery/Gallery.Client/Pages/Segmented.razor) |
| `FlDateInput<TValue>` | `DateOnly`, or `DateTime` with `WithTime`, or one of them nullable | `date-time`, [source](../../gallery/Gallery.Client/Pages/DateTimeFields.razor) |
| `FlTimeInput<TValue>` | `TimeOnly` or `TimeOnly?` | `date-time`, [source](../../gallery/Gallery.Client/Pages/DateTimeFields.razor) |

`FlField` wraps a control with what belongs around it, and wires the parts to the control so that assistive technology reads them:

| Parameter | For |
| --- | --- |
| `Label` | The visible name of the control. Required. |
| `Help` | Help text under the control. |
| `Error` | A message of your own. Without it the field shows the messages of the `EditForm` for its control. |
| `Required` | Shows the mark and makes the control `required`. |
| `Hint` | A short text at the end of the label row, such as "Optional". |
| `Horizontal` | The label beside the control, for a page of settings. |

A checkbox and a switch carry their own `Label` and stand without a field. Any other input used without a field takes its name from an `aria-label`. The Field page of the gallery (`field`, [source](../../gallery/Gallery.Client/Pages/Field.razor)) shows each arrangement.

## Without an `EditForm`

On an interactive page an input needs no form around it. Bind it, and say what is wrong through `Error`:

```razor
<FlField Label="Title" Help="Type, then press Tab." Error="@TitleError">
    <FlTextInput @bind-Value="_title" />
</FlField>
<p>Bound value: @_title</p>

@code {
    private string? _title = "First draft";

    private string? TitleError => string.IsNullOrWhiteSpace(_title) ? "Enter a title." : null;
}
```

The value reaches .NET when the input changes: when focus leaves it or Enter is pressed, not at each key. A field with an `Error` puts the message first in the description of its control and sets `aria-invalid` on it.

### Updating while typing, and a limit that only counts

Two opt-in parameters of `FlTextInput` and `FlTextArea`, independent of each other, serve an editor that saves from the keyboard and a schema whose limits are advice:

```razor
<FlField Label="Summary">
    <FlTextArea @bind-Value="_draft.Summary" UpdateOnInput AdvisoryMaxLength="160" MaxLength="500" />
</FlField>
```

- **`UpdateOnInput`** sends the value to .NET on every input event instead of on change, so a save shortcut of the application, such as Ctrl+S, reads the text as typed while focus stays in the field. Typing, a paste, a cut and the Clear action each send the whole text. The binding stays the only writer: leaving the field sends nothing more, and a value equal to the current one notifies nobody. While an input method composes text, the library's script holds the unfinished text back and sends the finished text once, so a validator does not see half a word. Inside an `EditForm` the validator runs at each change of value, as it would on change, only sooner. The shortcut, a guard for unsaved changes and the rules of the schema stay the application's.
- **`AdvisoryMaxLength`** is a limit that the field's counter counts against without enforcing it: a paste over the limit stays whole, so the person can see all of it and correct it. Over the limit the counter turns to its danger colour and adds, for assistive technology, by how much ("6 / 5 (1 over the limit)"). The counter is a description of the control, not a live region, so it announces nothing while typing. The library adds no validation message for it; a rule of the host, such as `[StringLength]`, does that if the limit must hold on save.
- **`MaxLength`** is still the native limit that stops typing and pasting past it. With both, the counter counts against `AdvisoryMaxLength`, which may not be larger than `MaxLength`.

Both need an interactive render mode to act while typing. On a static page the browser posts the native value of the control, whatever it holds, and the counter shows the length that was rendered. The Field page of the gallery shows both, with and without an `EditForm` (`field#live`).

This form of binding needs an interactive render mode. On a static page nothing calls back, and the value travels with a form post instead, as the next two sections show.

## With an `EditForm` and validation

One form serves all three render modes. On a static page the browser posts it and the server answers with a new page. On an interactive page the same markup validates and saves without leaving the page.

```razor
@using System.ComponentModel.DataAnnotations

@if (_saved is not null)
{
    <FlAlert Tone="FlTone.Success">@_saved</FlAlert>
}

<EditForm EditContext="_editContext" FormName="new-project" OnValidSubmit="Save" class="fl-stack">
    <DataAnnotationsValidator />
    <FlField Label="Name" Required>
        <FlTextInput @bind-Value="Project!.Name" />
    </FlField>
    <FlField Label="Seats" Help="From 1 to 12.">
        <FlNumberInput @bind-Value="Project!.Seats" Min="1" Max="100" />
    </FlField>
    <FlField Label="Language">
        <FlSelect @bind-Value="Project!.Language" Options="Languages" />
    </FlField>
    <FlCheckbox @bind-Value="Project!.NotifyOwners" Label="Notify owners" />
    <div class="fl-cluster">
        <FlButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit">Create project</FlButton>
    </div>
</EditForm>

@code {
    private static readonly FlSelectOption[] Languages = [new("en", "English"), new("fr", "French")];

    [SupplyParameterFromForm(FormName = "new-project")]
    private ProjectDraft? Project { get; set; }

    private EditContext _editContext = default!;
    private string? _saved;

    protected override void OnInitialized()
    {
        Project ??= new() { Seats = 3, Language = "en" };
        _editContext = new EditContext(Project) { ShouldUseFieldIdentifiers = true };
    }

    private void Save() =>
        _saved = $"Created {Project!.Name}: {Project.Seats} seats, {Project.Language}, notify {Project.NotifyOwners}.";

    public sealed class ProjectDraft
    {
        [Required(ErrorMessage = "Enter a name.")]
        public string? Name { get; set; }

        [Range(1, 12, ErrorMessage = "Choose from 1 to 12 seats.")]
        public int Seats { get; set; }

        public string? Language { get; set; }

        public bool NotifyOwners { get; set; }
    }
}
```

What each part is for:

- **`FormName`, and the same name on `[SupplyParameterFromForm]`**, let the server find the form that was posted and fill the model from it. On an interactive page the property is simply not supplied.
- **`Project ??= new()`** gives the form its starting values only when nothing was posted. A posted model is kept through validation, so the reader's values come back with the messages.
- **`ShouldUseFieldIdentifiers = true`** makes the framework name every field in every render mode. [Field names](#field-names) says why the default is not enough.
- **`DataAnnotationsValidator`** is the framework's. Its messages reach the `FlField` around each control through the `EditContext`, with nothing to wire.
- **`FlButton` with `Type="FlButtonType.Submit"`** is a native submit button. The default type of an `FlButton` is `button`, so that a button in a form does not submit it by accident.

The browser checks first. `Required` renders the `required` attribute, and `Min` and `Max` the limits of a number, so a browser refuses to send an empty name or 500 seats before the server hears of it. The host's rule still decides: here the input allows up to 100 and the model allows 12, and a post of 18 comes back with "Choose from 1 to 12 seats." on the Seats field. To let the server answer every case, give a submit button the native `formnovalidate` attribute; `FlButton` passes it through.

A form can spread its fields over the tabs of an `FlTabs`. When the browser refuses a submit, the library's script shows the panel of the first invalid control, and opens a closed `FlDisclosure` around it, before the browser focuses it and shows its message; a bound tab hears the change. Every panel stays in the form, so a post carries the fields of all of them. Do not disable the controls of hidden panels to skip their checks: a disabled control is not posted. The Tabs page of the gallery shows such a form.

By default `DataAnnotationsValidator` does not walk into nested objects: a rule on `Project.Address.City` is not checked at submit. That is the framework's behaviour and not the inputs'. The Form submission page of the gallery shows one way to add the check.

## A form that posts with no interactive mode

The form above already does. This section is the case with no `EditForm` at all: a plain HTML form, for a host that wants nothing but a post.

```razor
@page "/note"

@if (_received is not null)
{
    <FlAlert Tone="FlTone.Success">Received “@_received”.</FlAlert>
}

<form method="post" @formname="note" @onsubmit="Save" class="fl-stack">
    <AntiforgeryToken />
    <FlField Label="Note" Error="@_error">
        <FlTextInput @bind-Value="Note" name="note" />
    </FlField>
    <div class="fl-cluster">
        <FlButton Type="FlButtonType.Submit">Send</FlButton>
    </div>
</form>

@code {
    [SupplyParameterFromForm(FormName = "note", Name = "note")]
    private string? Note { get; set; }

    private string? _error;
    private string? _received;

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Note))
        {
            _error = "Enter a note.";
        }
        else
        {
            _received = Note;
        }
    }
}
```

- A plain form needs its own `<AntiforgeryToken />`. A named `EditForm` renders one by itself.
- `@formname` and `@onsubmit` name the form and its handler, as `FormName` and `OnValidSubmit` do on an `EditForm`.
- There is no `EditContext`, so the message comes through `Error`.

A form that only reads, such as a search, needs no token and no handler. It is a GET to an address, and the value arrives in the query:

```razor
<form method="get" action="note" role="search" class="fl-cluster">
    <FlTextInput @bind-Value="Query" name="q" Type="FlTextInputType.Search" aria-label="Search notes" />
    <FlButton Type="FlButtonType.Submit" Icon="FlIcons.Search">Search</FlButton>
</form>

@code {
    [SupplyParameterFromQuery(Name = "q")]
    private string? Query { get; set; }
}
```

### What a native post sends

The inputs follow HTML, and the model has to expect it:

| Control | In the post |
| --- | --- |
| Text, number, date, time, select | One value under the name. An empty optional date or time is an empty string and binds to `null`. |
| Checked checkbox or switch | `true`. |
| Unchecked checkbox or switch | Nothing. There is no hidden value to stand in for it, so the property keeps its default, which is `false`. |
| Radio group, segmented | The value of the chosen option, once. |
| Combobox | On a static page it is a native select for one choice, or checkboxes under one name for several. The checkboxes hold the chosen values that are no option, so a post keeps them; a new value (`AllowNew`) in several choices needs an interactive mode. One choice with `AllowNew` takes typed text, and is a text input with a `datalist` there. |
| File drop zone | On a static page, the chosen files, when the form has `enctype="multipart/form-data"`. On an interactive page, nothing: see [Files](#files). |
| A disabled control | Nothing. A disabled field is not a security boundary: check access on the server. |
| A read-only control | Its value. |

[Submit and validate a native Blazor form](static-edit-form.md) walks through the gallery's `form-post` page with scripting turned off. That form holds the text, number, date, time, select, checkbox, switch, radio and segmented controls and a disabled one. The posted combobox is on the `combobox` and `settings` pages, the posted file on `file-drop-zone` and `settings`, and a read-only control on `field`.

## Files

`FlFileDropZone` is an input like the others: it binds with `@bind-Value`, takes a `name`, and stands in an `FlField`. Its value is a list of `FlFile`, each with a `Name`, a `Size` and a `Status`. **The zone sends nothing.** What happens to a file is the host's code, and it differs by render mode.

On an interactive page the zone hands over each accepted file, and the host reads it and says how it went:

```razor
<FlField Label="Attachments" Help="Up to three files.">
    <FlFileDropZone @bind-Value="_files" Multiple MaxFiles="3" MaxSize="1048576"
                    Accept=".png,.jpg,.pdf" Help="PNG, JPG or PDF, up to 1 MB each"
                    OnFilesAdded="Send" />
</FlField>

@code {
    private IReadOnlyList<FlFile> _files = [];

    private void Send(IReadOnlyList<FlFile> added)
    {
        foreach (FlFile file in added)
        {
            _ = SendAsync(file);
        }
    }

    private async Task SendAsync(FlFile file)
    {
        file.Status = FlFileStatus.Sending;
        StateHasChanged();
        try
        {
            // OpenReadStream has a size limit of its own; pass yours.
            await using Stream stream = file.BrowserFile!.OpenReadStream(1048576);
            // Your transport goes here. This line reads the file and keeps nothing.
            await stream.CopyToAsync(Stream.Null);
            file.Status = FlFileStatus.Done;
        }
        catch (IOException)
        {
            file.Status = FlFileStatus.Failed;
            file.Error = "The file could not be read. Try again.";
        }
        StateHasChanged();
    }
}
```

- The host sets `Status`, `Progress` (a fraction from 0 to 1, or `null`) and `Error` on a file and renders again; the zone draws what it is told. `OnRetry` and `OnRemove` say that the reader asked for a failed file again, or took a file away.
- **`Accept`, `MaxSize` and `MaxFiles` are a courtesy to the reader, not protection.** A request can be made without the page, so the server checks the kind, the size and the number of what it receives. Prefer extensions in `Accept`: a browser may report another media type than the one its file dialog filtered by.
- A refused file stays in the value with the status `Rejected` and the reason in `Error`, so that the reader sees why. Code that counts or validates the files filters on `Status`.
- **A form does not carry the files of an interactive zone.** Its input is empty after each choice, so a native post from an interactive page sends no file: the host sends them, as above.

On a static page the zone is a plain file input, and the files travel with the form. The form needs `enctype="multipart/form-data"`:

```razor
@page "/logo"

@if (_received is not null)
{
    <FlAlert Tone="FlTone.Success">@_received</FlAlert>
}

<form method="post" enctype="multipart/form-data" @formname="logo" @onsubmit="Save" class="fl-stack">
    <AntiforgeryToken />
    <FlField Label="Logo">
        <FlFileDropZone @bind-Value="_files" name="logo" Accept=".svg,.png" Help="SVG or PNG, up to 1 MB" />
    </FlField>
    <div class="fl-cluster">
        <FlButton Type="FlButtonType.Submit">Upload</FlButton>
    </div>
</form>

@code {
    [SupplyParameterFromForm(FormName = "logo", Name = "logo")]
    private IBrowserFile? Logo { get; set; }

    private IReadOnlyList<FlFile> _files = [];
    private string? _received;

    private void Save()
    {
        // Check the kind and the size again here: what the browser said is not proof.
        if (Logo is not null)
        {
            _received = $"Received {Logo.Name}, {Logo.Size} bytes.";
        }
    }
}
```

A page that takes files anywhere may want no area at all: a button in its header opens the dialog, and the files are listed in a card of their own. Give the zone that button as child content, and place a `FlFileList` bound to the same value. `AreaOnDrag` shows the area over the page while files are held over it:

```razor
<div class="fl-card__header">
    <h3 class="fl-card__title">Media library</h3>
    <FlFileDropZone @bind-Value="_files" Multiple AreaOnDrag OnFilesAdded="Send" OnRemove="Cancel">
        <FlButton Variant="FlButtonVariant.Primary" Icon="FlIcons.Upload">Upload</FlButton>
    </FlFileDropZone>
</div>
<div class="fl-card__body">
    <FlFileList @bind-Files="_files" OnRemove="Cancel" />
</div>
```

- The button is the control: name it, and disable it with the zone. The input stays in the zone, unseen, and a click in the button opens its dialog. On a static page the zone is the plain file input in place of the button, as above.
- A removal in the list changes the bound value; the `EditContext` hears the zone's own changes only.

The File drop zone page of the gallery (`file-drop-zone`, [source](../../gallery/Gallery.Client/Pages/FileDropZone.razor)) shows progress, a failed file and Try again, and decision records [0009](../decisions/0009-file-drop-zone.md) and [0021](../decisions/0021-a-zone-without-its-area.md) have the reasons.

## An order that posts

`FlSortableList` is not an input, but on a static page it works through a form too. With a `Name`, each of its move buttons is a submit button of the form around it, and the host reads which move was asked for:

```razor
@page "/fields"

<form method="post" @formname="fields" @onsubmit="ApplyPosted">
    <AntiforgeryToken />
    <FlSortableList id="fields" Label="Order of the fields" Name="move" @bind-Items="_fields"
                    ItemId="field => field.Key" ItemLabel="field => field.Title" />
</form>

@code {
    [SupplyParameterFromForm(FormName = "fields", Name = "move")]
    private string? Move { get; set; }

    private IReadOnlyList<Field> _fields = [new("title", "Title"), new("status", "Status"), new("author", "Author")];

    private void ApplyPosted()
    {
        // The page that posted may be older than the order held here, so a move that does not fit is dropped.
        if (FlSortableMove.TryParse(Move, out FlSortableMove? move) && move.TryApply(_fields, field => field.Key, out var moved))
        {
            _fields = moved;
        }
    }

    private sealed record Field(string Key, string Title);
}
```

The list needs an `id`, a `Label`, and the two functions that give each item its identity and its name. On an interactive page the same list moves its items in place, changes the bound list, and tells `OnReorder` once for each finished move; the form is then not posted. A host keeps the order where it keeps the rest of its data: the example holds it only for one request. The Sortable list page of the gallery is `sortable-list` ([source](../../gallery/Gallery.Client/Pages/SortableList.razor)).

## Field names

A field posts under the `name` of its control. Where that name comes from matters as soon as a form is posted.

- **By default the framework derives it from the bound expression**: `Project.Name`, `Project.Address.City`, `Project.Tags[0]`. Form binding with `[SupplyParameterFromForm]` expects exactly these names.
- **A `name` you give the control wins**, in every render mode. Keep the receiving property in step with it, as `Name = "note"` does above.
- **The framework derives names only where .NET runs on the server.** In WebAssembly an input outside an `EditForm`, or in a form whose `EditContext` keeps `ShouldUseFieldIdentifiers` false, renders no `name` at all. The library's inputs behave as the framework's own `InputText` does here.

So a form that may be posted either sets `ShouldUseFieldIdentifiers = true` on its `EditContext` before the inputs render, or gives each control a `name`. An input that is bound only for interactive use, never posted, needs neither.

The `id` of a control does not depend on its name. Inside an `FlField` it is your `id` if you gave one, and otherwise an id computed from the model, the bound member and the label, so that the server and the browser compute the same one.

## Messages

- Inside an `EditForm`, an `FlField` shows the messages that the `EditContext` holds for its control. They appear when the form is submitted and, on an interactive page, change as the field is corrected.
- `Error` shows a message of your own, with or without an `EditForm`. When it is set, it is what the field shows.
- On an interactive page, a value that cannot be read at all, such as text where a number belongs, gets a message from the library that names the field by its label: "Enter a number for Seats." These are among the texts a host can translate; see [the library's own words](setting-up-a-host.md#the-librarys-own-words).
- In every case the control gets `aria-invalid="true"`, and the message is the first entry of its `aria-describedby`, before the help.

The framework also puts the classes `valid`, `modified` and `invalid` on each control. The library gives them no style. The Blazor template's `app.css` does, and the setup guide says [what to remove](setting-up-a-host.md#what-the-template-brings).

## Dates, times and numbers in the formats of an account

`FlDateInput`, `FlTimeInput` and `FlNumberInput` render the browser's native controls and stay the default. Their value on the wire is invariant (`2026-12-31`, `14:05`, `1234.5`); the browser draws them in the formats of its own language and region. Neither `lang` nor the culture of .NET changes the order of day and month, the 12- or 24-hour clock or the decimal mark a browser shows there, and the library cannot configure them.

When a person chooses formats for their account that differ from their browser and from the language of the interface, edit those values as text: an `FlField` with an `FlTextInput`, a hint with an unambiguous example, and parsing that the host owns. The Editing culture page of the gallery (`editing-culture`, [source](../../gallery/Gallery.Client/Pages/EditingCulture.razor)) is the working recipe, and [`EditingFormats`](../../gallery/Gallery.Client/Recipes/EditingFormats.cs) is a class to copy, with its tests in `tests/FluentCMS.Components.Tests/Recipes`.

- **Keep three values apart.** The text the person typed stays in the input until it reads. The typed value in .NET (`DateOnly`, `TimeOnly`, `decimal`) changes only when a text reads, so an invalid or partial text keeps the last good value. Storage and APIs get the invariant form.
- **Read in one named culture, with one pattern per kind.** Pass the account's `CultureInfo` to every parse and never fall back to the browser's or the server's. Write dates with two-digit days and months and four-digit years, and show an example such as 31/12/2026, whose day cannot be a month. Refuse a group separator in a number: "1,5" is one and a half in French and fifteen in English, so it is an error, never a guess. Say how a date was read, for example "Read as dimanche 1 février 2026", in the help of the field.
- **Report errors through the field.** Add a message to a `ValidationMessageStore` for the field and the input keeps the text to correct. An optional value cleared becomes `null`; a required one is the browser's `required` check before a post, and an error when it changes.
- **Static forms post the text.** The server reads it in the culture it knows for the account (a claim, a cookie or the stored setting) and answers with the same messages. In the interactive modes the same code runs on change and on submit.
- **WebAssembly needs the culture's data.** The runtime loads the culture data that matches the browser's language. A host whose accounts may choose formats outside it sets `<BlazorWebAssemblyLoadAllGlobalizationData>true</BlazorWebAssemblyLoadAllGlobalizationData>` in the client project.
- **Formatting for reading is another job.** A read-only date or price uses the culture's long or grouped formats (`"D"`, `"N2"`), which are not what a person types.
- **Time zones stay the application's.** A date and a local time are kept as typed. Which zone an account is in and what a missing or repeated hour means are not decided by a text field.

No library API was added: the recipe is short, each kind has its own pattern and message, and a field that edits in one culture differs from one that edits in another only in the `EditingFormats` it is given.

## Repeated rows of fields

A list of rows that a person adds to and removes from, such as the headers of a webhook, is a pattern of the library's parts, not a component: a list, an `FlField` with `Group` for each row, the fields of the row inside it, and buttons. The rows are the host's list, so adding, removing and what is posted stay the host's.

```razor
<ol class="fl-stack" role="list" aria-label="Headers">
    @for (int i = 0; i < _headers.Count; i++)
    {
        var header = _headers[i];
        int number = i + 1;
        <li @key="header">
            <FlField Label="@($"Header {number}")" Group For="@($"header-{header.Id}")">
                <div class="fl-stack">
                    <FlField Label="Name">
                        <FlTextInput id="@($"header-{header.Id}-name")" @bind-Value="header.Key" />
                    </FlField>
                    <FlField Label="Value">
                        <FlTextInput id="@($"header-{header.Id}-value")" @bind-Value="header.Value" />
                    </FlField>
                    <div class="fl-cluster">
                        <FlButton Size="FlSize.Small" Icon="FlIcons.Trash2" OnClick="() => Remove(header)">Remove header @number</FlButton>
                    </div>
                </div>
            </FlField>
        </li>
    }
</ol>
<FlButton Icon="FlIcons.Plus" OnClick="AddAsync">Add a header</FlButton>
```

- **Each row is a named group**, “Header 2”, so its fields are heard as Name and Value of that header. Each control has an `id` of its own, since the rows share a model type, a member and a label.
- **A remove button says which row it removes.** “Remove” alone would be the same name in every row.
- **Focus goes somewhere real.** After adding, move focus to the first control of the new row with `FocusAsync`, once it has rendered; after removing, to the add button or the row that took its place. Focus that is lost with a removed button falls to the page.
- **Key each row** by the item, not by its index, so a removal does not move the values of the rows after it into other inputs.
- **Without an interactive mode** the buttons do nothing. A form that posts gives each row its inputs with indexed names (`Headers[0].Name`), and adds or removes a row with a submit button that the server answers with the new list.

## Moving focus to a control

`FlTextInput`, `FlTextArea`, `FlSelect`, `FlCheckbox`, `FlDateInput`, `FlTimeInput`, `FlNumberInput`, `FlCombobox`, `FlButton`, `FlSwitch`, `FlRadioGroup`, `FlSegmented` and `FlFileDropZone` have `ValueTask<bool> FocusAsync(bool preventScroll = false)`. It focuses the native element a person types into or presses: the input, not its label, its box or its clear and show actions; the input of a number, not its step buttons; the input of an interactive combobox, not its list or its tags; the link of a button with `Href`; the checked radio of a group, else its first enabled one; the file input of a drop zone with no trigger of its own. Hold the component with `@ref`; the application never queries the document for it.

The host decides when, which control and what to do when it cannot. A common case is a server error for a field on another tab:

```razor
<FlTabs Label="Entry" @bind-Value="_tab">
    <FlTab Value="seo" Text="SEO">
        <FlField Label="Meta title" Error="@_metaError">
            <FlTextInput @ref="_metaTitle" @bind-Value="_entry.MetaTitle" />
        </FlField>
    </FlTab>
</FlTabs>

@code {
    private FlTextInput? _metaTitle;
    private bool _focusMetaTitle;

    private void ShowError(string message)
    {
        _metaError = message;
        _tab = "seo";
        _focusMetaTitle = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusMetaTitle && _metaTitle is not null)
        {
            _focusMetaTitle = false;
            await _metaTitle.FocusAsync();
        }
    }
}
```

- **Call it after the render that shows the control**, in an interactive mode: from `OnAfterRenderAsync`, or after an `await` that let the render happen. The method yields once before it asks, so that the library's script has answered the render, for example by showing the panel of the tab that .NET selected.
- **It answers `true`** when it asked the browser to focus the element, and **`false`** when it asked nothing: the page is static or still prerendered, the control has not rendered, it is disabled, or it has left the page. A busy button stays focusable. On `false` the host picks another target, such as the button of the row that took a removed row's place, or an Add button when none is left.
- **The library never calls it by itself**, so a render does not take focus from where the person is. In static mode it has nothing to do, and the markup is the same as before.
- It is not the return of focus to the opener of a dialog, a drawer or a menu: the overlays and the library's script do that.

The Focus page of the gallery (`focus`, [source](../../gallery/Gallery.Client/Pages/Focus.razor)) shows a field revealed on another tab, each control, and focus that moves to a survivor when an action leaves.

## A summary of the problems

When a form is refused as a whole, `FlProblemSummary` says so above it and lists the problems, each a link to the control of its field. It works in all three render modes and with no script.

```razor
<FlProblemSummary @ref="_summary" Title="The person was not invited. Correct the problems and try again."
                  Problems="_problems" />

<EditForm EditContext="_edit" FormName="invite" OnSubmit="Invite" class="fl-stack">
    <DataAnnotationsValidator />
    <FlTabs Label="Invitation" @bind-Value="_tab">
        <FlTab Value="person" Text="Person">
            <FlField Label="Name" Required><FlTextInput id="invite-name" @bind-Value="Model!.Name" /></FlField>
        </FlTab>
        <FlTab Value="access" Text="Access">
            <FlField Label="Role" Required><FlSelect id="invite-role" @bind-Value="Model!.Role" Options="Roles" /></FlField>
        </FlTab>
    </FlTabs>
    <FlButton Variant="FlButtonVariant.Primary" Type="FlButtonType.Submit" formnovalidate>Invite</FlButton>
</EditForm>

@code {
    private FlProblemSummary? _summary;
    private IReadOnlyList<FlProblem> _problems = [];
    private bool _focusSummary;

    private void Invite()
    {
        bool contact = !string.IsNullOrWhiteSpace(Model!.Email) || !string.IsNullOrWhiteSpace(Model.Phone);
        if (_edit.Validate() && contact)
        {
            _problems = [];
            // Save.
            return;
        }
        _problems =
        [
            .. contact ? [] : new[] { new FlProblem("Give an email address or a phone number.") },
            .. _edit.GetValidationMessages(new FieldIdentifier(Model, "Name")).Select(m => new FlProblem(m) { For = "invite-name" }),
            .. _edit.GetValidationMessages(new FieldIdentifier(Model, "Role")).Select(m => new FlProblem(m) { For = "invite-role" }),
        ];
        _focusSummary = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusSummary && _summary is not null)
        {
            _focusSummary = false;
            await _summary.FocusAsync();
        }
    }
}
```

- **The problems are the host's.** Take them from the `EditContext`, from your own rules and from the server's answer. Give each control you link an `id`, and its id as `For`. A problem that belongs to no field, such as a conflict with another person's change, has no `For` and stands as text; put those first, then the fields' in the order of the form. With no problems the summary renders nothing, so it can always be in the page.
- **The same words as the field.** Repeat the message the field shows, so that the person who follows the link hears it again at the control. A message that leans on its label ("A value is required.") says which field in the summary: "Title: a value is required." The whole text is the link.
- **Focus goes to the summary.** On a static page the summary takes focus as the page loads, since that page is the answer to the refused post. On an interactive page call `FocusAsync` after the render that shows it, after each refused submit, as above; the summary never takes focus by itself there.
- **It is heard once.** The summary is no live region: it is read when focus moves to it. Raise no toast and call no `Announce` for the same refusal ([decision record 0012](../decisions/0012-one-announcement-path.md)).
- **A link opens what the library closed.** It opens the tab of an `FlTabs` and a closed `FlDisclosure` that hold the control, as a press would, so that a bound tab follows. Then focus moves to the control, whose field reads its message. A part of your own that does not render its fields while closed, or a dialog, is yours to open: open the parts that hold a problem when you show the summary.
- **Use `formnovalidate`** on the submit button, as above, when the server should answer every case: otherwise the browser refuses a required field before the summary can list it with the others.

The Problem summary page of the gallery (`problem-summary`, [source](../../gallery/Gallery.Client/Pages/ProblemSummary.razor)) is this form, and [decision record 0016](../decisions/0016-problem-summary.md) holds the reasons.

## The `ValueExpression` constraint

Every input needs to know which member it is bound to. The framework reads that from an expression, uses it for the name, the id and the validation messages, and throws when it is missing. `@bind-Value` supplies it. The two other ways of writing a binding must supply it by hand:

```razor
@* Two-way: @bind-Value gives Value, ValueChanged and ValueExpression. *@
<FlTextInput @bind-Value="_title" />

@* One-way: a value that is shown and not changed still needs the expression. *@
<FlTextInput Value="@_reference" ValueExpression="() => _reference" ReadOnly />

@* A change handler of your own: give all three. *@
<FlTextInput Value="@_alias" ValueChanged="SetAlias" ValueExpression="() => _alias" />

@code {
    private string? _title, _reference = "ws-1042", _alias;

    private void SetAlias(string? value) => _alias = value;
}
```

Without the expression the framework throws an `InvalidOperationException` that names `ValueExpression`, inside an `EditForm` and outside one. The library does not work around this. For text that is only shown, an element that is not an input is often the better choice.

## Forms on a page that is prerendered

An interactive page is usually rendered to HTML on the server first and taken over when its code has started. A form is where that moment shows:

- Text typed into an input before the takeover is lost, and so is focus. A file chosen in an `FlFileDropZone` is lost the same way.
- A prerendered `EditForm` that is submitted before the takeover is posted by the browser as a static form. The response shows the values and the messages, and the takeover of that page then starts the form again from a new model.

The library restores neither. A form that must not lose input is either left static, in which case it is never taken over, or put on a page with prerendering turned off. [Render modes](render-modes.md#when-a-prerendered-page-becomes-interactive) has both, and what was seen.

## See it run

The gallery has the working forms. Run it from a checkout with `dotnet run --project gallery/Gallery`, and put a render mode in front of a route:

| Route | What it shows | Source |
| --- | --- | --- |
| `field` | Binding, updating while typing with a keyboard save and an advisory limit, a form with validation, a `name` of your own, and the default names in each mode. | [Field.razor](../../gallery/Gallery.Client/Pages/Field.razor) |
| `editing-culture` | Dates, times and a price typed in the formats of the account, with a contrasting culture, in a static post and interactively. | [EditingCulture.razor](../../gallery/Gallery.Client/Pages/EditingCulture.razor) |
| `focus` | Focus moved by the host: a field on another tab, each control, and a survivor when an action leaves. | [Focus.razor](../../gallery/Gallery.Client/Pages/Focus.razor) |
| `form-post` | Most of the inputs in one posted form, with nested and indexed names. | [FormPost.razor](../../gallery/Gallery.Client/Pages/FormPost.razor) |
| `problem-summary` | A form refused with three problems, one of them in no field: the summary, its focus, and links that open a tab and focus the control. | [ProblemSummary.razor](../../gallery/Gallery.Client/Pages/ProblemSummary.razor) |
| `file-drop-zone` | Files that a stand-in host reads, with progress, a failure and Try again; and a static form that posts its files. | [FileDropZone.razor](../../gallery/Gallery.Client/Pages/FileDropZone.razor) |
| `settings` | A whole settings screen with save, error and discard, comboboxes, a logo in a file drop zone and a typed confirmation in a dialog. | [SiteSettings.razor](../../gallery/Gallery.Client/Pages/SiteSettings.razor), and [Settings reference](settings-reference.md) |
| `content-list/entry` | The entry editor: one form in which every action is a named submit button, answered by an alert on a static page and by a toast on an interactive one. | [EntryEditor.razor](../../gallery/Gallery.Client/Pages/EntryEditor.razor), and [Reference screens](reference-screens.md) |

To see a form work with no code in the browser, open `/static/form-post` with scripting turned off in the browser's settings, and save.
