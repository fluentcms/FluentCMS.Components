using System.Collections.Specialized;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using FluentCMS.Components.Browser.Screens;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SiteSettingsTests(GalleryFixture gallery)
{
    private const string Path = "settings";
    private const string Name = "Northwind Field Notes";
    private const string Description = "Independent release notes & guides.";
    private const string DomainSignup = "People with an address at northwind.example";
    private static readonly string[] SectionTitles = ["Identity", "Language and region", "Content", "Access", "Danger zone"];
    private static readonly (string Name, string Value)[] PostedSettings =
    [
        ("Settings.SiteName", Name), ("Settings.Description", Description), ("Settings.Locale", "fr"),
        ("Settings.TimeZone", "Europe/Lisbon"),
        ("Settings.DateFormat", "iso"), ("Settings.PublishTime", "10:15"), ("Settings.AiAssist", "true"),
        ("Settings.DraftComments", "true"), ("Settings.Signup", "domain"), ("Settings.MailSignup", "true"),
        ("Settings.MailApiKey", "true"), ("Settings.Maintenance", "true"),
    ];
    private static readonly string[] OmittedSettings = ["Settings.ScheduledPublishing", "Settings.MailFailure", "locked_versions"];

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativePostReturnsRangeErrorAndReceivesTheCorrectionWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        await EditSettingsAsync(page);
        ILocator logo = page.Locator("#set-logo");
        await Expect(logo).ToHaveAccessibleNameAsync("Logo");
        Assert.Null(await logo.GetAttributeAsync("name"));
        await logo.SetInputFilesAsync(new FilePayload { Name = "preview.png", MimeType = "image/png", Buffer = [1, 2, 3] });
        Assert.Equal(1, await logo.EvaluateAsync<int>("input => input.files.length"));
        Assert.True(await page.Locator("#set-page-size").EvaluateAsync<bool>("el => el.validity.rangeOverflow"));

        NameValueCollection first = await PostAsync(page, "#settings-save");
        AssertPayload(first, "500");
        Assert.Equal(0, await logo.EvaluateAsync<int>("input => input.files.length"));
        await AssertRangeErrorAsync(page);
        await AssertEditedSettingsAsync(page, "500");
        await FollowErrorLinkAsync(page);

        await page.Locator("#set-page-size").FillAsync("45");
        NameValueCollection corrected = await PostAsync(page, "#settings-save");
        AssertPayload(corrected, "45");
        await AssertSavedAsync(page);
        await AssertEditedSettingsAsync(page, "45");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativeDiscardAndTypedDeleteConfirmationWorkWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        await page.Locator("#set-name").FillAsync("Unsaved name");
        await page.Locator("#set-locale").SelectOptionAsync("de");
        var address = new Uri(page.Url);
        var keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#settings-discard");
        await keys.AssertFocusNameAsync("Discard changes");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#set-name")).ToHaveValueAsync("Northwind Journal");
        await Expect(page.Locator("#set-locale")).ToHaveValueAsync("en");
        await Expect(page).ToHaveURLAsync(address.AbsoluteUri);
        await Expect(page.Locator("#settings-saved")).ToHaveCountAsync(0);

        // The dialog opens through its invoker command. Closing it sends nothing.
        int posts = 0;
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                Interlocked.Increment(ref posts);
            }
        };
        ILocator dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete Northwind Journal?" });
        await keys.TabToAsync("#settings-delete-open", maxPresses: 140);
        await keys.AssertFocusNameAsync("Delete the site…");
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#settings-delete-name")).ToBeFocusedAsync();
        await page.Locator("#settings-delete-cancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#settings-delete-open")).ToBeFocusedAsync();

        // The browser holds the form back until the name matches, with no script.
        await keys.PressAsync("Enter");
        await page.Locator("#settings-delete-name").FillAsync("Northwind");
        Assert.True(await page.Locator("#settings-delete-name").EvaluateAsync<bool>("input => input.validity.patternMismatch"));
        await page.Locator("#settings-delete-confirm").ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.Equal(0, Volatile.Read(ref posts));

        await page.Locator("#settings-delete-name").FillAsync("Northwind Journal");
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#settings-delete-confirm").ClickAsync(), r => r.Request.Method == "POST");
        var posted = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal(("settings-delete", "Northwind Journal"), (posted["_handler"], posted["Confirm.Name"]));
        Assert.Null(posted["Settings.SiteName"]);
        await Expect(page.Locator("#settings-deleted")).ToContainTextAsync("Northwind Journal was deleted");
        await Expect(page.Locator("#settings-deleted-state")).ToHaveTextAsync("Deleted");
        await Expect(page.Locator("#settings-form")).ToHaveCountAsync(0);
        await ScreenChecks.AssertFrameAsync(page, mode, "Site settings", "Site settings");

        await page.Locator("#settings-restore").ClickAsync();
        await Expect(page.Locator("#settings-form")).ToBeVisibleAsync();
        await Expect(page.Locator("#set-name")).ToHaveValueAsync("Northwind Journal");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task CorrectionLinkPreservesThePostedDraftAndExactQuery(RenderMode mode)
    {
        const string query = "?theme=light&density=comfortable&dir=ltr";
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new()
        {
            JavaScriptEnabled = false,
            ViewportSize = new() { Width = 1440, Height = 900 },
        });
        IPage page = await OpenStaticAsync(context, mode, query);
        await page.Locator("#set-name").FillAsync(Name);
        await page.Locator("#set-page-size").FillAsync("500");
        var invalid = await PostAsync(page, "#settings-save");
        Assert.Equal(Name, Assert.Single(invalid.GetValues("Settings.SiteName") ?? []));
        Assert.Equal("500", Assert.Single(invalid.GetValues("Settings.ItemsPerPage") ?? []));
        await AssertRangeErrorAsync(page);
        Assert.EndsWith(query, page.Url, StringComparison.Ordinal);
        string documentUrl = page.Url;
        double timeOrigin = await page.EvaluateAsync<double>("performance.timeOrigin");
        int documentRequests = 0;
        EventHandler<IRequest> record = (_, request) =>
        {
            if (request.IsNavigationRequest && request.Frame == page.MainFrame)
            {
                Interlocked.Increment(ref documentRequests);
            }
        };
        page.Request += record;

        async Task AssertSameDraftAsync(string target)
        {
            await Expect(page).ToHaveURLAsync($"{documentUrl}#{target}");
            Assert.Equal(timeOrigin, await page.EvaluateAsync<double>("performance.timeOrigin"));
            Assert.Equal(0, Volatile.Read(ref documentRequests));
            await Expect(page.Locator("#set-name")).ToHaveValueAsync(Name);
            await Expect(page.Locator("#set-page-size")).ToHaveValueAsync("500");
            await Expect(page.Locator("#set-page-size__error")).ToBeVisibleAsync();
        }

        await FollowErrorLinkAsync(page);
        await AssertSameDraftAsync("set-page-size");
        await page.SetViewportSizeAsync(320, 800);

        await page.Locator("#set-name").FillAsync("Temporary browser edit");
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#settings-discard");
        await keys.PressAsync("Enter");
        await AssertSameDraftAsync("set-page-size");
        await Expect(page.Locator("#settings-unsaved")).ToHaveTextAsync("Unsaved changes");

        page.Request -= record;
        await page.Locator("#set-page-size").FillAsync("45");
        var corrected = await PostAsync(page, "#settings-save");
        Assert.Equal(Name, Assert.Single(corrected.GetValues("Settings.SiteName") ?? []));
        Assert.Equal("45", Assert.Single(corrected.GetValues("Settings.ItemsPerPage") ?? []));
        await Expect(page.Locator("#settings-saved-name")).ToHaveTextAsync(Name);
        await Expect(page.Locator("#settings-saved-size")).ToHaveTextAsync("45");
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveSaveAndDiscardUseTheBoundModel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await EditSettingsAsync(page);
        await Expect(page.Locator("#settings-unsaved.fl-badge--warning.fl-badge--dot")).ToHaveTextAsync("Unsaved changes");
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);
        await AssertEditedSettingsAsync(page, "500");
        await FollowErrorLinkAsync(page);

        await page.Locator("#set-page-size").FillAsync("45");
        await page.Locator("#settings-save").ClickAsync();
        await AssertSavedAsync(page);

        await page.Locator("#set-name").FillAsync("Discard this temporary name");
        await page.Locator("#set-name").PressAsync("Tab");
        await Expect(page.Locator("#settings-unsaved")).ToHaveTextAsync("Unsaved changes");
        await page.Locator("#set-locale").SelectOptionAsync("de");
        ILocator date = RadioGroup(page, "Date format").Locator("input[value=day-first]");
        ILocator signup = RadioGroup(page, "Who can sign up").Locator("input[value=anyone]");
        await date.ClickAsync();
        await Expect(date).ToBeCheckedAsync();
        await signup.ClickAsync();
        await Expect(signup).ToBeCheckedAsync();
        await page.Locator("#set-maintenance").UncheckAsync();
        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);
        await Expect(page.Locator("#set-name")).ToHaveValueAsync("Discard this temporary name");
        await Expect(page.Locator("#set-locale")).ToHaveValueAsync("de");
        await Expect(date).ToBeCheckedAsync();
        await Expect(signup).ToBeCheckedAsync();
        await Expect(page.Locator("#set-maintenance")).Not.ToBeCheckedAsync();
        var keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#settings-discard");
        await keys.AssertFocusNameAsync("Discard changes");
        await keys.PressAsync("Enter");
        await Expect(page.Locator(".fl-toast", new() { HasText = "Changes discarded" })).ToContainTextAsync("The form shows the last saved settings.");
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
        await AssertEditedSettingsAsync(page, "45");
        // A DOM-only reset would leave the abandoned values in the EditContext model.
        await page.Locator("#settings-save").ClickAsync();
        await AssertSavedAsync(page);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveChoicesAreSearchedAndTheirValuesReachTheModel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        // Several choices: typing narrows the list, Enter takes the first match, Backspace in the empty field takes the last choice out.
        ILocator locales = page.GetByRole(AriaRole.Combobox, new() { Name = "Locales" });
        await locales.FocusAsync();
        await keys.TypeAsync("sv");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Svenska" })).ToBeVisibleAsync();
        await Expect(page.Locator("#set-locales__list [role=option]")).ToHaveCountAsync(1);
        await page.AssertActiveOptionAsync("#set-locales__list", "Svenska");
        await keys.PressAsync("Enter");
        await AssertLocalesAsync(page, "en", "fr", "de", "sv");
        await keys.PressAsync("Escape");
        await keys.PressAsync("Backspace");
        await AssertLocalesAsync(page, "en", "fr", "de");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove Français" }).ClickAsync();
        await AssertLocalesAsync(page, "en", "de");
        await Expect(page.Locator("#settings-unsaved")).ToHaveTextAsync("Unsaved changes");

        // One choice: the field shows the choice, and a search that matches nothing says so.
        ILocator zone = page.GetByRole(AriaRole.Combobox, new() { Name = "Time zone" });
        await Expect(zone).ToHaveValueAsync("Europe/Berlin");
        await zone.FillAsync("Atlantis");
        await Expect(page.GetByText("No city matches.")).ToBeVisibleAsync();
        await zone.FillAsync("tok");
        await page.AssertActiveOptionAsync("#set-zone__list", "Asia/Tokyo");
        await keys.PressAsync("Enter");
        await Expect(zone).ToHaveValueAsync("Asia/Tokyo");

        await page.Locator("#settings-save").ClickAsync();
        ILocator toast = page.Locator(".fl-toast", new() { HasText = "Settings saved" });
        await Expect(toast).ToContainTextAsync("locales en, de; time zone Asia/Tokyo");
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-saved")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveDeleteAsksForTheNameAndGivesFocusBackWhenItIsCancelled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete Northwind Journal?" });
        ILocator name = page.Locator("#settings-delete-name");

        await page.Locator("#settings-delete-open").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex("cannot be undone"));
        await Expect(name).ToBeFocusedAsync();
        Assert.True(await Overlay.IsModalAsync(page.Locator("#settings-delete")));
        await Overlay.AssertTabStaysInsideAsync(page, "#settings-delete");
        await Accessibility.AssertNoViolationsAsync(page);

        // Escape closes the dialog, deletes nothing, clears what was typed and gives focus back to the button that opened it.
        await Expect(page.Locator("#settings-delete")).ToHaveAttributeAsync("data-fl-overlay-open", new System.Text.RegularExpressions.Regex("^1:[1-9]"));
        await name.FillAsync("Northwind");
        await keys.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#settings-delete-open");
        await Expect(page.Locator("#settings-form")).ToBeVisibleAsync();

        // The close button of the dialog does the same.
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#settings-delete-open");

        // The name is held back by the browser until it matches; Enter in the field then sends the form of the dialog.
        await keys.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await page.HeardOpenAsync("#settings-delete", mode);
        await Expect(name).ToHaveValueAsync("");
        await name.FillAsync("Northwind");
        await name.PressAsync("Enter");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(page.Locator("#settings-form")).ToBeVisibleAsync();
        await name.FillAsync("Northwind Journal");
        await name.PressAsync("Enter");
        await Expect(page.Locator("#settings-deleted")).ToContainTextAsync("Northwind Journal was deleted");
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-form")).ToHaveCountAsync(0);
        // The button that opened the dialog went with the form, so focus is on the region around it: the main region of the shell.
        await keys.AssertFocusAsync("#screen-main");
        Assert.False(await Overlay.IsInertAsync(page.Locator("#settings-restore")));
        await Expect(page.Locator(".fl-toast", new() { HasText = "Northwind Journal was deleted" })).ToBeVisibleAsync();

        // Putting the sample back takes its own button away; the heading of the form has focus.
        await page.Locator("#settings-restore").FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#set-name")).ToHaveValueAsync("Northwind Journal");
        await Expect(page.Locator("#settings-deleted")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync("#settings-title");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveLinksFollowAnAppearanceChangeWithoutReplacingTheDraft(RenderMode mode)
    {
        const string editedName = "Appearance navigation draft";
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        double timeOrigin = await page.EvaluateAsync<double>("performance.timeOrigin");
        await page.Locator("#set-name").FillAsync(editedName);
        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);

        string darkUrl = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}?theme=dark").AbsoluteUri;
        await page.Locator(".gallery-switches").GetByRole(AriaRole.Link, new() { Name = "Dark", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(darkUrl);
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");

        await Expect(page.Locator("#settings-tabs [aria-current=page]")).ToHaveAttributeAsync("href", "settings?theme=dark");
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Main", Exact = true }).Locator("[aria-current=page]")).ToHaveAttributeAsync("href", "settings?theme=dark");
        await Expect(page.Locator("#settings-go-to-error")).ToHaveAttributeAsync("href", $"{darkUrl}#set-page-size");
        await FollowErrorLinkAsync(page);
        await Expect(page).ToHaveURLAsync($"{darkUrl}#set-page-size");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
        Assert.Equal(timeOrigin, await page.EvaluateAsync<double>("performance.timeOrigin"));
        await Expect(page.Locator("#set-name")).ToHaveValueAsync(editedName);
        await Expect(page.Locator("#set-page-size")).ToHaveValueAsync("500");
        await AssertRangeErrorAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task ShellTabsAndBandKeepSaveInReachAndFocusInSightInAShortWindow(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 1280, Height = 400, ReducedMotion = true });
        IPage page = sample.Page;
        await ScreenChecks.AssertFrameAsync(page, mode, "Site settings", "Site settings");
        ILocator tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Site settings", Exact = true });
        await Expect(tabs.GetByRole(AriaRole.Link)).ToHaveTextAsync(["General", "Domains", "Email", "Search engines", "Backups"]);
        await Expect(tabs.Locator("[aria-current=page]")).ToHaveTextAsync("General");
        await Expect(tabs.Locator("[aria-disabled=true]")).ToHaveCountAsync(4);

        // The band of the header stays while the form scrolls under it.
        await page.Locator("#settings-delete-open").ScrollIntoViewIfNeededAsync();
        await Expect(page.Locator("#settings-save")).ToBeInViewportAsync();
        await Expect(page.Locator("#settings-identity-title")).Not.ToBeInViewportAsync();

        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);
        await Expect(tabs.Locator("[aria-current=page]")).ToContainTextAsync("has changes that are not saved");
        await FollowErrorLinkAsync(page);
        Assert.True(await page.EvaluateAsync<bool>("""
            () => document.activeElement.getBoundingClientRect().top >= document.querySelector('.gallery-screen-band--sticky').getBoundingClientRect().bottom
            """), "The field the correction link focuses lies under the band of the header.");

        await ScreenChecks.AssertFocusIsNeverObscuredAsync(page, maxStops: 220);
    }

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task At320BothDensitiesKeepActualNativeTargetsAndSections(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new()
            {
                Width = 320, Height = 800, Theme = "dark", Direction = "rtl", Density = density,
            });
            IPage page = sample.Page;
            await Expect(page.Locator(".gallery-settings .fl-card__title")).ToHaveTextAsync(SectionTitles);
            foreach (ForcedColors colors in new[] { ForcedColors.None, ForcedColors.Active })
            {
                await page.EmulateMediaAsync(new() { ForcedColors = colors });
                var undersized = await page.Locator(".gallery-settings :is(input:not([type=hidden]), textarea, select):enabled").EvaluateAllAsync<string[]>("""
                    els => els.flatMap(el => {
                      const r = el.getBoundingClientRect();
                      return r.width >= 24 && r.height >= 24 ? [] : [`${el.id}: ${r.width} x ${r.height}`];
                    })
                    """);
                Assert.Empty(undersized);
                await Wcag.AssertTargetSizesAsync(page);
                await Wcag.AssertNoHorizontalScrollAsync(page);
                await ScreenChecks.AssertMainDoesNotScrollSidewaysAsync(page);
            }
            await FieldIdentity.AssertAsync(page);
        }
    }

    [Theory]
    [ModeData]
    public async Task DeleteDialogOpensAndClosesWithoutMotionWhenMotionIsReduced(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true });
        IPage page = sample.Page;
        var keys = page.Keys();
        await page.Locator("#settings-delete-open").FocusAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Enter");
            await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
            await keys.PressAsync("Escape");
            await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeHiddenAsync();
            await keys.AssertFocusAsync("#settings-delete-open");
        });
    }

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode, string query = "")
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}{query}");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        return page;
    }

    private static async Task EditSettingsAsync(IPage page)
    {
        await page.Locator("#set-name").FillAsync(Name);
        await page.Locator("#set-description").FillAsync(Description);
        await page.Locator("#set-locale").SelectOptionAsync("fr");
        if (await IsInteractiveAsync(page))
        {
            // The searchable choices: a tag is taken out with its button, and a typed text finds a city.
            await page.GetByRole(AriaRole.Button, new() { Name = "Remove Deutsch" }).ClickAsync();
            await page.Locator("#set-zone").FillAsync("lis");
            await page.AssertActiveOptionAsync("#set-zone__list", "Europe/Lisbon");
            await page.Locator("#set-zone").PressAsync("Enter");
            await Expect(page.Locator("#set-zone")).ToHaveValueAsync("Europe/Lisbon");
        }
        else
        {
            // The same choices where nothing runs in the browser: checkboxes with one name, and a select.
            await page.Locator("#set-locales input[value=de]").UncheckAsync();
            await page.Locator("#set-zone").SelectOptionAsync("Europe/Lisbon");
        }
        await RadioGroup(page, "Date format").Locator("input[value=iso]").CheckAsync();
        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#set-publish-time").FillAsync("10:15");
        ILocator locked = page.GetByRole(AriaRole.Switch, new() { Name = "Version history", Exact = true });
        await Expect(locked).ToBeCheckedAsync();
        await Expect(locked).ToBeDisabledAsync();
        await page.GetByRole(AriaRole.Switch, new() { Name = "Scheduled publishing", Exact = true }).UncheckAsync();
        await page.GetByRole(AriaRole.Switch, new() { Name = "Comments on drafts", Exact = true }).CheckAsync();
        await RadioGroup(page, "Who can sign up").GetByRole(AriaRole.Radio, new() { Name = DomainSignup, Exact = true }).CheckAsync();
        await page.Locator("#set-mail-failure").UncheckAsync();
        await page.Locator("#set-mail-key").CheckAsync();
        await page.Locator("#set-maintenance").CheckAsync();
    }

    private static async Task AssertEditedSettingsAsync(IPage page, string size)
    {
        await Expect(page.Locator("#set-name")).ToHaveValueAsync(Name);
        await Expect(page.Locator("#set-description")).ToHaveValueAsync(Description);
        await Expect(page.Locator("#set-locale")).ToHaveValueAsync("fr");
        await AssertLocalesAsync(page, "en", "fr");
        await Expect(page.Locator("#set-zone")).ToHaveValueAsync("Europe/Lisbon");
        await Expect(page.Locator("#set-page-size")).ToHaveValueAsync(size);
        await Expect(page.Locator("#set-publish-time")).ToHaveValueAsync("10:15");
        await Expect(page.Locator("#set-maintenance")).ToBeCheckedAsync();
        await Expect(page.Locator("#set-schedule")).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#set-comments")).ToBeCheckedAsync();
        await Expect(page.Locator("#set-mail-failure")).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#set-mail-key")).ToBeCheckedAsync();
        await AssertChoiceGroupsAsync(page);
    }

    private static async Task<bool> IsInteractiveAsync(IPage page) => await page.Locator("#screen").GetAttributeAsync("data-interactive") == "true";

    // The locales the form would send: the checked boxes of the static form, or the hidden fields of the combobox.
    private static async Task AssertLocalesAsync(IPage page, params string[] expected)
    {
        ILocator fields = page.Locator("[name='Settings.Locales']:is([type=hidden], :checked)");
        await Expect(fields).ToHaveCountAsync(expected.Length);
        Assert.Equal(expected, await fields.EvaluateAllAsync<string[]>("fields => fields.map(field => field.value)"));
    }

    private static ILocator RadioGroup(IPage page, string name) => page.GetByRole(AriaRole.Radiogroup, new() { Name = name, Exact = true });

    private static async Task AssertChoiceGroupsAsync(IPage page)
    {
        var date = RadioGroup(page, "Date format");
        var signup = RadioGroup(page, "Who can sign up");
        await Expect(date).ToHaveCountAsync(1);
        await Expect(signup).ToHaveCountAsync(1);
        await Expect(date).ToHaveAttributeAsync("aria-describedby", "set-date-style__help");
        await Expect(signup).ToHaveAttributeAsync("aria-describedby", "set-signup__help");
        await Expect(date.Locator("input:checked")).ToHaveCountAsync(1);
        await Expect(date.Locator("input[value=iso]")).ToBeCheckedAsync();
        await Expect(signup.Locator("input:checked")).ToHaveCountAsync(1);
        ILocator domain = signup.GetByRole(AriaRole.Radio, new() { Name = DomainSignup, Exact = true });
        await Expect(domain).ToBeCheckedAsync();
        await Expect(domain).ToHaveAccessibleDescriptionAsync("They join as authors once the address is confirmed.");
        await Expect(page.Locator(".gallery-settings [role=radiogroup]")).ToHaveCountAsync(2);
        foreach (string name in new[] { "For editors", "Email the owners when" })
        {
            await Expect(page.GetByRole(AriaRole.Group, new() { Name = name, Exact = true })).ToHaveCountAsync(1);
        }
        // The locales are a group of checkboxes where nothing runs in the browser, and one combobox where the page is interactive.
        bool interactive = await IsInteractiveAsync(page);
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Locales", Exact = true })).ToHaveCountAsync(interactive ? 0 : 1);
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Locales", Exact = true })).ToHaveCountAsync(interactive ? 1 : 0);
    }

    private static async Task<NameValueCollection> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/static/settings", StringComparison.Ordinal));
        Assert.True(response.Ok && response.Request.IsNavigationRequest, $"Expected successful POST document, got HTTP {response.Status}.");
        await Expect(page.Locator("[data-render-mode=static] #settings-form")).ToBeVisibleAsync();
        var values = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("settings-sample", values["_handler"]);
        Assert.False(string.IsNullOrWhiteSpace(values["__RequestVerificationToken"]));
        return values;
    }

    private static void AssertPayload(NameValueCollection values, string size)
    {
        foreach (var (name, value) in PostedSettings)
        {
            Assert.Equal(value, Assert.Single(values.GetValues(name) ?? []));
        }
        Assert.Equal(size, Assert.Single(values.GetValues("Settings.ItemsPerPage") ?? []));
        Assert.Equal(["en", "fr"], values.GetValues("Settings.Locales") ?? []);
        Assert.All(OmittedSettings, name => Assert.Null(values[name]));
        Assert.DoesNotContain(values.AllKeys, name => name?.Contains("logo", StringComparison.OrdinalIgnoreCase) == true);
    }

    private static async Task AssertRangeErrorAsync(IPage page)
    {
        await Expect(page.GetByRole(AriaRole.Alert, new() { Name = "The settings were not saved" })).ToBeVisibleAsync();
        var input = page.Locator("#set-page-size");
        await Expect(input).ToHaveAccessibleNameAsync("Items per page");
        await Expect(input).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(input).ToHaveAttributeAsync("aria-describedby", "set-page-size__error set-page-size__help set-page-size__suffix");
        await Expect(page.Locator("#set-page-size__error")).ToHaveTextAsync("Enter a number from 5 to 100.");
        List<string> missing = [];
        if (await page.Locator("#settings-unsaved.fl-badge--warning").CountAsync() != 1)
        {
            missing.Add("Expected the warning badge for retained, unsaved settings.");
        }
        if (await page.GetByRole(AriaRole.Radiogroup, new() { Name = "Date format", Exact = true }).CountAsync() != 1)
        {
            missing.Add("Expected exactly one named date format radiogroup.");
        }
        if (await page.GetByRole(AriaRole.Switch, new() { Name = "Maintenance mode", Exact = true }).CountAsync() != 1)
        {
            missing.Add("Expected a named Maintenance mode switch.");
        }
        Assert.Empty(missing);
        await Expect(page.Locator("#settings-unsaved")).ToHaveTextAsync("Unsaved changes");
        await FieldIdentity.AssertAsync(page);
    }

    private static async Task FollowErrorLinkAsync(IPage page)
    {
        var keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#settings-go-to-error");
        await keys.AssertFocusNameAsync("Go to the field");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#set-page-size")).ToBeFocusedAsync();
    }

    // What .NET received: in the toast where the page is interactive, in the alert of the page that a native submission returns.
    private static async Task AssertSavedAsync(IPage page)
    {
        if (await IsInteractiveAsync(page))
        {
            await Expect(page.Locator(".fl-toast", new() { HasText = "Settings saved" }).Last).ToContainTextAsync(
                $"{Name}: 45 items per page. Default locale fr; locales en, fr; time zone Europe/Lisbon; publication time 10:15.");
            await Expect(page.Locator("#settings-saved")).ToHaveCountAsync(0);
        }
        else
        {
            await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Save status" })).ToContainTextAsync("Settings saved");
            await Expect(page.Locator("#settings-saved-name")).ToHaveTextAsync(Name);
            await Expect(page.Locator("#settings-saved-size")).ToHaveTextAsync("45");
            await Expect(page.Locator("#settings-saved-locale")).ToHaveTextAsync("fr");
            await Expect(page.Locator("#settings-saved-locales")).ToHaveTextAsync("en, fr");
            await Expect(page.Locator("#settings-saved-zone")).ToHaveTextAsync("Europe/Lisbon");
            await Expect(page.Locator("#settings-saved-time")).ToHaveTextAsync("10:15");
            await Expect(page.Locator(".fl-toast")).ToHaveCountAsync(0);
        }
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
    }
}
