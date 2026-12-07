using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class FieldTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptPostShowsServerValidationThenSavesTheCorrectedValue(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/field?theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        Assert.False(await page.EvaluateAsync<bool>("() => matchMedia('(scripting: enabled)').matches"));

        ILocator slug = page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true });
        await slug.FillAsync("Quarterly Report");
        IRequest invalid = await SubmitAsync(page);
        var posted = HttpUtility.ParseQueryString(invalid.PostData!);
        Assert.Equal("POST", invalid.Method);
        Assert.Equal(address.AbsoluteUri, invalid.Url);
        Assert.Equal("field-settings", posted["_handler"]);
        Assert.False(string.IsNullOrEmpty(posted["__RequestVerificationToken"]));
        Assert.Equal("Northwind", posted["Settings.Name"]);
        Assert.Equal("Quarterly Report", posted["Settings.Slug"]);
        Assert.Equal("ws-1042", posted["Settings.Workspace"]);
        Assert.Null(posted["Settings.Plan"]);

        slug = page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true });
        await Expect(slug).ToHaveValueAsync("Quarterly Report");
        await Expect(slug).ToHaveAttributeAsync("aria-invalid", "true");
        string error = "Use lowercase letters, digits and single hyphens.";
        await Expect(page.Locator("#form p.fl-field__error")).ToHaveTextAsync(error);
        string describedBy = (await slug.GetAttributeAsync("aria-describedby"))!;
        Assert.Equal(error, await page.Locator($"#{describedBy.Split(' ')[0]}").TextContentAsync());
        await Expect(slug).ToHaveAccessibleDescriptionAsync($"{error} Lowercase letters, digits and single hyphens. example.com/…");
        await Expect(page.Locator("#field-saved")).ToHaveCountAsync(0);

        await slug.FillAsync("quarterly-report");
        IRequest valid = await SubmitAsync(page);
        posted = HttpUtility.ParseQueryString(valid.PostData!);
        Assert.Equal("quarterly-report", posted["Settings.Slug"]);
        await Expect(page.Locator("#field-saved")).ToContainTextAsync("address “quarterly-report”, ID “ws-1042”, plan not sent.");
        await Expect(page.Locator("#form p.fl-field__error")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true })).Not.ToHaveAttributeAsync("aria-invalid", "true");
        Assert.Equal(address.AbsoluteUri, page.Url);
    }

    [Theory]
    [ModeData]
    public async Task EditFormValidationShowsAndClearsInEveryMode(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator slug = page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true });
        await slug.FillAsync("Not A Slug");
        await page.Locator("#field-submit").ClickAsync();
        slug = page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true });
        await Expect(slug).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(slug).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex("^Use lowercase letters, digits and single hyphens\\. "));
        await Expect(page.Locator("#field-saved")).ToHaveCountAsync(0);

        await slug.FillAsync("not-a-slug");
        await page.Keyboard.PressAsync("Tab");
        if (mode.IsInteractive())
        {
            // An interactive EditForm validates the field on change, before the form is submitted.
            await Expect(page.Locator("#form p.fl-field__error")).ToHaveCountAsync(0);
        }
        await page.Locator("#field-submit").PressAsync("Enter");
        await Expect(page.Locator("#field-saved")).ToContainTextAsync("address “not-a-slug”");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true })).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("#form p.fl-field__error")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData]
    public async Task BindingReachesDotNetOnChangeAndTheCounterFollowsTyping(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator title = page.Locator("#field-title");
        await title.FillAsync("Second draft");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("#field-title-value")).ToHaveTextAsync(mode.IsInteractive() ? "Second draft" : "First draft");

        ILocator project = page.GetByRole(AriaRole.Textbox, new() { Name = "Project name", Exact = true });
        string meta = (await project.GetAttributeAsync("aria-describedby"))!.Split(' ')[^1];
        await project.FillAsync("Annual");
        await Expect(page.Locator($"#{meta}")).ToHaveTextAsync(mode.IsInteractive() ? "6 / 60" : "16 / 60");
    }

    [Theory]
    [ModeData]
    public async Task LabelsHelpErrorsAndGroupsAreWiredByName(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator project = page.GetByRole(AriaRole.Textbox, new() { Name = "Project name", Exact = true });
        await Expect(project).ToHaveAccessibleDescriptionAsync("Shown in lists and in the address of the project. 16 / 60");
        await Expect(project).ToHaveAttributeAsync("required", "");
        await Expect(page.Locator("#anatomy .fl-field__required")).ToHaveAttributeAsync("aria-hidden", "true");

        ILocator email = page.GetByRole(AriaRole.Textbox, new() { Name = "Email", Exact = true });
        await Expect(email).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(email).ToHaveAccessibleDescriptionAsync("Enter an address with a domain, such as name@example.com. Used for sign-in and for notifications.");

        ILocator group = page.GetByRole(AriaRole.Group, new() { Name = "Size", Exact = true });
        await Expect(group).ToHaveAccessibleDescriptionAsync("Width and height of the preview.");
        await Expect(group.GetByRole(AriaRole.Textbox, new() { Name = "Width", Exact = true })).ToHaveValueAsync("1200");
        await Expect(group.GetByRole(AriaRole.Textbox, new() { Name = "Height", Exact = true })).ToHaveValueAsync("630");
        await Expect(page.Locator("main fieldset, main legend")).ToHaveCountAsync(0);

        string[] ids = await page.Locator("main [id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id)");
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task RepeatedRowsAreNamedGroupsAndFocusFollowsAnAddAndARemove(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator rows = page.GetByRole(AriaRole.List, new() { Name = "Headers", Exact = true });

        ILocator days = page.GetByRole(AriaRole.Group, new() { Name = "Send the report on", Exact = true });
        await Expect(days).ToHaveAccessibleDescriptionAsync("Choose at least one day. At eight in the morning, in the time zone of the site.");
        ILocator second = rows.GetByRole(AriaRole.Group, new() { Name = "Header 2", Exact = true });
        await Expect(second.GetByRole(AriaRole.Textbox, new() { Name = "Name", Exact = true })).ToHaveValueAsync("X-Site");

        await page.Locator("#header-add").FocusAsync();
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#header-3-name");
        await Expect(rows.GetByRole(AriaRole.Group, new() { Name = "Header 3", Exact = true })).ToBeVisibleAsync();
        await keys.TypeAsync("Accept");

        await page.GetByRole(AriaRole.Button, new() { Name = "Remove header 1", Exact = true }).FocusAsync();
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync("#header-add");
        await Expect(rows.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
        await Expect(rows.GetByRole(AriaRole.Group, new() { Name = "Header 1", Exact = true }).GetByRole(AriaRole.Textbox, new() { Name = "Name", Exact = true })).ToHaveValueAsync("X-Site");
        await Expect(rows.GetByRole(AriaRole.Group, new() { Name = "Header 2", Exact = true }).GetByRole(AriaRole.Textbox, new() { Name = "Name", Exact = true })).ToHaveValueAsync("Accept");
    }

    [Theory]
    [ModeData]
    public async Task AMarkIsReadWithTheLabelAndAnActionFollowsTheHelp(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();

        // The hidden text of the mark is a word of its own in the name; the asterisk is not in it.
        ILocator marked = page.Locator("#mark");
        await Expect(marked.GetByRole(AriaRole.Textbox, new() { Name = "Title (a value per locale)", Exact = true })).ToBeVisibleAsync();
        await Expect(marked.GetByRole(AriaRole.Textbox, new() { Name = "Slug (a value per locale)", Exact = true })).ToBeVisibleAsync();
        var star = (await marked.Locator(".fl-field__required").BoundingBoxAsync())!;
        var icon = (await marked.Locator(".fl-field__mark").First.BoundingBoxAsync())!;
        Assert.True(icon.X >= star.X + star.Width, "The mark is not after the asterisk.");
        Assert.True(Math.Abs(icon.Y + icon.Height / 2 - (star.Y + star.Height / 2)) <= 2, "The mark is not on the row of the label.");

        // The action follows the help and comes next after the control in the order of Tab; it describes nothing.
        ILocator details = page.GetByRole(AriaRole.Textbox, new() { Name = "Details", Exact = true });
        await Expect(details).ToHaveAccessibleDescriptionAsync("A JSON object. 35 / 500");
        var help = (await page.Locator("#actions .fl-field__help").BoundingBoxAsync())!;
        ILocator format = page.GetByRole(AriaRole.Button, new() { Name = "Format the JSON of Details", Exact = true });
        Assert.True((await format.BoundingBoxAsync())!.Y >= help.Y + help.Height, "The action is not under the help.");
        await details.FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Format the JSON of Details");

        // What it does is the host's, and needs an interactive mode; in static rendering it sends nothing.
        await keys.PressAsync("Enter");
        await Expect(details).ToHaveValueAsync(mode.IsInteractive()
            ? "{\n  \"venue\": \"LX Factory\",\n  \"floor\": 2\n}"
            : "{\"venue\": \"LX Factory\", \"floor\": 2}");
    }

    [Theory]
    [ModeData]
    public async Task ReadOnlyIsATabStopAndDisabledIsSkipped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator workspace = page.GetByRole(AriaRole.Textbox, new() { Name = "Workspace ID", Exact = true });
        await Expect(workspace).ToHaveAttributeAsync("readonly", "");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Plan", Exact = true })).ToBeDisabledAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Address", Exact = true }).FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Workspace ID");
        await keys.TypeAsync("x");
        await Expect(workspace).ToHaveValueAsync("ws-1042");
        await keys.TabAsync();
        await keys.AssertFocusAsync("#field-submit");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptPostSendsTheHostNameToItsReceiver(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/field");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator note = page.GetByRole(AriaRole.Textbox, new() { Name = "Note", Exact = true });
        await Expect(note).ToHaveAttributeAsync("name", "note");
        await note.FillAsync("Sent without script");

        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#field-note-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        var posted = HttpUtility.ParseQueryString(response.Request.PostData!);
        Assert.Equal("POST", response.Request.Method);
        Assert.Equal("field-note", posted["_handler"]);
        Assert.Equal("Sent without script", posted["note"]);
        Assert.Null(posted["_draft"]);
        await Expect(page.Locator("#field-note-saved")).ToHaveTextAsync("Received. Note “Sent without script”.");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Note", Exact = true })).ToHaveValueAsync("Sent without script");
    }

    [Theory]
    [ModeData]
    public async Task TheHostNameRendersAndTheValueIsReceivedInEveryMode(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator note = page.GetByRole(AriaRole.Textbox, new() { Name = "Note", Exact = true });
        await Expect(note).ToHaveAttributeAsync("name", "note");
        await note.FillAsync("Sent in " + mode);
        await page.Keyboard.PressAsync("Tab");
        await page.Locator("#field-note-submit").PressAsync("Enter");
        await Expect(page.Locator("#field-note-saved")).ToHaveTextAsync($"Received. Note “Sent in {mode}”.");
    }

    [Theory]
    [ModeData(Pages = ["field", "text-input", "text-area", "number-input", "segmented"])]
    public async Task EveryFieldNamesAndDescribesItsOwnControl(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path);
        await FieldIdentity.AssertAsync(sample.Page);
    }

    private static async Task<IRequest> SubmitAsync(IPage page)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#field-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        return response.Request;
    }
}
