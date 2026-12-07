# Component reference

The reference of the components of FluentCMS Components, one file for each gallery page. A file says what the component is for, what it does where no code runs, its parameters, a few short examples to copy, its keys, and what makes it throw. The files are generated from the gallery pages and the source of the components, so they match the version you have: do not edit them, and see [Regenerating](#regenerating) to change them.

For how to set up an application first, read [Set up a host application](../guides/setting-up-a-host.md).

## Levels

Every component has one of three levels. What a level means is the same in every file.

- **Static.** Markup and CSS. It works fully with no code running.
- **Native.** Its behaviour comes from native elements and the script of the library. It works fully in static server-side rendering.
- **Interactive.** It needs an interactive render mode for its full function, and renders a static fallback where there is none.

## Components

| Page | Components | Level | For |
| --- | --- | --- | --- |
| [Button](button.md) | `FlButton` | Static | Use a button for an action and a link for a destination. |
| [Split button](split-button.md) | `FlSplitButton` | Native | A main action, and beside it a toggle that opens a menu of actions of the same kind. |
| [Menu](menu.md) | `FlMenu`, `FlMenuItem`, `FlMenuGroup`, `FlMenuSeparator` | Native | A list of actions that opens from a button. |
| [Icon](icon.md) | `FlIcon` | Static | A Lucide drawing in the colour of the surrounding text. |
| [Badge](badge.md) | `FlBadge` | Static | The state of a record, in a word and a tone. |
| [Tag](tag.md) | `FlTag` | Static | A value a user gave, such as a label or a recipient. |
| [Avatar](avatar.md) | `FlAvatar` | Static | A person, or a thing that acts like one, as initials, an image or an icon. |
| [Card](card.md) | `FlCard` | Static | A bordered surface around one group of content. |
| [Alert](alert.md) | `FlAlert` | Static | A message that stays in the page until it is no longer true, or until it is closed. |
| [Dialog](dialog.md) | `FlDialog` | Native | A task or a question over the page, which waits for an answer. |
| [Drawer](drawer.md) | `FlDrawer` | Native | A panel that slides in from a side of the view and keeps the page in sight behind it. |
| [Popover](popover.md) | `FlPopover` | Native | A small panel that opens from a button and stays beside it: a set of filters, a form of one or two fields, a note with a link. |
| [Tooltip](tooltip.md) | `FlTooltip` | Native | A short text for a control that already has a name, shown when the control is pointed at or takes focus from the keyboard. |
| [Toast](toast.md) | `FlToastRegion` | Interactive | A short report of something that just happened, which lies over a corner of the view for a moment. |
| [Command palette](command-palette.md) | `FlCommandPalette` | Interactive | A search over the page that finds a place or a command by name. |
| [Empty state](empty-state.md) | `FlEmptyState` | Static | What a page, a table or a card shows when it has nothing to show. |
| [Progress](progress.md) | `FlProgress` | Static | How far a task is: an upload, an import, a quota. |
| [App shell](app-shell.md) | `FlAppShell` | Native | The frame of an application: a skip link, a sidebar that holds the navigation, a header with a breadcrumb, a search and actions, and the one main region, which scrolls. |
| [Navigation](navigation.md) | `FlNavigation`, `FlNavigationSection`, `FlNavigationLink` | Native | The main navigation of an application: a brand, a place for the control that changes the workspace, sections of links and a footer. |
| [Breadcrumb](breadcrumb.md) | `FlBreadcrumb` | Native | The way from the root of the application to this page. |
| [Disclosure](disclosure.md) | `FlDisclosure` | Native | Show or hide a section without leaving the page. |
| [Tabs](tabs.md) | `FlTabs`, `FlTab` | Native | Views of one subject, one shown at a time: the parts of an item, or saved views of a list. |
| [Table](table.md) | `FlTable` | Interactive | Show a page of records with sorting and selection owned by the caller. |
| [Pagination](pagination.md) | `FlPagination` | Static | Move through a list. |
| [Tree](tree.md) | `FlTree` | Interactive | Things that hold other things: folders and files, categories, the parts of an organisation. |
| [Sortable list](sortable-list.md) | `FlSortableList` | Interactive | Items that a user puts in order: one list, on one level. |
| [Field](field.md) | `FlField` | Static | Wraps a control with its label, error, help text and counter, and wires them to it. |
| [Text input](text-input.md) | `FlTextInput` | Static | One line of text in a bordered box, with an optional icon, fixed text before or after the value, and actions. |
| [Text area](text-area.md) | `FlTextArea` | Static | Several lines of text. |
| [Number input](number-input.md) | `FlNumberInput` | Static | A quantity that is typed or stepped. |
| [Slider](slider.md) | `FlSlider` | Static | A number chosen along a range, where the place in the range matters more than the exact digits, such as a focal point or a volume. |
| [Select](select.md) | `FlSelect` | Static | Pick one value from a short list. |
| [Combobox](combobox.md) | `FlCombobox` | Interactive | Search a list and choose one option, or several. |
| [File drop zone](file-drop-zone.md) | `FlFileDropZone`, `FlFileList` | Interactive | Takes one file or several, by a drop or through the dialog of the browser, and lists them while the host sends them. |
| [Checkbox, radio and switch](checkbox-radio-switch.md) | `FlCheckbox`, `FlRadioGroup`, `FlSwitch` | Static | Check several independent choices, choose one from a short list, or turn a setting on and off. |
| [Checkbox grid](checkbox-grid.md) | `FlCheckboxGrid` | Native | A matrix of choices, such as permissions by type and action or notifications by event and channel: a table of checkboxes, with a checkbox on each row and each column that ticks all of it. |
| [Segmented](segmented.md) | `FlSegmented` | Static | Two to five exclusive choices in one bordered box. |
| [Date and time](date-time.md) | `FlDateInput`, `FlTimeInput` | Static | Pick a day, a time, or a day and time with the browser's own controls. |
| [Problem summary](problem-summary.md) | `FlProblemSummary` | Static | Says that a form was refused and lists its problems, each a link to the control of its field. |
| [Theme provider](theme-provider.md) | `FlThemeProvider` | Static | Change the theme, density or reading direction in one part of a page without changing the rest. |

## For coding agents

- **Where the files are.** The package carries them in its `docs` folder: `docs/components` is this reference and `docs/guides` holds the guides it links to. After a restore they are under the package's folder of the NuGet packages directory, for the version you installed: `<packages>/fluentcms.components/<version>/docs/components/README.md`. `dotnet nuget locals global-packages --list` prints the packages directory.
- **A gap is an issue.** If the library does not do what a screen needs, report it as an issue in [fluentcms/FluentCMS.Components](https://github.com/fluentcms/FluentCMS.Components/issues), with what was needed and the component. Do not work around it with CSS in the host: the library's classes, tokens and structure are its own.
- **Whole screens.** [CSS patterns](../guides/css-patterns.md) says how to lay a page out with the library's patterns, and [Reference screens](../guides/reference-screens.md) shows the dashboard, the content list, the entry editor and the settings built from these components.
- **The other guides.** [Forms](../guides/forms.md), [theming](../guides/theming.md) and [render modes](../guides/render-modes.md) say what a file here only points to.

## Regenerating

A file here is the output of a test in `tests/FluentCMS.Components.Tests`, which fails when a committed file differs from what the gallery pages and the source say, or when a public component has no file. After a change to a gallery page or to a component, run from the root of the repository:

```powershell
$env:FLUENTCMS_WRITE_REFERENCE = '1'; dotnet test --project tests/FluentCMS.Components.Tests --filter-class "*ComponentReferenceTests"
```
