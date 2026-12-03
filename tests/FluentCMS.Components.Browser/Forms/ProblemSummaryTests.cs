using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The Problem summary page: a form refused with three problems, the focus it moves to the summary, and the links
// that take focus to the controls, one of them on a tab that is not shown.
public sealed class ProblemSummaryTests(GalleryFixture gallery)
{
    private const string Path = "problem-summary";
    private const string Title = "The person was not invited. Correct the problems and try again.";
    private const string Contact = "Give an email address or a phone number, so that the invitation reaches them.";

    [Theory]
    [ModeData]
    public async Task ARefusedFormFocusesTheSummaryAndEachLinkFocusesItsControl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator summary = page.Locator("#invite-problems");
        await Expect(summary).ToHaveCountAsync(0);

        await page.Locator("#invite-send").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(summary).ToBeFocusedAsync();
        await AssertSummaryAsync(page, mode);
        if (!mode.IsInteractive())
        {
            await FormsPage.ScriptReadyAsync(page);
        }

        ILocator role = page.Locator("#invite-role");
        await Expect(role).ToBeHiddenAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(summary.GetByRole(AriaRole.Link, new() { Name = "Enter a name." })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = "Access" })).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(role).ToBeFocusedAsync();
        await Expect(role).ToHaveAccessibleDescriptionAsync("Choose a role.");
        Assert.EndsWith($"/{mode.Segment()}/{Path}", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
        // The field is in view with its label, not only the control.
        Assert.True(await page.Locator("label[for=invite-role]").EvaluateAsync<bool>(
            "label => { const box = label.getBoundingClientRect(); return box.top >= 0 && box.bottom <= innerHeight; }"));

        await summary.GetByRole(AriaRole.Link, new() { Name = "Enter a name." }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = "Person" })).ToHaveAttributeAsync("aria-selected", "true");
        ILocator name = page.Locator("#invite-name");
        await Expect(name).ToBeFocusedAsync();
        await Expect(name).ToHaveAccessibleDescriptionAsync("Enter a name.");

        await name.FillAsync("Ada Lovelace");
        await page.Locator("#invite-email").FillAsync("ada@example.com");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Access" }).ClickAsync();
        await role.SelectOptionAsync("editor");
        await page.Locator("#invite-send").ClickAsync();
        await Expect(page.Locator("#invite-result")).ToHaveTextAsync("Invited Ada Lovelace as Editor.");
        await Expect(summary).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptThePostedPageFocusesTheSummaryAndItsLinksArePlain(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}").AbsoluteUri))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));

        await page.Locator("#invite-send").ClickAsync();
        ILocator summary = page.Locator("#invite-problems");
        await Expect(summary).ToBeFocusedAsync();
        await Expect(summary).ToHaveAttributeAsync("autofocus", "");
        await AssertSummaryAsync(page, mode);

        // With no script every panel of the tabs is in the page, and the browser follows the link to the control.
        await summary.GetByRole(AriaRole.Link, new() { Name = "Choose a role." }).ClickAsync();
        ILocator role = page.Locator("#invite-role");
        await Expect(role).ToBeFocusedAsync();
        await Expect(role).ToHaveAccessibleDescriptionAsync("Choose a role.");
        Assert.Equal("#invite-role", new Uri(page.Url).Fragment);
        Assert.EndsWith($"/{mode.Segment()}/{Path}", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
    }

    // Interactive, where Blazor's router takes the link and would only scroll: a static page with no Blazor handler
    // lets the browser follow it, and Chromium opens a details by itself there.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ALinkOpensAClosedDisclosureThatHoldsItsControl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await page.Locator("#invite-send").ClickAsync();
        await Expect(page.Locator("#invite-problems")).ToBeFocusedAsync();
        // A closed details of the host's around the field of the name, with nothing that renders it again.
        await page.EvaluateAsync("""
            () => {
              const field = document.getElementById('invite-name').closest('.fl-field');
              const details = document.createElement('details');
              details.id = 'invite-more';
              details.innerHTML = '<summary>More</summary>';
              field.replaceWith(details);
              details.append(field);
            }
            """);
        ILocator name = page.Locator("#invite-name");
        await Expect(name).ToBeHiddenAsync();

        await page.Locator("#invite-problems").GetByRole(AriaRole.Link, new() { Name = "Enter a name." }).ClickAsync();
        await Expect(page.Locator("#invite-more")).ToHaveAttributeAsync("open", "");
        await Expect(name).ToBeFocusedAsync();
    }

    // The summary is drawn only after a refusal, so the page is checked after one, in each look and at 320 pixels.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ARefusedPageHasNoAxeViolationsAndReflows(RenderMode mode)
    {
        foreach ((string _, GalleryOptions look) in Accessibility.Looks(mode, Path))
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, look);
            await sample.Page.Locator("#invite-send").ClickAsync();
            await Expect(sample.Page.Locator("#invite-problems")).ToBeFocusedAsync();
            await Accessibility.AssertNoViolationsAsync(sample.Page);
        }

        await using GalleryPage narrow = await gallery.OpenAsync(mode, Path, new GalleryOptions { Width = 320, Density = "compact" });
        await narrow.Page.Locator("#invite-send").ClickAsync();
        await Expect(narrow.Page.Locator("#invite-problems")).ToBeFocusedAsync();
        await Wcag.AssertTargetSizesAsync(narrow.Page);
        await Wcag.AssertNoHorizontalScrollAsync(narrow.Page);
    }

    private static async Task AssertSummaryAsync(IPage page, RenderMode mode)
    {
        ILocator summary = page.Locator("#invite-problems");
        await Expect(summary).ToHaveRoleAsync(AriaRole.Group);
        await Expect(summary).ToHaveAccessibleNameAsync(Title);
        await Expect(summary).Not.ToHaveAttributeAsync("aria-live", new System.Text.RegularExpressions.Regex(".*"));
        await Expect(summary.Locator("li")).ToHaveTextAsync([Contact, "Enter a name.", "Choose a role."]);
        ILocator links = summary.GetByRole(AriaRole.Link);
        await Expect(links).ToHaveCountAsync(2);
        string here = $"/{mode.Segment()}/{Path}";
        await Expect(links.Nth(0)).ToHaveAttributeAsync("href", here + "#invite-name");
        await Expect(links.Nth(1)).ToHaveAttributeAsync("href", here + "#invite-role");
        await Expect(page.Locator("#invite-name")).ToHaveAccessibleDescriptionAsync("Enter a name.");
    }
}
