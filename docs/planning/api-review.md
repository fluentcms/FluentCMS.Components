# API review before 1.0.0

The review of the public API that C-58 ([#297](https://github.com/fluentcms/FluentCMS.Components/issues/297)) asks for, measured against section 3 of the [implementation plan](implementation-plan.md#3-what-opinionated-and-minimal-mean) and for consistency across components. The owner decided on every finding on 7 December 2026; the decisions follow the summary. They are applied (issues [#302](https://github.com/fluentcms/FluentCMS.Components/issues/302) to [#309](https://github.com/fluentcms/FluentCMS.Components/issues/309)) and published in `0.1.0-preview.6`. The API is now in `PublicAPI.Shipped.txt`, and package validation compares each pack with the release before, now `0.1.0-preview.7`.

Base: `main` at `aee2bab`. The source is `src/FluentCMS.Components/PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt` holds only `#nullable enable`.

## Summary

- **94 public types**: in `FluentCMS.Components`, 50 components, 18 enums, 18 data and helper types (options, items, `FlFile`, `FlIcons`, `FlIconDefinition`) and 2 interfaces; 5 `EventHandlers` classes, each in a namespace of its own; and the service collection extension class.
- **1,325 member lines**: 508 property getters, mostly component parameters; 140 enum values, 82 of them in `FlText`; 108 icons in `FlIcons`; 11 `FocusAsync` methods; 9 public `Dispose` methods.

Overall the API holds together. Every component that takes host attributes captures them into `IReadOnlyDictionary<string, object>? AdditionalAttributes`, which is also the type `InputBase` uses. Ids come from the host's `id` attribute, or from `FlField.For`, never from a parameter. Inputs bind with `Value` through `InputBase`. Callbacks follow one rule: `XChanged` proposes a new state the host may refuse, and `OnX` reports something that happened. Most findings below are names that drifted apart. Only a few are accidental surface.

The findings that matter most:

1. **`FlText` values are implicit** (declaration order), and neither the keys nor their format placeholders are documented. The numbers become part of the binary contract at the freeze (§1).
2. **Accidental surface:** 9 components have a public `Dispose()` and 4 others implement it explicitly. 4 of the 5 public `EventHandlers` classes are internal plumbing that Razor forces to be public. `OverlayEvents` is a host contract, but only the gallery and decision record 0006 describe it (§2).
3. **`FlBadgeTone` is the tone of everything** (alert, progress, toast), and `FlTabStatus` repeats four of its members with other numbers. `FlMenuAlign` and `FlPopoverAlign` are the same enum twice (§3).
4. **One idea, two names:** `Hint` (field label row against help under the drop zone), `Loading` against `Busy`, `Count` as `int?` against `string?`, `Status` as a slot, an enum and a file state (§4).
5. **Docs gaps:** `FocusAsync` on 9 of 11 types, `FlColumn`'s properties, `FlSortKey`, the `FlText` keys (§7).

Weights: **Must** means fix before the freeze, because it locks in an accidental or misleading contract. **Should** means it is better now than in 2.0. **Optional** is the owner's taste. "Breaking" means breaking for a host that already compiles against the preview.

## Decisions of the owner, 7 December 2026

**All of this is applied**, in issues [#302](https://github.com/fluentcms/FluentCMS.Components/issues/302) to [#309](https://github.com/fluentcms/FluentCMS.Components/issues/309), and released in `0.1.0-preview.6`. The API was then moved to `PublicAPI.Shipped.txt` and package validation turned on ([#297](https://github.com/fluentcms/FluentCMS.Components/issues/297)). The findings below describe the API as it was at `aee2bab`, before the changes.

1. **Tones.** Rename `FlBadgeTone` to `FlTone` (row 2 accepted). Keep `FlTabStatus` as its own enum (row 11 declined): a tab status has only four meanings, and a separate enum means a tab cannot be given Neutral, Info or Pending at compile time.
2. **`FlCheckboxGrid`** becomes an `InputBase<IReadOnlyList<string>>` that binds `Value` in place of `Checked` (row 8 accepted). [Record 0020](../decisions/0020-checkbox-grid.md) is amended when it is done.
3. **`FlDateInput` and `FlTimeInput` `Min` and `Max`** become typed values instead of HTML strings (row 9 accepted). The exact types need a short design step first, because a generic `TValue` cannot simply be made nullable.
4. **`FlIcons`.** Prune the icons that no component, gallery page or reference screen uses, and check the names once. Every icon that remains is part of the 1.0 contract.
5. **`FlText`.** Prefix the keys one component owns, now, together with the explicit enum values (row 12 accepted).
6. **`Count`** is `int?` everywhere: only `FlNavigationLink.Count` changes (row 7 accepted).
7. **`OverlayEvents`** is a supported host contract: it stays public under its name and is documented in a guide. The four plumbing `EventHandlers` classes get `[EditorBrowsable(EditorBrowsableState.Never)]` and move into one namespace (row 10 accepted).
8. **The additive gaps go into 1.0:** `FocusAsync` on `FlSwitch`, `FlRadioGroup`, `FlSegmented` and `FlFileDropZone`, and `Disabled` on `FlCheckboxGrid`.
9. **All the optional renames are accepted:** `FlPagination.Href` to `PageHref` (row 13); `FlCommandPaletteItem.Meta` to `Note`, `FlTable.EmptyContent` to `Empty`, `FlColumn.Actions` to `ActionsColumn` and `FlAvatar.Name` to `Person` (row 14); `FlFileList.Files` non-null (row 15).
10. **The recommendations that were not open questions are accepted:** explicit `IDisposable.Dispose()` on the nine components (row 1), `FlMenuAlign` and `FlPopoverAlign` merged into `FlAlign` (row 3), `FlFileDropZone.Hint` renamed to `Help` (row 4), `FlTable.Loading` renamed to `Busy` (row 5), and `FlTag.FocusRemoveAsync` returning `ValueTask<bool>` (row 6).

Also accepted, non-breaking, before the freeze: explicit values on every public enum, the `FlText` key reference with its placeholders, and the docs gaps of §7.

## 1. Texts: `FlText` and `IFlTextProvider`

| Finding | Recommendation | Breaking | Weight |
| --- | --- | --- | --- |
| `FlText` has no explicit values: `Close` is 0 because it comes first. The order of the file is the order of the issues (for example, `InvalidNumber = 25` sits between the pagination keys, and `Copy` to `ValueHidden` are 77 to 81). A host's provider compiled against 1.0 holds these numbers. A member inserted or moved in the file would renumber the rest and silently give a host the wrong text. The analyzer would report it, but only as a changed line. | Write every value explicitly (`Close = 0, …`), and state in the file that values are never reused or changed. **Appending is safe**: a provider returns `null` for a key it does not know, and the English text applies. **The declaration order is not a contract, but the values are.** | No | Must |
| The format placeholders are a contract nobody can read. 35 keys take arguments (`Remove` is `Remove {0}`, `SortableLifted` is `{0} lifted, place {1:N0} of {2:N0}`), and `FlTextExtensions.GetText` runs `string.Format` on the host's text. A translation with `{3}`, or with a stray `{`, throws `FormatException` during rendering. | Document every key, its English text and its arguments, in `docs/guides/setting-up-a-host.md` or a page of its own. Consider falling back to English when formatting fails. | No | Must (docs), Should (fallback) |
| Key names mix two schemes. Some keys carry a component prefix (`TableEmpty`, `PaginationNext`, `FileRetry`, `SortableMoved`, `ComboboxAdd`). Others have none although one component owns them: `Breadcrumb`, `ShowOneMoreLevel`, `ShowMoreLevels` (breadcrumb); `Navigation`, `OpenNavigation`, `CloseNavigation`, `SkipToContent` (shell and navigation); `Notifications` (toast region); `ShowPassword`, `ShowValue`, `ValueHidden`, `Copy`, `Copied`, `CopyRefused` (text input and text area); `Decrease`, `Increase` (number input); `TabStatus`, `FieldCountOver`, `CheckboxGridAll`. | Either keep the names and write down the rule ("shared words have no prefix"), or prefix the keys one component owns (`BreadcrumbShowMoreLevels`, `TextInputShowPassword`). A rename breaks every provider that names the key. | Yes, source (renames) | Optional; open question 5 |
| `IFlTextProvider.GetText(FlText) -> string?`, registered with `TryAddSingleton` | Keep. `null` means "use English", which makes appending keys safe. The guide should say to register the provider before `AddFluentCmsComponents()` (or with `Replace`), because of `TryAdd`. | No | Optional (docs) |

## 2. Accidental surface

| Member | Finding | Recommendation | Breaking | Weight |
| --- | --- | --- | --- | --- |
| `Dispose()` on `FlCheckboxGrid`, `FlCommandPalette`, `FlProblemSummary`, `FlSplitButton`, `FlTab`, `FlTabs`, `FlToastRegion`, `FlTooltip` and `FlTree` | Public only because `@implements IDisposable` or the partial class wrote it that way. `FlAppShell`, `FlField`, `FlNavigation` and `FlNavigationLink` implement it explicitly (`void IDisposable.Dispose()`), so the library already does both. No host should call it, since the renderer owns component lifetime. | Implement it explicitly everywhere. Removes 9 members. | Yes, but only for a host that calls `Dispose` on a component | Must |
| `FluentCMS.Components.{Copy,Disclosure,Sortable,Tree}Events.EventHandlers` | Plumbing for the script's DOM events (`onflcopy`, `onfldisclosuretoggle`, `onflsortablerequest`, `onfltreerequest`…). **They cannot be internal:** a check with the .NET 10 Razor compiler showed that an `internal` `[EventHandler]` class is ignored, and `@onflx` is then emitted as plain markup. Each sits in a namespace of its own, so a host that does not import it never sees the event. | Keep them public, but mark them `[EditorBrowsable(EditorBrowsableState.Never)]`. Optionally, move the four into one namespace (`FluentCMS.Components.Internal`) with one `EventHandlers` class that carries the four attributes. | Moving: source, only for a host that imports these namespaces (none should) | Should |
| `FluentCMS.Components.OverlayEvents.EventHandlers` (`onfloverlaytoggle`) | Not plumbing: [record 0006](../decisions/0006-overlay-contract.md) gives hosts the overlay contract (`data-fl-overlay-open` with `@onfloverlaytoggle`), and the gallery's Overlays page uses it on raw markup. No component or guide page documents it. | Keep it public under its name, and document it as the host contract in a guide (render modes or overlays). | No | Should; open question 7 |
| `FlSortableMove.TryParse` and `TryApply<TItem>` | Public helpers on a data type. They are deliberate: [record 0010](../decisions/0010-command-palette-and-sortable-list.md) gives them to a static host that reads a posted move. | Keep. | — | — |
| Public parameterless constructors of components, the `FlIconDefinition()` struct constructor, and `FlToastMessage()` with a `required Title` | Required by Razor or by the language. `default(FlIconDefinition)` renders nothing, because `Content` returns `""`. | Keep. | — | — |
| `FlFile.Status`, `Progress` and `Error` have public setters on a sealed class | Deliberate ([record 0009](../decisions/0009-file-drop-zone.md): the host updates a file and renders again). The only mutable data type in the API; every other option or item uses `init`. | Keep. Say in the docs that a change is seen at the next render. | — | — |

## 3. Enums

| Enum | Finding | Recommendation | Breaking | Weight |
| --- | --- | --- | --- | --- |
| `FlBadgeTone` (Neutral 0, Accent 1, Success 2, Warning 3, Danger 4, Info 5, Pending 6) | Used by `FlBadge.Tone`, `FlAlert.Tone`, `FlProgress.Tone` and `FlToastMessage.Tone`. The name ties three other components to the badge. | Rename it to `FlTone`. | Yes, source and binary, for every host that sets a tone | Should; open question 1 |
| `FlTabStatus` (Accent 0, Success 1, Warning 2, Danger 3) | Four of the tones again, with other numbers. | Use `FlTone` and reject Neutral, Info and Pending, or keep it and write down why. | Yes, if replaced | Optional; open question 1 |
| `FlMenuAlign` and `FlPopoverAlign` (Start 0, End 1, both) | The same enum twice, for the same idea (which edge of the trigger the panel lines up with). | Merge them into `FlAlign`. Keep `FlTooltipPlacement` (Above, Below, Start, End), `FlDrawerSide` and `FlToastPosition`, which differ. | Yes, source and binary | Should |
| `FlSize` (Small 0, Medium 1, Large 2) and `FlAvatarSize` (…, ExtraLarge 3) | Every parameter defaults to `Medium`, but `default(FlSize)` is `Small`. This is harmless in Razor and surprising in code. `FlAvatarSize` exists only for `ExtraLarge`. | Keep, and write the values explicitly as for `FlText`. | No | Optional |
| Every other enum | Values are implicit, as in `FlText`. | Write explicit values in every public enum before the freeze. | No | Should |

## 4. Parameter names and types across components

| Idea | Finding | Recommendation | Breaking | Weight |
| --- | --- | --- | --- | --- |
| `Hint` | `FlField.Hint` is short text at the end of the label row ("Optional"). `FlFileDropZone.Hint` is the text under the control that describes it, which is what `FlField.Help` is. | Rename `FlFileDropZone.Hint` to `Help`. | Yes, source | Should |
| Waiting | `Busy` on `FlButton`, `FlMenuItem`, `FlSplitButton` and `FlEmptyState` (it renders `aria-busy` or a spinner). `FlTable.Loading` does the same for skeleton rows. | Rename `FlTable.Loading` to `Busy`. Keep `LoadingText` (combobox, palette), which is text. | Yes, source | Should |
| `Count` | `int?` on `FlTab`, `FlTreeItem` and `FlSegmentedOption`; `string?` on `FlNavigationLink` ("format it yourself"). | Pick one type. `string?` lets the host format, and `int?` lets the library format for the culture. | Yes, for whichever side changes | Should; open question 6 |
| `Status` | A slot on `FlCard` (`RenderFragment`), an enum on `FlTab` (`FlTabStatus?`) and the sending state of `FlFile`. | Keep `FlFile.Status`. Consider `FlTab.Tone` if `FlTabStatus` goes (§3). | — | Optional |
| Secondary text | `Description` (checkbox, switch, radio option, menu item, dialog), `Note` (combobox option; checkbox grid cell, where it is hidden text), `Meta` (command palette item), `Text` (empty state, toast). | Keep: the meanings differ enough. At most, rename `FlCommandPaletteItem.Meta` to `Note`, like the combobox option it resembles. | Yes, if renamed | Optional |
| Visible name of an item | `Label` on options and grid items (as on HTML `<option label>`); `Text` on tags, tabs, navigation links, tree items, breadcrumb items and tooltips; `Title` on columns, cards, dialogs and sections. | Keep. Write the rule into the component guide: a choice has a `Label`, an item that is a link or a node has `Text`, a heading is a `Title`. | — | Optional (docs) |
| Accessible-name overrides | `CloseLabel`, `RemoveLabel`, `ToggleLabel` and `InputLabel` name a control. `MarkText`, `StatusText`, `ValueText`, `HiddenText` and `BadgeHiddenText` are read text. `EmptyText` and `LoadingText` are shown. `FlCommandPalette.EmptyHint` is a sentence under the empty message. | Consistent. Keep. | — | — |
| `Name` | Follows HTML on `FlDisclosure` (`<details name>`) and on the post names of `FlCheckboxGrid` and `FlSortableList`. On `FlAvatar` it is the person's name, which is not the HTML meaning. Inputs take `name` as an attribute ([record 0004](../decisions/0004-forms-model.md)). | Keep `FlAvatar.Name` (an avatar posts nothing), or rename it to `Person` if section 3 rule 4 is read strictly. | Yes, if renamed | Optional |
| `Href` | `string?` everywhere except `FlPagination.Href`, which is `Func<long, string>?` and pairs with `FlTable.SortHref`, also a function. | Rename it to `PageHref`, so a function is never named like an address. | Yes, source | Optional |
| `Disabled` / `ReadOnly` | Present where HTML has them. `ReadOnly` is missing on checkbox, switch, radio, select and segmented, as in HTML. `FlCheckboxGrid` has no `Disabled`. | Keep. Adding `FlCheckboxGrid.Disabled` later is not breaking. | — | — |
| `Size` | `FlSize` on 15 components, `FlAvatarSize` on the avatar. On `FlDialog` and `FlDrawer` it means width. | Keep. | — | — |
| `Clearable`, `AllowNew`, `Copyable`, `Secret`, `Mono`, `UpdateOnInput` | Each has one meaning. `Copyable`, `Secret`, `Mono` and `UpdateOnInput` are on both `FlTextInput` and `FlTextArea`. | Keep. | — | — |
| `Multiple` | A `bool` on `FlFileDropZone`; implied by `TValue` on `FlCombobox` (`string` against `string[]` or a list). | Keep. The type is the better signal, and the zone's value is always a list. | — | — |
| `Placeholder` | A parameter on `FlSelect` (it renders an empty option, not an HTML attribute), `FlCombobox` and `FlCommandPalette`; an attribute on `FlTextInput` and `FlTextArea`. The combobox owns `placeholder` because it renders a native select or checkboxes when static. | Keep, and say why on the combobox page. | — | — |
| Min / Max / Step | `decimal?` on `FlNumberInput`, `decimal` on `FlSlider`, the HTML string format (`string?`) on `FlDateInput` and `FlTimeInput`, and `int?` seconds for `FlTimeInput.Step`. | Strings follow HTML but are not checked by the compiler. Decide now, because a type change later is breaking. | Yes, if changed | Should; open question 3 |
| `HeadingLevel` | `int` (default 2) on `FlCard`; `int?` (null renders a paragraph) on `FlEmptyState`. | Keep: null has a meaning on the empty state only. | — | — |
| Progress | `FlProgress.Value` runs from 0 to `Max` (100). `FlFile.Progress` is a fraction from 0 to 1. | Keep (record 0009), and say so in both docs. | — | Optional |
| Negative booleans | `FlAlert.NoIcon`. | Keep: `Icon` null already means the icon of the tone. | — | — |
| `FlColumn<TRow>.Actions` (`bool`) | Shares its name with the `Actions` slot of eight components. | Keep, or rename it to `ActionsColumn`. | Yes, if renamed | Optional |

## 5. Events, callbacks and bindings

- **The rule holds.** `XChanged` is a proposal the host may refuse by passing the old value back: `OpenChanged`, `CheckedChanged`, `SelectedIdsChanged`, `SortChanged`, `ItemsChanged`, `ExpandedChanged`, `PageChanged`, `PageSizeChanged`, `CollapsedChanged`, `ValueChanged`. `OnX` reports a fact: `OnClick`, `OnClose`, `OnDismiss`, `OnRemove`, `OnRetry`, `OnFilesAdded`, `OnReorder`, `OnRun`, `OnAction`. `FlDialog` and `FlDrawer` have both `OpenChanged` and `OnClose`, and the docs say how they differ. Keep.
- **Binding names differ by what is bound:** `Value` (inputs and the file drop zone, per records 0004 and 0009), `Checked` (`FlCheckboxGrid`), `SelectedIds` (table), `Selected` (tree), `Items` (sortable list), `Files` (`FlFileList`). Record 0009 moved the file zone to `Value` "so that a host learns one way to bind". `FlCheckboxGrid` is a form control but not an `InputBase`, so `EditForm` does not see it. **Should; open question 2:** make it `InputBase<IReadOnlyList<string>>` with `Value`, or keep `Checked` and record why. Breaking (source) if changed.
- **`FlFileList.Files`** is `IReadOnlyList<FlFile>?` with a default of `null`. Every other list parameter is non-null with a default of `[]`. Make it non-null. Breaking only as a nullable warning. Optional.
- **`FlTag.FocusRemoveAsync() -> ValueTask`** throws when not interactive or not removable. The 11 `FocusAsync` methods return `ValueTask<bool>` and answer `false` instead. Align it to `ValueTask<bool>`. Breaking (source and binary). Should.
- **`FocusAsync`** is on `FlButton`, `FlCheckbox`, `FlCombobox`, `FlDateInput`, `FlNumberInput`, `FlProblemSummary`, `FlSelect`, `FlSlider`, `FlTextArea`, `FlTextInput` and `FlTimeInput`. It is missing on `FlSwitch`, `FlRadioGroup`, `FlSegmented` and `FlFileDropZone`, and adding it later is not breaking. Open question 8.
- **Argument types.** `OnClick` is `EventCallback<MouseEventArgs>` on the button, menu item and split button. `FlToastMessage.OnAction` is an `EventCallback` held in a data object, which a host builds with `EventCallback.Factory.Create(this, …)`. It is unusual, but it is what re-renders the host after the action. Keep.

## 6. Slots, generics, services and annotations

- **Slots.** `Actions` (8 components), `Footer` (5), `ChildContent` and `Status` (card) are used consistently. The templates are each needed by a component's job: `FlColumn.Cell`, `FlSortableList.ItemTemplate` and `ItemActions` ([record 0017](../decisions/0017-places-for-the-host.md)), `FlCheckboxGrid.CellAction` (its only template, [record 0020](../decisions/0020-checkbox-grid.md)) and `FlTooltip`'s `RenderFragment<FlTooltipTrigger>`. None is a pass-through for an inner part that section 3 rule 5 would decline. Two are worth a second look: `FlCommandPalette.SearchFields` (hidden inputs of the static search form) and the three header slots of `FlAppShell`. Both are places, not inner parts. Keep. `FlTable.EmptyContent` is the only slot with a `Content` suffix; it could be `Empty` (Optional, breaking).
- **Generic components.** `FlCombobox<TValue>`, `FlDateInput<TValue>` and `FlTimeInput<TValue>` have no constraint and check `TValue` at run time (the combobox in its constructor, the date input in `OnParametersSet`), because C# cannot express "string or a list of strings". `FlNumberInput` and `FlSlider` check `TValue` the same way and read the number types themselves: deriving from `InputNumber` asked for `[DynamicallyAccessedMembers(All)]` on `TValue`, which a trimmed app pays for. Keep; the docs pages already name the types allowed.
- **Services.** `AddFluentCmsComponents()` sits in `Microsoft.Extensions.DependencyInjection`, as usual, and takes no options. `IFlToastService` has `Show -> long`, `Dismiss(long) -> bool` and `Announce(string, bool assertive)`, the last per [record 0012](../decisions/0012-one-announcement-path.md). Keep.
- **Nullability.** `[EditorRequired]` sits on nullable types in some places (`FlDialog.Title`, `FlDrawer.Title`, `FlDisclosure.Summary`, `FlSplitButton.Menu`, `FlTooltip.ChildContent`, `FlTable.RowId`, `FlSortableList.ItemId`, `ItemLabel`) and on non-null types with `""` in others (`Label`, `Text`). Both work. Optional: settle on one when touching a component.
- **Trimming.** `IsTrimmable` and `IsAotCompatible` are on, the analyzers pass, and no public member needs `RequiresUnreferencedCode`. Nothing to change.
- **`FlIcons`.** 108 static icons, each a public member. Adding one is free, but removing or renaming one breaks hosts. Open question 4.

## 7. Docs against the API

Members with no entry on their docs page:

- `FocusAsync` on `FlButton`, `FlCheckbox`, `FlCombobox`, `FlDateInput`, `FlNumberInput`, `FlSelect`, `FlSlider`, `FlTextArea`, `FlTextInput` and `FlTimeInput`. Only `FlProblemSummary` documents it, and `FlTag` documents its `FocusRemoveAsync`.
- `FlColumn<TRow>`: `Key`, `Title`, `Cell`, `Sortable`, `Numeric`, `RowHeader` and `Actions` appear only in examples. `Choice` alone has a table row.
- `FlSortKey` (`Key`, `Descending`) is not named on any page.
- `FlCheckboxGridItem.Key` and `FlCheckboxGridCell.Row`, `Column` and `Value` are described only in prose. `FlBreadcrumbItem.Text` is in the example only.
- `FlPopover.AdditionalAttributes`.
- `FlText`: the keys, their English texts and their placeholders (§1). `OverlayEvents` (§2).

Docs entries with no member: none found. Every name in the first column of every parameter table is a public member, an inherited `InputBase` member, or an HTML attribute.

`PublicAPI.Unshipped.txt` is not sorted: later additions sit at the end (`CopyEvents`, `FlText.Copy` to `ValueHidden`, `Copyable`, `Secret`) or in the middle (`FlNavigationMatch.None`, `FlFileDropZone.AreaOnDrag`). This is cosmetic, and the move to shipped is the moment to sort it.

## 8. Checklist for the freeze and package validation

1. Apply the decisions on the breaking changes below while the file is still unshipped.
2. Move every line of `PublicAPI.Unshipped.txt`, sorted, into `PublicAPI.Shipped.txt`. Leave only `#nullable enable` in the unshipped file. RS0016 and RS0017 are already errors through `TreatWarningsAsErrors`.
3. In `FluentCMS.Components.csproj`: set `<EnablePackageValidation>true</EnablePackageValidation>`. There is no baseline for `1.0.0` itself; from the first release after it, set `<PackageValidationBaselineVersion>1.0.0</PackageValidationBaselineVersion>`. Validation runs on `dotnet pack`, which `ci.yml` and `publish.yml` already run. With a baseline, CI must restore the baseline package from nuget.org.
4. Intentional breaks after 1.0 go into `CompatibilitySuppressions.xml` (generated with `-p:ApiCompatGenerateSuppressionFile=true`) and only in a major version.
5. Keep the trim and AOT analyzers and `PublicApiAnalyzers` as they are. The public surface also includes `Microsoft.AspNetCore.Components.Web` 10 types (`RenderFragment`, `EventCallback`, `IBrowserFile`, `MouseEventArgs`, `InputBase<T>`), so a new major version of ASP.NET Core is a major version here too.

## Recommended breaking changes

| # | Change | Who breaks | Weight | Decision |
| --- | --- | --- | --- | --- |
| 1 | Public `Dispose()` on 9 components becomes an explicit `IDisposable.Dispose()` | A host that calls `Dispose` on a component | Must | Accepted |
| 2 | `FlBadgeTone` renamed to `FlTone` | Every host that sets a `Tone` | Should | Accepted |
| 3 | `FlMenuAlign` and `FlPopoverAlign` merged into `FlAlign` | Hosts that set `Align` | Should | Accepted |
| 4 | `FlFileDropZone.Hint` renamed to `Help` | Hosts that set it | Should | Accepted |
| 5 | `FlTable.Loading` renamed to `Busy` | Hosts that set it | Should | Accepted |
| 6 | `FlTag.FocusRemoveAsync` returns `ValueTask<bool>` | Hosts that call it (source and binary) | Should | Accepted |
| 7 | One type for `Count` (`FlNavigationLink.Count` against the three `int?`) | Hosts of whichever side changes | Should | Accepted |
| 8 | `FlCheckboxGrid` binds `Value` through `InputBase` in place of `Checked` | Hosts that bind `Checked` | Should, if the owner agrees | Accepted |
| 9 | Typed `Min` and `Max` on `FlDateInput` and `FlTimeInput` | Hosts that set them | Should, if the owner agrees | Accepted |
| 10 | The four plumbing `EventHandlers` moved into one internal-looking namespace | Only a host that imported them | Should (optional move) | Accepted |
| 11 | `FlTabStatus` replaced by `FlTone` | Hosts that set `FlTab.Status` | Optional | Declined: `FlTabStatus` stays |
| 12 | `FlText` keys owned by one component get its prefix | Text providers that name those keys | Optional | Accepted |
| 13 | `FlPagination.Href` renamed to `PageHref` | Hosts that set it | Optional | Accepted |
| 14 | `FlCommandPaletteItem.Meta` renamed to `Note`; `FlTable.EmptyContent` renamed to `Empty`; `FlColumn.Actions` renamed to `ActionsColumn`; `FlAvatar.Name` renamed to `Person` | Hosts that set them | Optional | Accepted |
| 15 | `FlFileList.Files` made non-null | Nullable warnings only | Optional | Accepted |

The non-breaking items that should land before the freeze: explicit enum values (`FlText` above all), the `FlText` key reference with placeholders, `[EditorBrowsable(Never)]` on the plumbing handlers, the `OverlayEvents` guide, and the docs gaps of §7.

## Questions and the owner's answers

1. Tones: rename `FlBadgeTone` to `FlTone`? Should `FlTabStatus` become `FlTone` as well?
   **Answer:** rename to `FlTone`. `FlTabStatus` stays its own enum, so a tab cannot be given Neutral, Info or Pending.
2. `FlCheckboxGrid`: an `InputBase` with `Value`, as record 0009 did for the file drop zone, or keep `Checked` and record why in 0020?
   **Answer:** an `InputBase<IReadOnlyList<string>>` with `Value`; record 0020 is amended when it is done.
3. `FlDateInput` and `FlTimeInput` `Min` and `Max`: keep the HTML strings, or type them as `TValue` or `DateOnly` and `TimeOnly`?
   **Answer:** typed values. The exact types need a short design step, because a generic `TValue` cannot simply be made nullable.
4. Is every one of the 108 `FlIcons` members part of the 1.0 contract, so that removing one waits for 2.0?
   **Answer:** prune the icons no component, gallery page or reference screen uses, and check the names once. Every icon that remains is 1.0 contract.
5. `FlText`: keep the current key names, or prefix the keys one component owns, now, before providers exist?
   **Answer:** prefix them now, together with the explicit values.
6. `Count`: `int?` that the library formats, or `string?` that the host formats?
   **Answer:** `int?` everywhere; only `FlNavigationLink.Count` changes.
7. Is `OverlayEvents` (`@onfloverlaytoggle` with `data-fl-overlay-open`) a supported host contract that 1.0 documents and keeps?
   **Answer:** yes. It stays public under its name and is documented in a guide.
8. Do additive gaps (`FocusAsync` on the switch, radio group, segmented and drop zone; `Disabled` on the checkbox grid) belong in 1.0, or in a minor version after it?
   **Answer:** in 1.0.
9. Are the optional renames (row 11 onwards of the table) worth breaking the preview hosts for, or do they stay as they are?
   **Answer:** all accepted (rows 12 to 15), except row 11, declined under question 1.
