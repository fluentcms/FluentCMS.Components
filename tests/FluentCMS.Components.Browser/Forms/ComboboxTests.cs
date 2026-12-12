using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class ComboboxTests(GalleryFixture gallery)
{
    private const string Path = "combobox";
    private const string Assignee = "#combo-assignee";
    private const string Teams = "#combo-teams";
    private const string Reviewer = "#combo-reviewer";
    private const string Labels = "#combo-labels";
    private const string Scope = "#combo-scope";

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ArrowEnterAndEscapeWorkTheListWhileFocusStaysInTheInput(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Assignee);
        ILocator output = page.Locator("#combo-assignee-value");
        await keys.StartAtTopAsync();
        await keys.TabToAsync(Assignee);
        await keys.AssertFocusNameAsync("Assignee");
        await Expect(input).ToHaveValueAsync("Jonas Weber");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");

        await keys.PressAsync("ArrowDown");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await AssertActiveAsync(input, "Ada Lindqvist");
        // Tomas is off: the arrow keys go round him.
        await keys.PressAsync("ArrowUp");
        await AssertActiveAsync(input, "Marta Okafor");
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(input, "Ada Lindqvist");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(input, "Priya Nair");
        await keys.AssertFocusAsync(Assignee);

        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("priya");
        await Expect(input).ToHaveValueAsync("Priya Nair");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        Assert.Null(await input.GetAttributeAsync("aria-activedescendant"));
        await Expect(Hidden(page, "sample_assignee")).ToHaveValueAsync("priya");
        await keys.AssertFocusAsync(Assignee);

        // Typing filters in .NET, and the first option of the answer becomes the active one.
        await input.FillAsync("");
        await keys.TypeAsync("ma");
        await Expect(Options(input)).ToHaveTextAsync(["Elena Marsh", "Marta Okafor", "Tomas Berg"]);
        await AssertActiveAsync(input, "Elena Marsh");
        await keys.PressAsync("Escape");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(input).ToHaveValueAsync("ma");
        await keys.PressAsync("Escape");
        await Expect(input).ToHaveValueAsync("");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(output).ToHaveTextAsync("priya");

        await keys.TypeAsync("mart");
        await AssertActiveAsync(input, "Marta Okafor");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("marta");
        await Expect(input).ToHaveValueAsync("Marta Okafor");

        // Leaving with a text that chose nothing puts the chosen label back.
        await input.FillAsync("zz");
        await Expect(page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-assignee) .fl-combobox__status")).ToHaveTextAsync("No option matches.");
        await keys.TabAsync();
        await Expect(input).ToHaveValueAsync("Marta Okafor");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(output).ToHaveTextAsync("marta");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APointerChoosesClearsAndTogglesWithoutTakingFocusFromTheInput(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator input = page.Locator(Assignee);
        ILocator box = page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-assignee)");
        ILocator output = page.Locator("#combo-assignee-value");

        await input.ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Option(input, "Tomas Berg").ClickAsync(new() { Force = true });
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(output).ToHaveTextAsync("jonas");
        await Option(input, "Elena Marsh").ClickAsync();
        await Expect(output).ToHaveTextAsync("elena");
        await Expect(input).ToHaveValueAsync("Elena Marsh");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(input).ToBeFocusedAsync();
        await Expect(Option(input, "Elena Marsh")).ToHaveAttributeAsync("aria-selected", "true");

        ILocator chevron = box.GetByRole(AriaRole.Button, new() { Name = "Show options", IncludeHidden = true });
        await chevron.ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(input).ToBeFocusedAsync();
        await chevron.ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");

        await box.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await Expect(output).ToHaveTextAsync("(none)");
        await Expect(input).ToHaveValueAsync("");
        await Expect(input).ToBeFocusedAsync();
        await Expect(box.Locator("[data-fl-clear]")).ToHaveCountAsync(0);
        await Expect(Hidden(page, "sample_assignee")).ToHaveValueAsync("");

        // The list closes when focus leaves the combobox.
        await input.ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Locator("#combo-set-priya").ClickAsync();
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(input).ToHaveValueAsync("Priya Nair");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SeveralChoicesStayOpenAndBackspaceOrATagButtonRemovesOne(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Teams);
        ILocator box = page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-teams)");
        ILocator output = page.Locator("#combo-teams-value");
        ILocator tags = box.Locator(".fl-combobox__tag-label");
        await Expect(tags).ToHaveTextAsync(["Design", "Research"]);
        await Expect(box.GetByRole(AriaRole.Listbox, new() { IncludeHidden = true })).ToHaveAttributeAsync("aria-multiselectable", "true");

        await input.FocusAsync();
        await keys.PressAsync("ArrowUp");
        await AssertActiveAsync(input, "Security");
        // Billing is off, so one step back from Security is Support.
        await keys.PressAsync("ArrowUp");
        await AssertActiveAsync(input, "Support");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("design, research, support");
        await Expect(tags).ToHaveTextAsync(["Design", "Research", "Support"]);
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await AssertActiveAsync(input, "Support");
        await keys.AssertFocusAsync(Teams);

        await keys.TypeAsync("sec");
        await AssertActiveAsync(input, "Security");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("design, research, support, security");
        await Expect(input).ToHaveValueAsync("");
        await Expect(Options(input)).ToHaveCountAsync(7);
        Assert.Equal(["design", "research", "support", "security"], await HiddenValuesAsync(page, "sample_teams"));

        // A key held down to erase the text stops at the tags; a press of its own removes one.
        await keys.TypeAsync("ab");
        for (int press = 0; press < 5; press++)
        {
            await page.Keyboard.DownAsync("Backspace");
        }
        await page.Keyboard.UpAsync("Backspace");
        await Expect(input).ToHaveValueAsync("");
        await Expect(tags).ToHaveCountAsync(4);
        await keys.PressAsync("Backspace");
        await Expect(output).ToHaveTextAsync("design, research, support");
        await keys.PressAsync("Backspace");
        await Expect(output).ToHaveTextAsync("design, research");
        await keys.AssertFocusAsync(Teams);

        await box.GetByRole(AriaRole.Button, new() { Name = "Remove Design" }).ClickAsync();
        await Expect(output).ToHaveTextAsync("research");
        await Expect(tags).ToHaveTextAsync(["Research"]);
        await Expect(input).ToBeFocusedAsync();
        Assert.Equal(["research"], await HiddenValuesAsync(page, "sample_teams"));

        // A chosen option is chosen again to remove it, and an unchosen one stays out of the tags.
        await Option(input, "Research").ClickAsync();
        await Expect(output).ToHaveTextAsync("(none)");
        await Expect(tags).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeysReachTheNewValueAfterTheMatchesAndEnterAddsIt(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Labels);
        ILocator box = page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-labels)");
        ILocator output = page.Locator("#combo-labels-value");
        ILocator tags = box.Locator(".fl-combobox__tag-label");
        await Expect(tags).ToHaveTextAsync(["Urgent", "Launch"]);
        await Expect(input).ToHaveAttributeAsync("maxlength", "40");

        // With matches the first match is active, and the new value is the last option.
        await input.FocusAsync();
        await keys.TypeAsync("Cust");
        await Expect(Options(input)).ToHaveTextAsync(["Customer", "Custom work", "Add “Cust”"]);
        await AssertActiveAsync(input, "Customer");
        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(input, "Add “Cust”");
        await Expect(input).ToHaveAttributeAsync("aria-activedescendant", "combo-labels__new");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("Urgent, Launch, Cust");
        await Expect(tags).ToHaveTextAsync(["Urgent", "Launch", "Cust"]);
        await Expect(input).ToHaveValueAsync("");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(box.Locator(".fl-combobox__option--new")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync(Labels);

        // With no match it is the only option and the active one, and the status does not say that nothing matches.
        await keys.TypeAsync("Onboarding");
        await Expect(Options(input)).ToHaveTextAsync(["Add “Onboarding”"]);
        await AssertActiveAsync(input, "Add “Onboarding”");
        await Expect(box.Locator(".fl-combobox__status")).ToBeHiddenAsync();
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("Urgent, Launch, Cust, Onboarding");
        Assert.Equal(["Urgent", "Launch", "Cust", "Onboarding"], await HiddenValuesAsync(page, "sample_labels"));
        await keys.AssertFocusAsync(Labels);

        await keys.PressAsync("Backspace");
        await Expect(output).ToHaveTextAsync("Urgent, Launch, Cust");
        await Expect(tags).ToHaveTextAsync(["Urgent", "Launch", "Cust"]);
        await keys.AssertFocusAsync(Labels);

        // A text that was not added is dropped when focus leaves.
        await keys.TypeAsync("Draft");
        await AssertActiveAsync(input, "Add “Draft”");
        await keys.TabAsync();
        await Expect(input).ToHaveValueAsync("");
        await Expect(output).ToHaveTextAsync("Urgent, Launch, Cust");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutAnInteractiveModeTheNewValuesAreCheckboxesAndNoneIsOffered(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator boxes = page.Locator("#combo-labels input[type=checkbox][name=sample_labels]");
        await Expect(boxes).ToHaveCountAsync(6, new() { Timeout = 3000 });
        Assert.Equal(["Urgent", "Billing", "Customer", "Custom work", "Internal", "Launch"], await boxes.EvaluateAllAsync<string[]>("els => els.map(el => el.value)"));
        Assert.Equal(["Urgent", "Launch"], await page.Locator("#combo-labels input:checked").EvaluateAllAsync<string[]>("els => els.map(el => el.value)"));
        await Expect(page.Locator("#combo-labels input[type=text], #combo-labels [role=combobox]")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OneChoiceTakesTheTypedTextAndEnterKeepsItUntilAnArrowKeyMovesToASuggestion(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Scope);
        ILocator output = page.Locator("#combo-scope-value");
        ILocator help = page.GetByText("Matches 4 permissions", new() { Exact = true });
        await Expect(input).ToHaveValueAsync("media.*");
        await Expect(help).ToHaveCountAsync(1);

        await input.FocusAsync();
        await input.FillAsync("");
        await keys.TypeAsync("media.read");
        await Expect(output).ToHaveTextAsync("media.read");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Options(input)).ToHaveTextAsync(["media.read"]);
        await Expect(Root(input).Locator("[data-fl-active]")).ToHaveCountAsync(0);
        Assert.Null(await input.GetAttributeAsync("aria-activedescendant"));

        await keys.PressAsync("Backspace");
        await keys.PressAsync("Backspace");
        await keys.PressAsync("Backspace");
        await keys.PressAsync("Backspace");
        await keys.TypeAsync("*");
        await Expect(output).ToHaveTextAsync("media.*");
        await Expect(help).ToHaveCountAsync(1);
        await Expect(Root(input).Locator(".fl-combobox__status")).ToHaveTextAsync("No permission has this name.");
        await keys.PressAsync("Enter");
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(input).ToHaveValueAsync("media.*");
        await Expect(Hidden(page, "sample_scope")).ToHaveValueAsync("media.*");

        await input.FillAsync("");
        await keys.TypeAsync("pages");
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(input, "pages.read");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("pages.read");
        await Expect(input).ToHaveValueAsync("pages.read");
        await keys.AssertFocusAsync(Scope);

        await keys.TypeAsync(".*");
        await keys.TabAsync();
        await Expect(output).ToHaveTextAsync("pages.read.*");
        await Expect(input).ToHaveValueAsync("pages.read.*");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutAnInteractiveModeOneChoiceWithTypedTextIsATextInputWithSuggestions(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator input = page.Locator("input[type=text]#combo-scope[name=sample_scope]");
        await Expect(input).ToHaveValueAsync("media.*", new() { Timeout = 3000 });
        await Expect(input).ToHaveAttributeAsync("list", "combo-scope__list");
        await Expect(page.Locator("datalist#combo-scope__list > option")).ToHaveCountAsync(6);
        await Expect(page.Locator("#combo-scope[role=combobox]")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task RapidTextsShowOnlyTheAnswerToTheLatestOne(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Reviewer);
        ILocator box = page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-reviewer)");
        ILocator log = page.Locator("#combo-search-log");

        await input.FocusAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(Options(input)).ToHaveTextAsync(["Ada Lindqvist", "Jonas Weber"]);
        await keys.TypeAsync("pr");
        await Expect(box.GetByRole(AriaRole.Listbox)).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(box.Locator(".fl-combobox__status")).ToHaveTextAsync("Searching…");

        await Expect(Options(input)).ToHaveTextAsync(["Priya Nair", "Rosa Prieto"]);
        await AssertActiveAsync(input, "Priya Nair");
        // The slow answer to "p" arrives after the answer to "pr", and the list keeps the latter.
        await Expect(log).ToHaveTextAsync("pr, p", new() { Timeout = 10000 });
        await Expect(Options(input)).ToHaveTextAsync(["Priya Nair", "Rosa Prieto"]);
        await Expect(input).ToHaveValueAsync("pr");
        await AssertActiveAsync(input, "Priya Nair");

        await keys.PressAsync("ArrowDown");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#combo-reviewer-value")).ToHaveTextAsync("rosa");
        // Rosa is not among the options of the page; the input keeps the label she was chosen under.
        await Expect(input).ToHaveValueAsync("Rosa Prieto");
        await Expect(Options(input)).ToHaveTextAsync(["Ada Lindqvist", "Jonas Weber"]);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AKeyOrAPressBeforeTheListAnswersTheTextChoosesNoOptionOfTheOlderText(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Reviewer);
        ILocator output = page.Locator("#combo-reviewer-value");
        ILocator log = page.Locator("#combo-search-log");

        await input.FocusAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(Options(input)).ToHaveTextAsync(["Ada Lindqvist", "Jonas Weber"]);
        await AssertActiveAsync(input, "Ada Lindqvist");
        await Expect(output).ToHaveTextAsync("(none)");

        // Arrow Up and Enter on the list of the empty text would take Jonas.
        await keys.TypeBeforeTheAnswerAsync("pr", ["ArrowUp", "Enter"]);
        await Expect(log).ToHaveTextAsync("pr");
        await Expect(Options(input)).ToHaveTextAsync(["Priya Nair", "Rosa Prieto"]);
        await Expect(output).ToHaveTextAsync("(none)");
        await Expect(input).ToHaveValueAsync("pr");
        // The arrow key moves once the list answers: up from no option is the last one.
        await AssertActiveAsync(input, "Rosa Prieto");
        await keys.PressAsync("Enter");
        await Expect(output).ToHaveTextAsync("rosa");
        await Expect(input).ToHaveValueAsync("Rosa Prieto");

        await keys.PressAsync("ArrowDown");
        await Expect(Options(input)).ToHaveTextAsync(["Ada Lindqvist", "Jonas Weber"]);
        string stale = (await Option(input, "Ada Lindqvist").GetAttributeAsync("id"))!;
        await keys.TypeBeforeTheAnswerAsync("pr", [], stale);
        await Expect(log).ToHaveTextAsync("pr, pr");
        await Expect(Options(input)).ToHaveTextAsync(["Priya Nair", "Rosa Prieto"]);
        await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(output).ToHaveTextAsync("rosa");
        await Expect(input).ToHaveValueAsync("pr");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AChosenMemberThatLeavesTheOptionsStaysChosenWithItsLabel(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Assignee);
        string id = (await input.GetAttributeAsync("id"))!;
        string list = (await input.GetAttributeAsync("aria-controls"))!;

        await page.Locator("#combo-drop-chosen").ClickAsync();
        await Expect(Options(input)).ToHaveTextAsync(["Ada Lindqvist", "Priya Nair", "Elena Marsh", "Marta Okafor", "Tomas Berg"]);
        await Expect(input).ToHaveValueAsync("Jonas Weber");
        await Expect(page.Locator("#combo-assignee-value")).ToHaveTextAsync("jonas");
        await Expect(Hidden(page, "sample_assignee")).ToHaveValueAsync("jonas");

        // An active option that the next answer no longer holds stops being the active one.
        await input.FocusAsync();
        await keys.PressAsync("ArrowDown");
        await AssertActiveAsync(input, "Ada Lindqvist");
        await keys.TypeAsync("x");
        await Expect(Options(input)).ToHaveCountAsync(0);
        await Expect(input).Not.ToHaveAttributeAsync("aria-activedescendant", new System.Text.RegularExpressions.Regex(".*"));

        await page.Locator("#combo-restore").ClickAsync();
        await Expect(Options(input)).ToHaveCountAsync(6);
        await Expect(Option(input, "Jonas Weber")).ToHaveAttributeAsync("aria-selected", "true");
        Assert.Equal(id, await input.GetAttributeAsync("id"));
        Assert.Equal(list, await input.GetAttributeAsync("aria-controls"));
        await Expect(page.Locator($"#{list}")).ToHaveCountAsync(1);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheFormCarriesTheSameNamesAndValuesAndShowsTheHostsValidation(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator assignee = page.Locator("#combo-form-assignee");
        ILocator teams = page.Locator("#combo-form-teams");
        Assert.Equal("Draft.Assignee=jonas&Draft.Teams=design&Draft.Teams=research&watcher_ids=ada&locked_reviewer=priya", await FormDataAsync(page));
        await Expect(page.Locator("#combo-form-reviewer")).ToHaveAttributeAsync("readonly", "");
        await Expect(page.Locator("#combo-form-owner")).ToBeDisabledAsync();

        await page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-form-assignee)").GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await teams.FocusAsync();
        await keys.PressAsync("Backspace");
        await keys.PressAsync("Backspace");
        await Expect(page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-form-teams) .fl-combobox__tag")).ToHaveCountAsync(0);
        Assert.Equal("Draft.Assignee=&watcher_ids=ada&locked_reviewer=priya", await FormDataAsync(page));

        await page.Locator("#combo-server-check").ClickAsync();
        await Expect(assignee).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(assignee).ToHaveAttributeAsync("aria-required", "true");
        await Expect(assignee).ToHaveAttributeAsync("aria-describedby", "combo-form-assignee__error combo-form-assignee__help");
        await Expect(page.Locator("#combo-form-assignee__error")).ToHaveTextAsync("Choose an assignee.");
        await Expect(teams).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#combo-form-teams__error")).ToHaveTextAsync("Choose at least one team.");
        await Expect(page.Locator("#combo-saved")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);

        await assignee.FocusAsync();
        await keys.TypeAsync("ada");
        await AssertActiveAsync(assignee, "Ada Lindqvist");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#combo-form-assignee__error")).ToHaveCountAsync(0);
        Assert.Null(await assignee.GetAttributeAsync("aria-invalid"));
        await teams.FocusAsync();
        await keys.TypeAsync("front");
        await AssertActiveAsync(teams, "Frontend");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#combo-form-teams__error")).ToHaveCountAsync(0);
        Assert.Equal("Draft.Assignee=ada&Draft.Teams=frontend&watcher_ids=ada&locked_reviewer=priya", await FormDataAsync(page));


        // Neither Enter above sent the form. A read-only combobox opens for neither a key nor a press.
        await Expect(page.Locator("#combo-saved")).ToHaveCountAsync(0);
        ILocator reviewer = page.Locator("#combo-form-reviewer");
        await reviewer.ClickAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(reviewer).ToBeFocusedAsync();
        await Expect(reviewer).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-form-reviewer) .fl-combobox__popover")).ToBeHiddenAsync();

        // With its list closed, Enter in the input is the form's.
        await teams.FocusAsync();
        await Expect(teams).ToHaveAttributeAsync("aria-expanded", "false");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#combo-saved")).ToHaveTextAsync("Saved. Assignee: ada. Teams: frontend. Watchers: ada. Reviewer: priya. Owner: ada.");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutJavaScriptTheSelectAndTheCheckboxesPostTheSameNamesAndValues(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator assignee = page.Locator("select#combo-form-assignee");
        await Expect(assignee).ToHaveValueAsync("jonas", new() { Timeout = 3000 });
        await Expect(assignee.Locator("option")).ToHaveTextAsync(["Choose a member", "Ada Lindqvist", "Jonas Weber", "Priya Nair", "Elena Marsh", "Marta Okafor", "Tomas Berg"]);
        await Expect(assignee.Locator("option[value=tomas]")).ToBeDisabledAsync();
        ILocator teams = page.Locator("#combo-form-teams input[type=checkbox][name='Draft.Teams']");
        await Expect(teams).ToHaveCountAsync(7);
        await Expect(page.Locator("#combo-form-teams input:checked")).ToHaveCountAsync(2);
        await Expect(page.Locator("#combo-form-teams input[value=billing]")).ToBeDisabledAsync();
        await Expect(page.Locator("#combo-form").GetByRole(AriaRole.Group, new() { Name = "Teams", Exact = true })).ToHaveCountAsync(1);
        await Expect(page.Locator("#combo-form").GetByRole(AriaRole.Group, new() { Name = "Operations" }).GetByRole(AriaRole.Checkbox)).ToHaveCountAsync(3);
        // No stand-in for the combobox: nothing on the page has its role, and no text box pretends to search.
        await Expect(page.Locator("main [role=combobox], main [role=listbox], main .fl-combobox__input")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);

        KeyboardDriver keys = page.Keys();
        await assignee.FocusAsync();
        await keys.AssertFocusNameAsync("Assignee");
        await keys.PressAsync("ArrowDown");
        await Expect(assignee).ToHaveValueAsync("priya");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Design");
        await keys.PressAsync("Space");
        await keys.TabAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Frontend");
        await keys.PressAsync("Space");
        await page.Locator("#combo-form").GetByRole(AriaRole.Group, new() { Name = "Watchers" }).GetByLabel("Marta Okafor").CheckAsync();
        await keys.TabToAsync("#combo-save");

        var response = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), IsFormPost);
        Assert.True(response.Ok);
        var form = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal(["priya"], form.GetValues("Draft.Assignee") ?? []);
        Assert.Equal(["research", "frontend"], form.GetValues("Draft.Teams") ?? []);
        Assert.Equal(["ada", "marta"], form.GetValues("watcher_ids") ?? []);
        Assert.Equal(["priya"], form.GetValues("locked_reviewer") ?? []);
        Assert.Null(form.GetValues("disabled_owner"));
        await Expect(page.Locator("#combo-saved")).ToHaveTextAsync("Saved. Assignee: priya. Teams: research, frontend. Watchers: ada, marta. Reviewer: priya. Owner: (not sent).");
        await Expect(page.Locator("select#combo-form-assignee option[selected]")).ToHaveTextAsync("Priya Nair");
        await Expect(page.Locator("#combo-form-teams input[checked]")).ToHaveCountAsync(2);
        await Expect(page.Locator("#combo-form-teams input[value=frontend]")).ToBeCheckedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutJavaScriptNoChoicePostsAnEmptyValueOrNoneAndShowsTheHostsErrors(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        ILocator assignee = page.Locator("select#combo-form-assignee");
        await assignee.SelectOptionAsync("");
        Assert.True(await assignee.EvaluateAsync<bool>("el => el.validity.valueMissing"));
        await page.Locator("#combo-form-teams input[value=design]").UncheckAsync();
        await page.Locator("#combo-form-teams input[value=research]").UncheckAsync();
        await page.Locator("#combo-save").ClickAsync();
        await Expect(assignee).ToBeFocusedAsync();
        await Expect(page.Locator("#combo-saved")).ToHaveCountAsync(0);

        var response = await page.RunAndWaitForResponseAsync(() => page.Locator("#combo-server-check").ClickAsync(), IsFormPost);
        Assert.True(response.Ok);
        var form = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal([""], form.GetValues("Draft.Assignee") ?? []);
        Assert.Null(form.GetValues("Draft.Teams"));
        await Expect(assignee).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(assignee).ToHaveAttributeAsync("aria-describedby", "combo-form-assignee__error combo-form-assignee__help");
        await Expect(page.Locator("#combo-form-assignee__error")).ToHaveTextAsync("Choose an assignee.");
        ILocator group = page.Locator("#combo-form").GetByRole(AriaRole.Group, new() { Name = "Teams", Exact = true });
        await Expect(group).ToHaveAttributeAsync("aria-describedby", "combo-form-teams__error combo-form-teams__help");
        await Expect(page.Locator("#combo-form-teams__error")).ToHaveTextAsync("Choose at least one team.");
        await Expect(page.Locator("#combo-form-teams input[aria-invalid=true]")).ToHaveCountAsync(7);
        await Expect(page.Locator("#combo-form-teams input:checked")).ToHaveCountAsync(0);
        await Expect(page.Locator("#combo-form-watchers input:checked")).ToHaveCountAsync(1);
        await Expect(page.Locator("#combo-saved")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task WorksOnAPageReachedByNavigation(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "select");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        if (!mode.IsInteractive())
        {
            await FormsPage.ScriptReadyAsync(page);
        }
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Combobox" }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Combobox");
        await FormsPage.FocusSettledAsync(page, mode);

        if (mode.IsInteractive())
        {
            ILocator input = page.Locator(Assignee);
            await input.FocusAsync();
            await page.Keys().PressAsync("ArrowDown");
            await AssertActiveAsync(input, "Ada Lindqvist");
            await page.Keys().PressAsync("Enter");
            await Expect(page.Locator("#combo-assignee-value")).ToHaveTextAsync("ada");
            await Expect(input).ToBeFocusedAsync();
            return;
        }

        // In static rendering the script leaves the select and the checkboxes to the browser.
        await Expect(page.Locator("main [role=combobox]")).ToHaveCountAsync(0);
        await page.Locator("select#combo-assignee").SelectOptionAsync("priya");
        await Expect(page.Locator("select#combo-assignee")).ToHaveValueAsync("priya");
        await page.Locator("#combo-teams").GetByText("Frontend", new() { Exact = true }).ClickAsync();
        await Expect(page.Locator("#combo-teams input[value=frontend]")).ToBeCheckedAsync();
        await Expect(page.Locator("#combo-teams input[value=frontend]")).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnOpenListPassesAxe(RenderMode mode)
    {
        foreach (string id in new[] { Assignee, Teams })
        {
            await using GalleryPage sample = await OpenAsync(mode, new() { Theme = "dark", Direction = "rtl" });
            IPage page = sample.Page;
            await page.Locator(id).FocusAsync();
            await page.Keys().PressAsync("ArrowDown");
            await page.Keys().PressAsync("ArrowDown");
            await Expect(page.Locator(id)).ToHaveAttributeAsync("aria-expanded", "true");
            await Accessibility.AssertNoViolationsAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnOpenListWithANewValuePassesAxe(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode, new() { Theme = "dark", Direction = "rtl" });
        IPage page = sample.Page;
        ILocator input = page.Locator(Labels);
        await input.FocusAsync();
        await page.Keys().TypeAsync("Cust");
        // The list answers the text first: a key pressed before it does moves in a list that is then replaced.
        await Expect(Options(input)).ToHaveTextAsync(["Customer", "Custom work", "Add “Cust”"]);
        await page.Keys().PressAsync("ArrowUp");
        await AssertActiveAsync(input, "Add “Cust”");
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task BothDensitiesReflowAndKeepTargetsAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await OpenAsync(mode, new() { Density = density, Theme = "dark", Direction = "rtl", Width = 320 });
            IPage page = sample.Page;
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await FieldIdentity.AssertAsync(page);
            if (!mode.IsInteractive())
            {
                continue;
            }

            // The open list is as wide as its box and stays inside the page; its options and the tag buttons are targets too.
            ILocator input = page.Locator(Teams);
            await input.FocusAsync();
            await page.Keys().PressAsync("ArrowDown");
            await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            double[] widths = await page.Locator(".fl-combobox:has(> .fl-combobox__box #combo-teams)").EvaluateAsync<double[]>("""
                root => [root.querySelector('.fl-combobox__box'), root.querySelector('.fl-combobox__popover')].map(el => el.getBoundingClientRect().width)
                """);
            Assert.InRange(widths[1], widths[0] - 1, widths[0] + 1);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task KeyboardFocusShowsInForcedColorsAndOpeningTheListDoesNotMove(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator(Assignee);
        await keys.StartAtTopAsync();
        // Forced colors can paint the border and the outline the same color. Sample the outline's outer pixel.
        await keys.TabToAndAssertPaintChangeAsync(Assignee, -1, page.Locator(".fl-combobox__box:has(#combo-assignee)"));
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("ArrowDown");
            await Expect(input).ToHaveAttributeAsync("aria-expanded", "true");
            await keys.PressAsync("ArrowDown");
            await AssertActiveAsync(input, "Jonas Weber");
        });
        string outline = await Option(input, "Jonas Weber").EvaluateAsync<string>("el => getComputedStyle(el).outlineStyle + ' ' + getComputedStyle(el).outlineWidth");
        Assert.DoesNotContain("none", outline, StringComparison.Ordinal);
        Assert.DoesNotContain(" 0px", outline, StringComparison.Ordinal);
    }

    private async Task<GalleryPage> OpenAsync(RenderMode mode, GalleryOptions? options = null)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, Path, options);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample;
    }

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode)
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}");
        IResponse? response = await page.GotoAsync(address.AbsoluteUri);
        Assert.True(response?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        return page;
    }

    private static ILocator Root(ILocator input) => input.Locator("xpath=ancestor::div[contains(concat(' ', @class, ' '), ' fl-combobox ')][1]");

    private static ILocator Options(ILocator input) => Root(input).Locator("[role=option] > .fl-combobox__option-label");

    private static ILocator Option(ILocator input, string label) =>
        Root(input).Locator("[role=option]").Filter(new() { Has = input.Page.GetByText(label, new() { Exact = true }) });

    private static ILocator Hidden(IPage page, string name) => page.Locator($"input[type=hidden][name='{name}']");

    private static Task<string[]> HiddenValuesAsync(IPage page, string name) =>
        Hidden(page, name).EvaluateAllAsync<string[]>("els => els.map(el => el.value)");

    private static Task<string> FormDataAsync(IPage page) => page.Locator("#combo-form").EvaluateAsync<string>("""
        form => [...new FormData(form)].filter(([name]) => !name.startsWith('_')).map(([name, value]) => `${name}=${value}`).join('&')
        """);

    // The input names the active option, and that option alone carries the mark the stylesheet draws.
    private static async Task AssertActiveAsync(ILocator input, string label)
    {
        ILocator active = Root(input).Locator("[role=option][data-fl-active]");
        await Expect(active).ToHaveCountAsync(1);
        await Expect(active.Locator(".fl-combobox__option-label")).ToHaveTextAsync(label);
        await Expect(input).ToHaveAttributeAsync("aria-activedescendant", (await active.GetAttributeAsync("id"))!);
    }

    private static bool IsFormPost(IResponse response) => response.Request.Method == "POST" && new Uri(response.Url).AbsolutePath.EndsWith("/combobox", StringComparison.Ordinal);
}
