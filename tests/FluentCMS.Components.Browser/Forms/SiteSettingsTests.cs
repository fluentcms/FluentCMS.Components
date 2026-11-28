using System.Collections.Specialized;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SiteSettingsTests(GalleryFixture gallery)
{
    private const string Path = "settings";
    private const string Name = "Northwind Field Notes";
    private const string Description = "Independent release notes & guides.";
    private static readonly string[] SectionTitles = ["Identity", "Language and region", "Content", "Access", "Danger zone"];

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
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveSaveAndDiscardUseTheBoundModel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await EditSettingsAsync(page);
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);
        await AssertEditedSettingsAsync(page, "500");
        await FollowErrorLinkAsync(page);

        await page.Locator("#set-page-size").FillAsync("45");
        await page.Locator("#settings-save").ClickAsync();
        await AssertSavedAsync(page);

        await page.Locator("#set-name").FillAsync("Discard this temporary name");
        await page.Locator("#set-locale").SelectOptionAsync("de");
        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#settings-save").ClickAsync();
        await AssertRangeErrorAsync(page);
        await page.Locator("#settings-discard").ClickAsync();
        await Expect(page.Locator("#settings-discarded")).ToHaveTextAsync("Changes discarded.");
        await Expect(page.Locator("#settings-error")).ToHaveCountAsync(0);
        await AssertEditedSettingsAsync(page, "45");
        // A DOM-only reset would leave the abandoned values in the EditContext model.
        await page.Locator("#settings-save").ClickAsync();
        await AssertSavedAsync(page);
        await FieldIdentity.AssertAsync(page);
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
            await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Settings sections" }).GetByRole(AriaRole.Link)).ToHaveCountAsync(5);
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

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode)
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}");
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
        await page.Locator("#set-page-size").FillAsync("500");
        await page.Locator("#set-publish-time").FillAsync("10:15");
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
    }

    private static async Task<NameValueCollection> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/static/settings", StringComparison.Ordinal));
        Assert.True(response.Ok && response.Request.IsNavigationRequest, $"Expected successful POST document, got HTTP {response.Status}.");
        await Expect(page.Locator("main[data-render-mode=static] #settings-form")).ToBeVisibleAsync();
        var values = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("settings-sample", values["_handler"]);
        Assert.False(string.IsNullOrWhiteSpace(values["__RequestVerificationToken"]));
        return values;
    }

    private static void AssertPayload(NameValueCollection values, string size)
    {
        Assert.Equal(Name, values["Settings.SiteName"]);
        Assert.Equal(Description, values["Settings.Description"]);
        Assert.Equal("fr", values["Settings.Locale"]);
        Assert.Null(values["Settings.German"]);
        Assert.Equal("Europe/Lisbon", values["Settings.TimeZone"]);
        Assert.Equal(size, values["Settings.ItemsPerPage"]);
        Assert.Equal("10:15", values["Settings.PublishTime"]);
        Assert.Equal("true", values["Settings.Maintenance"]);
        Assert.Null(values["locked_versions"]);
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
    }
}
