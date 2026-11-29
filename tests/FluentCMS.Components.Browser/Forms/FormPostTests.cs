using System.Collections.Specialized;
using System.Globalization;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class FormPostTests(GalleryFixture gallery)
{
    private const string Path = "form-post";
    private const string FormName = "integration-draft";
    private const string EditedStart = "2026-12-03";
    private const string EditedEnd = "2026-12-01";
    private const string CorrectedEnd = "2026-12-04";
    private static readonly (string Id, string Name, string Value)[] DraftEdits =
    [
        ("title", "Model.Title", "Team handbook"),
        ("city", "Model.Address.City", "Riverside"),
        ("tag-zero", "Model.Tags[0]", "team guide"),
        ("tag-one", "Model.Tags[1]", "release notes"),
        ("notes", "Model.Notes", "Review & publish"),
        ("seats", "Model.Seats", "18"),
        ("language", "Model.Language", "fr"),
        ("start", "Model.Start", EditedStart),
        ("end", "Model.End", EditedEnd),
        ("quiet", "Model.QuietTime", ""),
        ("alias", "support_alias", "draft-help"),
    ];

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativePostPreservesValuesAfterValidationAndSavesCorrected(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        await EditDraftAsync(page, mode);
        await EditInitialDatesAsync(page, mode);
        await Expect(page.Locator("#integration-locked")).ToBeDisabledAsync();
        Assert.True(await page.Locator("#integration-seats").EvaluateAsync<bool>("el => el.validity.valid"),
            "The numeric value must be valid in the browser so that this test reaches host validation.");

        NameValueCollection first = await PostAsync(page, "#integration-save");
        AssertWire(first);
        await AssertInvalidDraftAsync(page);
        await AssertReturnedControlsAsync(page);
        await AssertSharedReviewModeAsync(page);
        await AssertNativeChoicesAsync(page);

        await CorrectDraftAsync(page, mode);
        NameValueCollection corrected = await PostAsync(page, "#integration-save");
        AssertWire(corrected, successful: true);
        await AssertSavedDraftAsync(page, mode);
        await AssertReturnedControlsAsync(page, successful: true);
        await AssertSharedReviewModeAsync(page);
        await AssertNativeChoicesAsync(page);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TopLevelValidationDoesNotImplyNestedValidation(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        await page.Locator("#integration-title").FillAsync("");
        await page.Locator("#integration-city").FillAsync("");
        var empty = await PostAsync(page, "#integration-check");
        AssertWireValue(empty, "Model.Title", "");
        AssertWireValue(empty, "Model.Address.City", "");
        await Expect(page.Locator("#integration-title__error")).ToHaveTextAsync("Enter a draft title.");
        await Expect(page.Locator("#integration-city__error")).ToHaveCountAsync(0);

        await page.Locator("#integration-title").FillAsync("Guide without a city");
        await PostAsync(page, "#integration-save");
        await Expect(page.Locator("#integration-result-city")).ToHaveTextAsync("(empty)");
        await Expect(page.Locator("#integration-saved")).ToBeVisibleAsync();

        page = await OpenStaticAsync(context, mode, "?validate-city=true");
        await page.Locator("#integration-city").FillAsync("");
        var nested = await PostAsync(page, "#integration-save");
        AssertWireValue(nested, "Model.Address.City", "");
        await Expect(page.Locator("#integration-city__error")).ToHaveTextAsync("Enter a city to use the nested check.");
        Assert.Contains("validate-city=true", page.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#integration-city")).ToHaveAttributeAsync("aria-describedby", "integration-city__error integration-city__help");
        await Expect(page.Locator("#integration-saved")).ToHaveCountAsync(0);
        await page.Locator("#integration-city").FillAsync("Riverside");
        await PostAsync(page, "#integration-save");
        await Expect(page.Locator("#integration-result-city")).ToHaveTextAsync("Riverside");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NestedCityValidationFollowsInteractiveLinksWithoutResettingTheDraft(RenderMode mode)
    {
        const string title = "Retain this edited draft title";
        const string cityError = "Enter a city to use the nested check.";
        const string include = "Include the city in submit validation";
        const string exclude = "Use default validation";
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator city = page.Locator("#integration-city");
        ILocator error = page.Locator("#integration-city__error");
        ILocator changes = page.Locator("#integration-change-count");
        int edits = 0;

        async Task EditAsync(string id, string field, string value)
        {
            ILocator input = page.Locator($"#integration-{id}");
            await input.FillAsync(value);
            await input.PressAsync("Tab");
            await Expect(changes).ToHaveTextAsync((++edits).ToString(CultureInfo.InvariantCulture));
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync(field);
        }

        async Task ToggleAsync(string link, string nextLink, string address)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = link, Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = nextLink, Exact = true })).ToBeVisibleAsync();
            await Expect(page).ToHaveURLAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}{address}").AbsoluteUri);
            await Expect(page.Locator("#integration-title")).ToHaveValueAsync(title);
            await Expect(city).ToHaveValueAsync("");
            await Expect(changes).ToHaveTextAsync(edits.ToString(CultureInfo.InvariantCulture));
        }

        await EditAsync("title", "Title", title);
        await EditAsync("city", "City", "");
        await ToggleAsync(include, exclude, "?validate-city=true#form");
        await EditAsync("seats", "Seats", "18");
        await ClickSaveAsync(page);
        // Seats is valid in HTML. Its fresh host error proves this Save ran validation, not just field-edit validation.
        ILocator seatsError = page.Locator("#integration-seats__error");
        await Expect(seatsError).ToHaveTextAsync("Choose between 1 and 12 seats for this draft.");
        await Expect(error).ToHaveTextAsync(cityError);
        await Expect(city).ToHaveAttributeAsync("aria-describedby", "integration-city__error integration-city__help");
        await Expect(page.Locator("#integration-saved")).ToHaveCountAsync(0);

        await ToggleAsync(exclude, include, "#form");
        await Expect(error).ToHaveCountAsync(0);
        await Expect(city).ToHaveAttributeAsync("aria-describedby", "integration-city__help");
        Assert.Null(await city.GetAttributeAsync("aria-invalid"));
        await Expect(seatsError).ToHaveTextAsync("Choose between 1 and 12 seats for this draft.");
        await EditAsync("seats", "Seats", "8");
        await ClickSaveAsync(page);
        await Expect(page.Locator("#integration-result-city")).ToHaveTextAsync("(empty)");
        await Expect(page.Locator("#integration-result-title")).ToHaveTextAsync(title);
        await Expect(page.Locator("#integration-result-seats")).ToHaveTextAsync("8");

        await ToggleAsync(include, exclude, "?validate-city=true#form");
        await ClickSaveAsync(page);
        await Expect(error).ToHaveCountAsync(1);
        await Expect(error).ToHaveTextAsync(cityError);
        await Expect(page.Locator("#integration-saved")).ToHaveCountAsync(0);
        await EditAsync("city", "City", "Riverside");
        await ClickSaveAsync(page);
        await Expect(page.Locator("#integration-result-city")).ToHaveTextAsync("Riverside");
        await Expect(page.Locator("#integration-result-title")).ToHaveTextAsync(title);
        await Expect(error).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveChangesNotifyAndUseTheSameValidationAndReceiver(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await page.Locator("#integration-title").FillAsync("Team handbook");
        await page.Locator("#integration-title").PressAsync("Tab");
        await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("Title");
        await Expect(page.Locator("#integration-change-count")).ToHaveTextAsync("1");
        await page.Locator("#integration-language").SelectOptionAsync("fr");
        await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("Language");
        await Expect(page.Locator("#integration-change-count")).ToHaveTextAsync("2");

        await EditDraftAsync(page, mode);
        await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("Audience");
        await EditInitialDatesAsync(page, mode);
        var address = new Uri(page.Url);
        await ClickSaveAsync(page);
        await AssertInvalidDraftAsync(page);
        await AssertReturnedControlsAsync(page);
        await AssertSharedReviewModeAsync(page);
        await AssertNativeChoicesAsync(page);
        await CorrectDraftAsync(page, mode);
        await ClickSaveAsync(page);
        await AssertSavedDraftAsync(page, mode);
        await AssertReturnedControlsAsync(page, successful: true);
        await AssertSharedReviewModeAsync(page);
        await AssertNativeChoicesAsync(page);
        await Expect(page).ToHaveURLAsync(address.AbsoluteUri);
        Assert.True(int.Parse(await page.Locator("#integration-change-count").InnerTextAsync(), CultureInfo.InvariantCulture) > 2);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task BothDensitiesKeepTargetsAndReflow(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 320, Density = density, Theme = "dark", Direction = "rtl" });
            await Wcag.AssertTargetSizesAsync(sample.Page);
            await Wcag.AssertNoHorizontalScrollAsync(sample.Page);
            await FieldIdentity.AssertAsync(sample.Page);
        }
    }

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode, string query = "")
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}{query}");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        return page;
    }

    private static async Task EditDraftAsync(IPage page, RenderMode mode)
    {
        foreach (var (id, _, value) in DraftEdits)
        {
            if (id is "start" or "end" or "quiet")
            {
                continue;
            }
            ILocator input = page.Locator($"#integration-{id}");
            if (id == "language")
            {
                await input.SelectOptionAsync(value);
            }
            else
            {
                await input.FillAsync(value);
            }
        }

        ILocator notify = page.GetByRole(AriaRole.Checkbox, new() { Name = "Notify owners" });
        ILocator digest = page.GetByRole(AriaRole.Switch, new() { Name = "Daily digest" });
        ILocator locked = page.GetByRole(AriaRole.Checkbox, new() { Name = "Required notice" });
        await Expect(notify).Not.ToBeCheckedAsync();
        await Expect(digest).ToBeCheckedAsync();
        await Expect(locked).ToBeCheckedAsync();
        await Expect(locked).ToBeDisabledAsync();
        await notify.CheckAsync();
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("NotifyOwners");
        }
        await digest.UncheckAsync();
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("DailyDigest");
        }

        var group = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Review mode", Exact = true });
        await Expect(group).ToHaveCountAsync(1);
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Owners only" })).ToBeDisabledAsync();
        // Tab enters the selected native radio. The arrow must skip the disabled middle option.
        await page.Locator("#integration-language").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Personal" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Shared" })).ToBeFocusedAsync();
        await AssertSharedReviewModeAsync(page);
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("ReviewMode");
        }

        var audience = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Who can see the draft", Exact = true });
        await Expect(audience.GetByRole(AriaRole.Radio, new() { Name = "Owners only" })).ToBeDisabledAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(audience.GetByRole(AriaRole.Radio, new() { Name = "Authors" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(audience.GetByRole(AriaRole.Radio, new() { Name = "Everyone" })).ToBeFocusedAsync();
        await AssertNativeChoicesAsync(page);
    }

    private static async Task AssertSharedReviewModeAsync(IPage page)
    {
        var group = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Review mode", Exact = true });
        await Expect(group).ToHaveCountAsync(1);
        ILocator radios = group.Locator("input[type=radio]");
        await Expect(radios).ToHaveCountAsync(3);
        Assert.All(await radios.EvaluateAllAsync<string[]>("els => els.map(el => el.name)"), name => Assert.Equal("Model.ReviewMode", name));
        await Expect(group.Locator("input:checked")).ToHaveCountAsync(1);
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Shared" })).ToBeCheckedAsync();
        ILocator disabled = group.GetByRole(AriaRole.Radio, new() { Name = "Owners only" });
        await Expect(disabled).ToBeDisabledAsync();
        await Expect(disabled).Not.ToBeCheckedAsync();
    }

    private static async Task AssertNativeChoicesAsync(IPage page)
    {
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Notify owners" })).ToBeCheckedAsync();
        await Expect(page.GetByRole(AriaRole.Switch, new() { Name = "Daily digest" })).Not.ToBeCheckedAsync();
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Required notice" })).ToBeDisabledAsync();
        var group = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Who can see the draft", Exact = true });
        await Expect(group).ToHaveCountAsync(1);
        ILocator radios = group.Locator("input[type=radio]");
        await Expect(radios).ToHaveCountAsync(3);
        Assert.All(await radios.EvaluateAllAsync<string[]>("els => els.map(el => el.name)"), name => Assert.Equal("Model.Audience", name));
        await Expect(group.Locator("input:checked")).ToHaveCountAsync(1);
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Everyone" })).ToBeCheckedAsync();
        ILocator disabled = group.GetByRole(AriaRole.Radio, new() { Name = "Owners only" });
        await Expect(disabled).ToBeDisabledAsync();
        await Expect(disabled).Not.ToBeCheckedAsync();
    }

    private static async Task EditInitialDatesAsync(IPage page, RenderMode mode)
    {
        await AssertDeliveryModelAsync(page, "2026-11-24", "2026-11-25", "09:15:30");
        await EditTemporalAsync(page, mode, "start", "Start", "date", EditedStart);
        await Expect(page.Locator("#integration-end")).ToHaveValueAsync("2026-11-25");
        if (mode.IsInteractive())
        {
            await AssertDeliveryModelAsync(page, EditedStart, "2026-11-25", "09:15:30");
        }
        await EditTemporalAsync(page, mode, "end", "End", "date", EditedEnd);
        await Expect(page.Locator("#integration-start")).ToHaveValueAsync(EditedStart);
        if (mode.IsInteractive())
        {
            await AssertDeliveryModelAsync(page, EditedStart, EditedEnd, "09:15:30");
        }
        await EditTemporalAsync(page, mode, "quiet", "QuietTime", "time", "");
    }

    private static async Task EditTemporalAsync(IPage page, RenderMode mode, string id, string field, string type, string value)
    {
        ILocator input = page.Locator($"#integration-{id}");
        await Expect(input).ToHaveAttributeAsync("type", type);
        if (value.Length == 0)
        {
            await TemporalInput.ClearOptionalAsync(page, $"integration-{id}");
        }
        else
        {
            await input.FillAsync(value);
            await Expect(input).ToHaveValueAsync(value);
            // Move focus out so a text-like input commits its native change before the next edit.
            await page.Locator("#integration-save").FocusAsync();
            await Expect(input).Not.ToBeFocusedAsync();
        }
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync(field);
            await Expect(page.Locator($"#integration-model-{id}")).ToHaveTextAsync(value.Length == 0 ? "(empty)" : value);
        }
    }

    private static async Task CorrectDraftAsync(IPage page, RenderMode mode)
    {
        await page.Locator("#integration-seats").FillAsync("8");
        await page.Locator("#integration-save").FocusAsync();
        if (mode.IsInteractive())
        {
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("Seats");
        }
        await EditTemporalAsync(page, mode, "end", "End", "date", CorrectedEnd);
    }

    private static async Task AssertDeliveryModelAsync(IPage page, string start, string end, string quiet)
    {
        await Expect(page.Locator("#integration-model-start")).ToHaveTextAsync(start);
        await Expect(page.Locator("#integration-model-end")).ToHaveTextAsync(end);
        await Expect(page.Locator("#integration-model-quiet")).ToHaveTextAsync(quiet);
    }

    private static async Task<NameValueCollection> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => submitter == "#integration-save" ? ClickSaveAsync(page) : page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/static/form-post", StringComparison.Ordinal));
        Assert.True(response.Request.IsNavigationRequest);
        Assert.Equal(200, response.Status);
        await Expect(page.Locator("main[data-render-mode=static] #integration-form")).ToBeVisibleAsync();
        var form = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal(FormName, form["_handler"]);
        Assert.False(string.IsNullOrWhiteSpace(form["__RequestVerificationToken"]), "The browser POST must carry an antiforgery token.");
        return form;
    }

    private static async Task ClickSaveAsync(IPage page)
    {
        ILocator save = page.Locator("#integration-save");
        Assert.True(await save.EvaluateAsync<bool>("el => !el.form.noValidate && !el.formNoValidate"),
            "Save must use the browser's normal constraint validation.");
        string[] blockers = await save.EvaluateAsync<string[]>("""
            save => [...save.form.elements]
              .filter(el => el.willValidate && (!el.validity.valid || el.matches(':invalid')))
              .map(el => `${el.id} (${el.type}), value='${el.value}', valid=${el.validity.valid}, badInput=${el.validity.badInput}, :invalid=${el.matches(':invalid')}: ${el.validationMessage}`)
            """);
        Assert.Empty(blockers);
        await save.ClickAsync();
    }

    private static void AssertWire(NameValueCollection form, bool successful = false)
    {
        foreach (var (id, name, value) in DraftEdits)
        {
            AssertWireValue(form, name, Expected(id, value, successful));
        }
        AssertWireValue(form, "Model.ReviewMode", "shared");
        AssertWireValue(form, "Model.NotifyOwners", "true");
        AssertWireValue(form, "Model.Audience", "everyone");
        Assert.Null(form["Model.DailyDigest"]);
        Assert.Null(form["Model.LockedNotice"]);
        Assert.Null(form["Model.LockedReference"]);
        Assert.Null(form["Alias"]);
    }

    private static void AssertWireValue(NameValueCollection form, string name, string expected)
    {
        string[] actual = form.GetValues(name) ?? [];
        Assert.True(actual.Length == 1, $"Expected exactly one submitted value for {name}; received {actual.Length}.");
        Assert.Equal(expected, actual[0]);
    }

    private static string Expected(string id, string value, bool successful) => (successful, id) switch
    {
        (true, "seats") => "8",
        (true, "end") => CorrectedEnd,
        _ => value,
    };

    private static async Task AssertReturnedControlsAsync(IPage page, bool successful = false)
    {
        foreach (var (id, _, value) in DraftEdits)
        {
            await Expect(page.Locator($"#integration-{id}")).ToHaveValueAsync(Expected(id, value, successful));
        }
    }

    private static async Task AssertInvalidDraftAsync(IPage page)
    {
        await Expect(page.Locator("#integration-saved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#integration-seats__error")).ToHaveTextAsync("Choose between 1 and 12 seats for this draft.");
        await Expect(page.Locator("#integration-seats")).ToHaveAttributeAsync("aria-invalid", "true");
        var group = page.GetByRole(AriaRole.Group, new() { Name = "Delivery window", Exact = true });
        await Expect(group).ToHaveCountAsync(1);
        await Expect(group.Locator(".fl-field__error")).ToHaveCountAsync(1);
        await Expect(group.Locator(".fl-field__error")).ToHaveTextAsync("Choose an end date on or after the start date.");
        await Expect(group).ToHaveAttributeAsync("aria-describedby",
            "integration-start__error integration-start__help integration-window-policy", new() { Timeout = 3000 });
        await Expect(group.Locator("input[aria-describedby*='__error']")).ToHaveCountAsync(0);
        await AssertDeliveryModelAsync(page, EditedStart, EditedEnd, "(empty)");
        await FieldIdentity.AssertAsync(page);
    }

    private static async Task AssertSavedDraftAsync(IPage page, RenderMode mode)
    {
        await Expect(page.Locator("#integration-saved")).ToHaveTextAsync("Saved. Values received:");
        foreach (var (id, _, value) in DraftEdits)
        {
            string expected = Expected(id, value, successful: true);
            await Expect(page.Locator($"#integration-result-{id}")).ToHaveTextAsync(expected.Length == 0 ? "(empty)" : expected);
        }
        // An interactive submit uses the existing EditContext model, not a reconstruction from form data.
        await Expect(page.Locator("#integration-result-locked")).ToHaveTextAsync(mode.IsInteractive() ? "Managed by the host" : "(not sent)");
        await Expect(page.Locator("#integration-result-review")).ToHaveTextAsync("shared");
        await Expect(page.Locator("#integration-result-audience")).ToHaveTextAsync("everyone");
        await Expect(page.Locator("#integration-result-notify")).ToHaveTextAsync("on");
        await Expect(page.Locator("#integration-result-digest")).ToHaveTextAsync("off");
        await Expect(page.Locator("#integration-result-locked-notice")).ToHaveTextAsync(mode.IsInteractive() ? "on" : "off");
        await Expect(page.Locator("#integration-window")).ToHaveAttributeAsync("aria-describedby", "integration-start__help integration-window-policy");
        await AssertDeliveryModelAsync(page, EditedStart, CorrectedEnd, "(empty)");
    }
}
