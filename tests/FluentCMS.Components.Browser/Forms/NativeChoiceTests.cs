using System.Text.RegularExpressions;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class NativeChoiceTests(GalleryFixture gallery)
{
    private const string Path = "choices";
    private const string Signup = "#choice-signup";
    private const string Preview = "#choice-preview";
    private const string Mixed = "#choice-mixed";
    private const string Switch = "#choice-schedule";

    // The required mark and the mark are in the label of the switch with no script, and only their words are read (#256).
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptASwitchShowsItsRequiredMarkAndItsMarkAndReadsTheirWords(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}").AbsoluteUri))?.Ok);

        ILocator online = page.Locator("#choice-online");
        await Expect(online).ToHaveAccessibleNameAsync("Online");
        await Expect(online).ToHaveAttributeAsync("aria-required", "true");
        await Expect(online).Not.ToHaveAttributeAsync("required", new Regex(".*"));
        await Expect(page.Locator("label[for=choice-online] .fl-switch__required")).ToBeVisibleAsync();

        ILocator featured = page.Locator("#choice-featured");
        await Expect(featured).ToHaveAccessibleNameAsync("Featured (a value per locale)");
        await Expect(page.Locator("label[for=choice-featured] svg.fl-switch__mark")).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativePostsSendOnlySuccessfulChoicesWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        var host = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}?density=compact");
        Assert.True((await page.GotoAsync(host.AbsoluteUri))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        // The property matcher can stall with scripting disabled; this initial state is already settled.
        Assert.False(await page.Locator(Mixed).EvaluateAsync<bool>("el => el.indeterminate"));

        ILocator notify = page.Locator("#choice-notify");
        ILocator schedule = page.Locator("#choice-form-schedule");
        ILocator invited = page.Locator($"{Signup} input[value=invited]");
        ILocator domain = page.Locator($"{Signup} input[value=domain]");
        ILocator disabled = page.Locator($"{Signup} input[value=public]");
        await Expect(disabled).ToBeDisabledAsync();
        await Expect(page.Locator("#choice-locked input:disabled")).ToHaveCountAsync(3);
        await Expect(invited).Not.ToBeCheckedAsync();
        Assert.False(await invited.EvaluateAsync<bool>("el => el.validity.valid"));

        var response = await PostAsync(page, "#choice-check");
        var post = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Null(post["Settings.Signup"]);
        Assert.Null(post["Settings.Notify"]);
        Assert.Equal("true", post["Settings.Schedule"]);
        AssertLockedAbsent(post);
        var group = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Who can sign up" });
        await Expect(group).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(group).ToHaveAttributeAsync("aria-describedby", "choice-signup__error choice-signup__help choice-signup-policy");
        await Expect(page.Locator("#choice-signup__error")).ToHaveTextAsync("Choose who can sign up.");
        await Expect(page.Locator($"{Signup} input[aria-invalid]")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);

        await group.GetByText("Invited people only", new() { Exact = true }).ClickAsync();
        await Expect(invited).ToBeCheckedAsync();
        // Label activation can check a radio without moving focus to it.
        KeyboardDriver keys = page.Keys();
        await keys.TabToAsync("#choice-notify");
        await keys.ShiftTabAsync();
        await Expect(invited).ToBeFocusedAsync();
        await keys.PressAsync("ArrowDown");
        await Expect(domain).ToBeFocusedAsync();
        await Expect(domain).ToBeCheckedAsync();
        await Expect(disabled).Not.ToBeCheckedAsync();
        await page.Locator("label[for=choice-notify]").ClickAsync();
        await Expect(notify).ToBeCheckedAsync();
        await page.Locator("label[for=choice-form-schedule]").ClickAsync();
        await Expect(schedule).Not.ToBeCheckedAsync();

        response = await PostAsync(page, "#choice-save");
        post = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
        Assert.Equal("domain", Assert.Single(post.GetValues("Settings.Signup") ?? []));
        Assert.Equal("true", post["Settings.Notify"]);
        Assert.Null(post["Settings.Schedule"]);
        AssertLockedAbsent(post);
        await Expect(page.Locator("#choice-saved")).ToHaveTextAsync("Saved. Signup: domain. Notifications: on. Schedule: off.");
        await Expect(page.Locator($"{Signup} input[value=domain][checked]")).ToBeCheckedAsync();
        await Expect(group).ToHaveAttributeAsync("aria-describedby", "choice-signup__help choice-signup-policy");
        Assert.Null(await group.GetAttributeAsync("aria-invalid"));
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OutsideEditFormRadiosShareOneNameAndUseNativeArrowsEvenAfterRerender(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator group = page.Locator(Preview);
        ILocator invited = group.Locator("input[value=invited]");
        ILocator domain = group.Locator("input[value=domain]");
        ILocator unavailable = group.Locator("input[value=public]");
        await Expect(group).ToHaveRoleAsync(AriaRole.Radiogroup);
        await Expect(group).ToHaveAccessibleNameAsync("Signup preview");
        string[] names = await group.Locator("input").EvaluateAllAsync<string[]>("els => els.map(el => el.name)");
        Assert.Equal(3, names.Length);
        Assert.Equal(mode == RenderMode.Wasm ? "__fl_radio_choice-preview" : "_preview", Assert.Single(names.Distinct()));
        string? invitedId = await invited.GetAttributeAsync("id");
        string? domainId = await domain.GetAttributeAsync("id");

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"{Preview} input:checked");
        await keys.AssertFocusNameAsync("Invited people only");
        await keys.PressAsync("ArrowDown");
        await Expect(page.Locator("#choice-preview-value")).ToHaveTextAsync("domain");
        await Expect(domain).ToBeFocusedAsync();
        await Expect(domain).ToBeCheckedAsync();
        await Expect(unavailable).Not.ToBeCheckedAsync();

        await page.Locator("#choice-reorder").ClickAsync();
        await Expect(group.Locator("input").First).ToHaveAttributeAsync("value", "domain");
        await Expect(domain).ToHaveAttributeAsync("id", domainId!);
        await Expect(invited).ToHaveAttributeAsync("id", invitedId!);
        await Expect(domain).ToBeCheckedAsync();
        await group.GetByText("Invited people only", new() { Exact = true }).ClickAsync();
        await Expect(page.Locator("#choice-preview-value")).ToHaveTextAsync("invited");

        await page.Locator("label[for=choice-keep-invited]").ClickAsync();
        await group.GetByText("Verified domain", new() { Exact = true }).ClickAsync();
        await Expect(invited).ToBeCheckedAsync(); // The host rejects the new choice; the radio the browser unchecked must be restored.
        await Expect(domain).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#choice-preview-value")).ToHaveTextAsync("invited");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task SpaceTogglesCheckboxAndSwitchAndInitializerRestoresMixed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator mixed = page.Locator(Mixed);
        ILocator toggle = page.Locator(Switch);
        await Expect(mixed).ToHaveJSPropertyAsync("indeterminate", true);
        await Expect(mixed).Not.ToBeCheckedAsync();
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync(Mixed);
        await keys.AssertFocusNameAsync("Select all notifications");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#choice-all")).ToHaveTextAsync("on");
        await Expect(mixed).ToBeCheckedAsync();
        await Expect(mixed).ToHaveJSPropertyAsync("indeterminate", false);
        Assert.Null(await mixed.GetAttributeAsync("data-fl-indeterminate"));
        await page.Locator("#choice-restore-mixed").ClickAsync();
        await Expect(mixed).ToHaveJSPropertyAsync("indeterminate", true);
        await Expect(mixed).Not.ToBeCheckedAsync();

        await Expect(toggle).ToHaveRoleAsync(AriaRole.Switch);
        await keys.TabToAsync(Switch);
        await keys.AssertFocusNameAsync("Scheduled publishing");
        await keys.PressAsync("Space");
        await Expect(toggle).Not.ToBeCheckedAsync();
        await Expect(page.Locator("#choice-scheduled")).ToHaveTextAsync("off");
        await Expect(toggle).ToHaveAccessibleNameAsync("Scheduled publishing");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task InteractiveValidationDescribesTheGroupOnlyOnce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator group = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Who can sign up" });
        await page.Locator("#choice-check").ClickAsync();
        await Expect(group.Locator(".fl-field__error")).ToHaveCountAsync(1);
        await Expect(group).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(group).ToHaveAttributeAsync("aria-describedby", "choice-signup__error choice-signup__help choice-signup-policy");
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "Invited people only" })).ToHaveAccessibleDescriptionAsync("An administrator sends each invitation.");
        await Expect(group.Locator("input[aria-invalid], input[aria-describedby*='__error']")).ToHaveCountAsync(0);
        await FieldIdentity.AssertAsync(page);
        await group.GetByText("Verified domain", new() { Exact = true }).ClickAsync();
        await Expect(group.Locator(".fl-field__error")).ToHaveCountAsync(0);
        await Expect(group).ToHaveAttributeAsync("aria-describedby", "choice-signup__help choice-signup-policy");
        await page.Locator("#choice-save").ClickAsync();
        await Expect(page.Locator("#choice-saved")).ToHaveTextAsync("Saved. Signup: domain. Notifications: off. Schedule: on.");
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task TargetsStayAtLeast24By24At320EvenInForcedColors(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path,
                new() { Width = 320, Density = density, Theme = "dark", Direction = "rtl" });
            IPage page = sample.Page;
            foreach (ForcedColors colors in new[] { ForcedColors.None, ForcedColors.Active })
            {
                await page.EmulateMediaAsync(new() { ForcedColors = colors });
                var undersized = await page.Locator("main input:is([type=checkbox],[type=radio]):enabled").EvaluateAllAsync<string[]>("""
                    inputs => inputs.flatMap(el => {
                      const r = el.getBoundingClientRect();
                      return r.width >= 24 && r.height >= 24 ? [] : [`${el.id}: ${r.width} x ${r.height}`];
                    })
                    """);
                Assert.True(undersized.Length == 0, $"{density}/{colors}: {string.Join("; ", undersized)}");
                await Wcag.AssertTargetSizesAsync(page);
                await Wcag.AssertNoHorizontalScrollAsync(page);
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionStopsSwitchThumbTransitionDuringSpace(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { ReducedMotion = true });
        IPage page = sample.Page;
        var toggle = page.Locator(Switch);
        await Expect(toggle).ToBeCheckedAsync();
        var keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAndAssertPaintChangeAsync(Switch, -3);
        Assert.Equal("0s", await toggle.EvaluateAsync<string>("el => getComputedStyle(el, '::after').transitionDuration"));
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Space");
            await Expect(toggle).Not.ToBeCheckedAsync();
            await Expect(toggle).ToBeFocusedAsync();
        });
    }

    private static async Task<IResponse> PostAsync(IPage page, string submitter)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator(submitter).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath.EndsWith("/choices", StringComparison.Ordinal));
        Assert.True(response.Request.IsNavigationRequest);
        Assert.Equal(200, response.Status);
        return response;
    }

    private static void AssertLockedAbsent(System.Collections.Specialized.NameValueCollection post)
    {
        Assert.Null(post["locked_signup"]);
        Assert.Null(post["locked_notify"]);
        Assert.Null(post["locked_schedule"]);
    }
}
