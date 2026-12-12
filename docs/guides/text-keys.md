# Text keys

Every word the library draws by itself is a member of the enumeration `FlText`, and a host translates it through `IFlTextProvider`, as [Set up a host application](setting-up-a-host.md#the-librarys-own-words) shows.

## Registering a provider

`AddFluentCmsComponents()` registers the English provider with `TryAddSingleton`, so it only fills the place when it is empty. Register your provider **before** `AddFluentCmsComponents()`, or replace the English one after it:

```csharp
using Microsoft.Extensions.DependencyInjection.Extensions;

builder.Services.Replace(ServiceDescriptor.Singleton<IFlTextProvider, FrenchTexts>());
```

A provider registered with `AddSingleton` after the call wins as well, because the last registration answers, but it leaves the English one in the container.

## Rules

- **Names.** A key that one component owns starts with that component's name without `Fl`: `TableEmpty`, `PaginationNext`, `TextInputShowPassword`, `AppShellNavigation`. The file drop zone and the file list share `File`, and the sortable list uses `Sortable`. A word that several components draw has no prefix: `Close`, `Loading`, `Clear`, `Remove`, `Copy`, `Copied`, `CopyRefused`, `ShowValue` and `ValueHidden`.
- **Values.** Each key has an explicit number. A number is never reused or changed, and a new key takes the next number, so a provider compiled against an earlier version keeps working. A key the provider does not know falls back to English when it returns `null`.
- **Arguments.** A text with places is formatted by `string.Format` with the current UI culture. Keep the places of the English text; a translation may reorder them or leave one out. Double a brace to show it (`{{` and `}}`). A translated text that cannot be formatted, such as one with a stray brace or a place the key has no argument for, falls back to the English text.

## Every key

| Value | Key | English | Arguments |
| --- | --- | --- | --- |
| 0 | `Close` | `Close` | None |
| 1 | `Loading` | `Loading` | None |
| 2 | `Clear` | `Clear` | None |
| 3 | `TextInputShowPassword` | `Show password` | None |
| 4 | `NumberInputDecrease` | `Decrease` | None |
| 5 | `NumberInputIncrease` | `Increase` | None |
| 6 | `DateInputInvalid` | `Enter a date for {0}.` | `{0}` the label of the field |
| 7 | `DateInputInvalidDateTime` | `Enter a date and time for {0}.` | `{0}` the label of the field |
| 8 | `TimeInputInvalid` | `Enter a time for {0}.` | `{0}` the label of the field |
| 9 | `Remove` | `Remove {0}` | `{0}` the value or file it removes |
| 10 | `TableEmpty` | `No records to show.` | None |
| 11 | `TableSelectPage` | `Select all rows on this page` | None |
| 12 | `TableSelectRow` | `Select {0}` | `{0}` the label of the row |
| 13 | `TableSortAscending` | `Sort key {0}, ascending` | `{0}` the title of the column |
| 14 | `TableSortDescending` | `Sort key {0}, descending` | `{0}` the title of the column |
| 15 | `BreadcrumbNavigation` | `Breadcrumb` | None |
| 16 | `BreadcrumbShowOneMoreLevel` | `Show 1 more level` | None |
| 17 | `BreadcrumbShowMoreLevels` | `Show {0} more levels` | `{0}` the number of hidden levels |
| 18 | `PaginationEmpty` | `No items` | None |
| 19 | `PaginationNavigation` | `Pagination` | None |
| 20 | `PaginationNext` | `Next page` | None |
| 21 | `PaginationPage` | `Page {0:N0}` | `{0}` the page number |
| 22 | `PaginationPageSize` | `Rows per page` | None |
| 23 | `PaginationPrevious` | `Previous page` | None |
| 24 | `PaginationRange` | `{0:N0} to {1:N0} of {2:N0}` | `{0}` the first item, `{1}` the last item, `{2}` the total |
| 25 | `NumberInputInvalid` | `Enter a number for {0}.` | `{0}` the label of the field |
| 26 | `AppShellSkipToContent` | `Skip to content` | None |
| 27 | `AppShellOpenNavigation` | `Open navigation` | None |
| 28 | `AppShellCloseNavigation` | `Close navigation` | None |
| 29 | `AppShellNavigation` | `Navigation` | None |
| 30 | `ComboboxEmpty` | `No option matches.` | None |
| 31 | `ComboboxOptions` | `Options` | None |
| 32 | `ComboboxSearching` | `Searching…` | None |
| 33 | `ComboboxShowOptions` | `Show options` | None |
| 34 | `TreeItems` | `{0:N0} items` | `{0}` the number of items |
| 35 | `TreeOneItem` | `1 item` | None |
| 36 | `TreeEmpty` | `No items` | None |
| 37 | `TreeRetry` | `Could not load. Try again` | None |
| 38 | `TreeLoadFailed` | `{0} could not be loaded` | `{0}` the text of the item |
| 39 | `ToastRegionNotifications` | `Notifications` | None |
| 40 | `FileBrowse` | `browse` | None |
| 41 | `FileCancel` | `Cancel {0}` | `{0}` the file name |
| 42 | `FileDrop` | `Drop files here, or {0}` | `{0}` the browse link, drawn as a button |
| 43 | `FileDropOne` | `Drop a file here, or {0}` | `{0}` the browse link, drawn as a button |
| 44 | `FileDropOver` | `Drop the files to add them` | None |
| 45 | `FileDropOverOne` | `Drop the file to add it` | None |
| 46 | `FileFailed` | `Could not be sent.` | None |
| 47 | `FileList` | `Files` | None |
| 48 | `FileRetry` | `Try {0} again` | `{0}` the file name |
| 49 | `FileSending` | `Sending {0}` | `{0}` the file name |
| 50 | `FileSent` | `{0} · Sent` | `{0}` the size, from `FileSizeKilobytes` or `FileSizeMegabytes` |
| 51 | `FileSizeKilobytes` | `{0:N0} KB` | `{0}` the size in kilobytes |
| 52 | `FileSizeMegabytes` | `{0:0.#} MB` | `{0}` the size in megabytes |
| 53 | `FileTooLarge` | `Larger than {0}.` | `{0}` the limit, from `FileSizeKilobytes` or `FileSizeMegabytes` |
| 54 | `FileTooMany` | `Too many: the limit is {0:N0}.` | `{0}` the limit |
| 55 | `FileTypeRejected` | `This type of file is not accepted.` | None |
| 56 | `CommandPalette` | `Command palette` | None |
| 57 | `CommandPaletteSearch` | `Search or run a command` | None |
| 58 | `CommandPaletteResults` | `Results` | None |
| 59 | `CommandPaletteEmpty` | `Nothing matches “{0}”` | `{0}` the search text |
| 60 | `CommandPaletteSearching` | `Searching…` | None |
| 61 | `CommandPaletteMove` | `to move` | None |
| 62 | `CommandPaletteRun` | `to run` | None |
| 63 | `CommandPaletteClose` | `to close` | None |
| 64 | `CommandPaletteSubmit` | `to search` | None |
| 65 | `SortableReorder` | `Reorder {0}` | `{0}` the label of the item |
| 66 | `SortableMoveUp` | `Move {0} up` | `{0}` the label of the item |
| 67 | `SortableMoveDown` | `Move {0} down` | `{0}` the label of the item |
| 68 | `SortableHelp` | `Press Space to lift, the arrow keys to move, Space to drop, Escape to put it back.` | None |
| 69 | `SortableLifted` | `{0} lifted, place {1:N0} of {2:N0}` | `{0}` the label of the item, `{1}` its place, `{2}` the number of items |
| 70 | `SortableMoved` | `{0}, place {1:N0} of {2:N0}` | `{0}` the label of the item, `{1}` its place, `{2}` the number of items |
| 71 | `SortableDropped` | `{0} dropped, place {1:N0} of {2:N0}` | `{0}` the label of the item, `{1}` its place, `{2}` the number of items |
| 72 | `SortableCancelled` | `{0} put back, place {1:N0} of {2:N0}` | `{0}` the label of the item, `{1}` its place, `{2}` the number of items |
| 73 | `FieldCountOver` | `({0:N0} over the limit)` | `{0}` the number of characters over the limit |
| 74 | `ComboboxAdd` | `Add “{0}”` | `{0}` the typed text |
| 75 | `TabStatus` | `, {0}` | `{0}` the text of the status |
| 76 | `CheckboxGridAll` | `All in {0}` | `{0}` the label of the row or column |
| 77 | `Copy` | `Copy` | None |
| 78 | `Copied` | `Copied` | None |
| 79 | `CopyRefused` | `Could not copy. Select the value and copy it by hand.` | None |
| 80 | `ShowValue` | `Show value` | None |
| 81 | `ValueHidden` | `The value is hidden.` | None |
| 82 | `PaginationPageOf` | `Page {0:N0} of {1:N0}` | `{0}` the current page, `{1}` the number of pages |
| 83 | `ComboboxSearchFailed` | `Could not search. Change the text to try again.` | None |
| 84 | `CommandPaletteSearchFailed` | `Could not search. Change the text to try again.` | None |
| 85 | `FileOneMoreNotAdded` | `1 more file was not added.` | None |
| 86 | `FileMoreNotAdded` | `{0:N0} more files were not added.` | `{0}` the number of files beyond `MaxBatch` |
