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
        ("Settings.English", "true"), ("Settings.French", "true"), ("Settings.TimeZone", "Europe/Lisbon"),
        ("Settings.DateFormat", "iso"), ("Settings.PublishTime", "10:15"), ("Settings.AiAssist", "true"),
        ("Settings.DraftComments", "true"), ("Settings.Signup", "domain"), ("Settings.MailSignup", "true"),
        ("Settings.MailApiKey", "true"), ("Settings.Maintenance", "true"),
    ];
    private static readonly string[] OmittedSettings = ["Settings.German", "Settings.ScheduledPublishing", "Settings.MailFailure", "locked_versions"];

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
    public async Task NativeDiscardAndHarmlessDeletePreviewWorkWithoutJavaScript(RenderMode mode)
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

        await keys.TabToAsync("#settings-preview-trigger", maxPresses: 120);
        await keys.AssertFocusNameAsync("Preview deleting the site");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#settings-delete-preview[open]")).ToBeVisibleAsync();
        await Expect(page.Locator("#settings-preview-result")).ToHaveTextAsync("Preview only. Nothing has been deleted.");
        await Expect(page).ToHaveURLAsync(address.AbsoluteUri);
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
        await Expect(page.Locator("#settings-discarded")).ToHaveTextAsync("Changes discarded.");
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
        await page.Locator("#settings-preview-trigger").ScrollIntoViewIfNeededAsync();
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
    public async Task KeyboardPreviewDoesNotMoveThroughIntermediateFrames(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true });
        IPage page = sample.Page;
        var keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#settings-preview-trigger", maxPresses: 120);
        await keys.AssertFocusNameAsync("Preview deleting the site");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Space");
            await Expect(page.Locator("#settings-preview-result")).ToBeVisibleAsync();
            await keys.AssertFocusAsync("#settings-preview-trigger");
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
        await page.Locator("#set-locale-de").UncheckAsync();
        await page.Locator("#set-zone").SelectOptionAsync("Europe/Lisbon");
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
        await Expect(page.Locator("#set-locale-de")).Not.ToBeCheckedAsync();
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
        foreach (string name in new[] { "Locales", "For editors", "Email the owners when" })
        {
            await Expect(page.GetByRole(AriaRole.Group, new() { Name = name, Exact = true })).ToHaveCountAsync(1);
        }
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

    private static async Task AssertSavedAsync(IPage page)
    {
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Save status" })).ToContainTextAsync("Settings saved");
        await Expect(page.Locator("#settings-saved-name")).ToHaveTextAsync(Name);
        await Expect(page.Locator("#settings-saved-size")).ToHaveTextAsync("45");
        await Expect(page.Locator("#settings-saved-locale")).ToHaveTextAsync("fr");
        await Expect(page.Locator("#settings-saved-time")).ToHaveTextAsync("10:15");
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
    }
}
