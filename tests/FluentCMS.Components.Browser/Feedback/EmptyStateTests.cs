using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class EmptyStateTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task ThePageFormHasAHeadingOfTheLevelThePageAsksForAndNamedActions(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        ILocator empty = page.Locator("#empty-page");

        await Expect(empty.GetByRole(AriaRole.Heading, new() { Name = "No projects yet", Level = 3 })).ToHaveCountAsync(1);
        await Expect(empty.GetByRole(AriaRole.Link, new() { Name = "New project" })).ToHaveCountAsync(1);
        await Expect(empty.GetByRole(AriaRole.Link, new() { Name = "Learn about projects" })).ToHaveCountAsync(1);
        await Expect(empty).Not.ToHaveAttributeAsync("role", "status");
        Assert.Equal(0, await empty.Locator("svg:not([aria-hidden=true])").CountAsync());
        Assert.Equal(0, await page.Locator("#empty-members :is(h1, h2, h3, h4, h5, h6)").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task InsideATableItFillsOneCellThatSpansTheColumnsAndAddsNoHeading(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        ILocator table = page.GetByRole(AriaRole.Table, new() { Name = "Project members", Exact = true });

        await Expect(table).ToHaveCountAsync(1);
        await Expect(table.GetByRole(AriaRole.Columnheader)).ToHaveCountAsync(1);
        await Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(2);
        ILocator cell = table.Locator("tbody td");
        await Expect(cell).ToHaveCountAsync(1);
        await Expect(cell).ToHaveAttributeAsync("colspan", "1");
        await Expect(cell.Locator(".fl-empty-state--s")).ToHaveCountAsync(1);
        await Expect(cell.Locator("p.fl-empty-state__title")).ToHaveTextAsync("No members");
        Assert.Equal(0, await cell.Locator("h1, h2, h3, h4, h5, h6, table, [role=heading]").CountAsync());
        Assert.Equal(1, await table.Locator("tbody tr").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task ASearchThatMatchesNothingReplacesTheListAndClearingItBringsTheListBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state", new GalleryOptions { Theme = "dark", Direction = "rtl" });
        IPage page = sample.Page;
        await Expect(page.Locator("#empty-found li")).ToHaveCountAsync(4);
        await Expect(page.Locator("#empty-results")).ToHaveCountAsync(0);

        await page.Locator("#empty-search-term").FillAsync("zz");
        await page.Keyboard.PressAsync("Enter");
        // The search is a GET form, so a new document loads. WaitForURLAsync after the press could miss a navigation
        // the client heard between its URL check and its wait; the link below needs the new document interactive.
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(@"[?&]q=zz"));
        await GalleryFixture.WaitUntilReadyAsync(page, mode);
        var query = HttpUtility.ParseQueryString(new Uri(page.Url).Query);
        Assert.Equal("dark", query["theme"]);
        Assert.Equal("rtl", query["dir"]);

        ILocator empty = page.Locator("#empty-results");
        await Expect(empty).ToBeVisibleAsync();
        await Expect(empty).ToContainTextAsync("zz");
        await Expect(empty).ToHaveAttributeAsync("role", "status");
        await Expect(page.Locator("#empty-found")).ToHaveCountAsync(0);
        await Expect(page.Locator("#empty-search-term")).ToHaveValueAsync("zz");

        await empty.GetByRole(AriaRole.Link, new() { Name = "Clear search" }).ClickAsync();
        await Expect(page.Locator("#empty-found li")).ToHaveCountAsync(4);
        await Expect(page.Locator("#empty-results")).ToHaveCountAsync(0);

        await page.Locator("#empty-search-term").FillAsync("ada");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("#empty-found li")).ToHaveCountAsync(1);
        await Expect(page.Locator("#empty-results")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData]
    public async Task TheHostMovesFromEmptyToPopulatedAndBackWhereTheModeIsInteractive(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        // The status region is in the page first; the empty state is content inside it and has no role of its own here.
        await Expect(page.Locator("#empty-host-region")).ToHaveAttributeAsync("role", "status");
        await Expect(page.Locator("#empty-host-region > #empty-host")).ToBeVisibleAsync();
        await Expect(page.Locator("#empty-host")).Not.ToHaveAttributeAsync("role", "status");

        if (!mode.IsInteractive())
        {
            await Expect(page.Locator("#empty-add")).ToBeDisabledAsync();
            await Expect(page.Locator("#empty-clear")).ToBeDisabledAsync();
            return;
        }

        await Expect(page.Locator("#empty-clear")).ToBeDisabledAsync();
        await page.EvaluateAsync("() => { document.querySelector('#empty-host-region').flMark = 7; }");
        await page.Locator("#empty-add").ClickAsync();
        await Expect(page.Locator("#empty-host")).ToHaveCountAsync(0);
        await Expect(page.Locator("#empty-host-list li")).ToHaveCountAsync(1);
        await page.Locator("#empty-add").ClickAsync();
        await Expect(page.Locator("#empty-host-list li")).ToHaveCountAsync(2);

        await page.Locator("#empty-clear").ClickAsync();
        await Expect(page.Locator("#empty-host-list")).ToHaveCountAsync(0);
        // The empty state comes back inside the same region element, which the page had all along.
        await Expect(page.Locator("#empty-host-region > #empty-host")).ToBeVisibleAsync();
        Assert.Equal(7, await page.EvaluateAsync<int>("() => document.querySelector('#empty-host-region').flMark"));
        await Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Add the first member." })).ToHaveCountAsync(1);
        Assert.Equal(0, await page.Locator("#empty-host-region [role], #empty-host-region [aria-live]").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task ActionsOfAnEmptyStateAreReachedByTheKeyboardInOrder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        await keys.TabToAsync("#empty-page a", maxPresses: 120);
        await keys.AssertFocusNameAsync("New project");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Learn about projects");
        Assert.Equal(0, await page.Locator("#empty-page :is(h3, p, span, svg)[tabindex]").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task APageThatIsOnlyAStateHasTheTitleAsItsOneH1(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Only);
        IPage page = sample.Page;

        await Expect(page).ToHaveTitleAsync("Page not found · FluentCMS Components");
        await Expect(page.Locator("h1")).ToHaveCountAsync(1);
        await Expect(page.Locator("main > #state-not-found > h1.fl-empty-state__title")).ToHaveTextAsync("Page not found");
        await Expect(page.GetByRole(AriaRole.Heading)).ToHaveCountAsync(1);
        await Expect(page.Locator("h1")).ToHaveAttributeAsync("id", "state-not-found-title");
        await Expect(page.Locator("main")).ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Link, new() { Name = "Back to the empty state" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Empty state", Level = 1 })).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData]
    public async Task TheSectionLinksToThePageThatIsOnlyAState(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;

        await page.Locator("#empty-only-link").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found", Level = 1 })).ToBeVisibleAsync();
        await Expect(page).ToHaveTitleAsync("Page not found · FluentCMS Components");
    }

    [Theory]
    [ModeData]
    public async Task TheTitleOfLevelOneTakesFocusFromAScriptAndIsNoTabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Only);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        await keys.StartAtTopAsync();
        ILocator title = page.Locator("h1");
        await Expect(title).ToHaveCSSAsync("outline-style", "none");
        await title.EvaluateAsync("title => title.focus()");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.querySelector('h1')"));
        // Focus that a script moves after a key shows its ring, as after the move of a host's router.
        await Expect(title).ToHaveCSSAsync("outline-style", "solid");
        await Expect(title).ToHaveCSSAsync("outline-width", "2px");

        await keys.StartAtTopAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Back to the empty state");
        await keys.ShiftTabAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => document.activeElement === document.querySelector('h1')"));
    }

    [Theory]
    [ModeData]
    public Task APageThatIsOnlyAStatePassesAxe(RenderMode mode) =>
        Accessibility.AssertNoViolationsAsync(gallery, mode, Only);

    [Theory]
    [ModeData]
    public async Task APageThatIsOnlyAStateReflowsAtThreeHundredTwentyPixels(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Only, new GalleryOptions { Direction = direction, Density = "compact", Width = 320, Height = 640 });
            await Wcag.AssertNoHorizontalScrollAsync(sample.Page);
            await Wcag.AssertTargetSizesAsync(sample.Page);
        }
    }

    [Theory]
    [ModeData]
    public async Task AWaitingStateSpinsInTheFrameOfTheIconAtItsSize(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        ILocator waiting = page.Locator("#empty-waiting");

        await Expect(waiting).ToHaveAttributeAsync("role", "status");
        await Expect(waiting.GetByRole(AriaRole.Heading, new() { Name = "Signing you in", Level = 3 })).ToHaveCountAsync(1);
        await Expect(waiting.Locator(".fl-empty-state__icon > svg.fl-icon--spin[aria-hidden=true]")).ToHaveCountAsync(1);
        await Expect(page.Locator("#empty-export .fl-empty-state__icon > svg.fl-icon--spin[aria-hidden=true]")).ToHaveCountAsync(1);
        Assert.Equal(0, await page.Locator("#empty-waiting [aria-busy], #empty-export [aria-busy], #empty-export[role]").CountAsync());
        Assert.Equal("fl-icon-spin", await waiting.Locator("svg").EvaluateAsync<string>("svg => getComputedStyle(svg).animationName"));

        Assert.Equal(await IconBoxAsync(page, "#empty-page"), await IconBoxAsync(page, "#empty-waiting"));
        Assert.Equal(await IconBoxAsync(page, "#empty-members"), await IconBoxAsync(page, "#empty-export"));
    }

    [Theory]
    [ModeData]
    public async Task TheSpinnerOfAWaitingStateStandsStillUnderReducedMotion(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;

        await Wcag.AssertNoMotionAsync(page);
        foreach (string state in new[] { "#empty-waiting", "#empty-export" })
        {
            Assert.Equal("none", await page.Locator($"{state} svg.fl-icon--spin").EvaluateAsync<string>("svg => getComputedStyle(svg).animationName"));
        }
    }

    [Theory]
    [ModeData]
    public async Task WhenTheWaitEndsTheIconTakesThePlaceOfTheSpinnerAndNothingMoves(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "empty-state");
        IPage page = sample.Page;
        ILocator toggle = page.Locator("#empty-waiting-toggle");

        if (!mode.IsInteractive())
        {
            await Expect(toggle).ToBeDisabledAsync();
            return;
        }

        double[] before = await PlacesAsync(page);
        await toggle.ClickAsync();
        await Expect(page.Locator("#empty-waiting .fl-empty-state__title")).ToHaveTextAsync("You are signed in");
        await Expect(page.Locator("#empty-waiting .fl-icon--spin")).ToHaveCountAsync(0);
        await Expect(page.Locator("#empty-waiting .fl-empty-state__icon > svg")).ToHaveCountAsync(1);
        await Expect(page.Locator("#empty-waiting")).ToHaveAttributeAsync("role", "status");
        await Expect(toggle).ToBeFocusedAsync();
        AssertSamePlaces(before, await PlacesAsync(page));

        await toggle.ClickAsync();
        await Expect(page.Locator("#empty-waiting .fl-empty-state__icon > svg.fl-icon--spin")).ToHaveCountAsync(1);
        await Expect(toggle).ToBeFocusedAsync();
        AssertSamePlaces(before, await PlacesAsync(page));
    }

    // The laid-out size, since the bounding box of a turning spinner is the box of its rotation.
    private static Task<string> IconBoxAsync(IPage page, string state) =>
        page.Locator($"{state} .fl-empty-state__icon > svg").EvaluateAsync<string>("svg => { const style = getComputedStyle(svg); return `${style.width}x${style.height}`; }");

    // In the page's coordinates, since the click scrolls. The title's words change, so only its top is compared.
    private static Task<double[]> PlacesAsync(IPage page) =>
        page.Locator("#empty-waiting").EvaluateAsync<double[]>("""
            state => {
                const frame = state.querySelector('.fl-empty-state__icon').getBoundingClientRect();
                const title = state.querySelector('.fl-empty-state__title').getBoundingClientRect();
                return [frame.x + scrollX, frame.y + scrollY, frame.width, frame.height, title.y + scrollY];
            }
            """);

    // Once the click has scrolled the page, Firefox gives the same place a few hundred-thousandths of a pixel apart. A
    // hundredth is less than one unit of layout in any engine, so a part that moved at all still fails.
    private static void AssertSamePlaces(double[] before, double[] after)
    {
        string[] names = ["icon left", "icon top", "icon width", "icon height", "title top"];
        Assert.Equal(names.Length, after.Length);
        for (int i = 0; i < names.Length; i++)
        {
            Assert.True(Math.Abs(before[i] - after[i]) < 0.01, $"The {names[i]} moved from {before[i]} to {after[i]}.");
        }
    }

    private const string Only = "empty-state/only";
}
