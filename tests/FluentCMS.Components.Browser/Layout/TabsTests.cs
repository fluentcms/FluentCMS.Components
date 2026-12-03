using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class TabsTests(GalleryFixture gallery)
{
    private const string Project = "#tabs-project";
    private const string Bound = "#tabs-bound";

    // The tabs are made by the script; in static mode nothing else waits for it.
    internal static async Task TabsReadyAsync(IPage page) =>
        await Expect(page.Locator($"{Project} > nav[role='tablist']")).ToBeAttachedAsync(new() { Timeout = 15000 });

    private static ILocator Tab(IPage page, string set, string name) =>
        page.Locator(set).GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    // Exactly the named panel is shown in the set, and the named tab is the one selected and in the tab order.
    private static async Task ExpectSelectedAsync(IPage page, string set, string name)
    {
        ILocator tabs = page.Locator(set).GetByRole(AriaRole.Tab);
        await Expect(Tab(page, set, name)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.Locator($"{set} [role='tab'][aria-selected='true']")).ToHaveCountAsync(1);
        await Expect(page.Locator($"{set} [role='tab'][tabindex='0']")).ToHaveCountAsync(1);
        await Expect(Tab(page, set, name)).ToHaveAttributeAsync("tabindex", "0");
        ILocator panel = page.Locator(set).GetByRole(AriaRole.Tabpanel);
        await Expect(panel).ToHaveCountAsync(1);
        await Expect(panel).ToHaveAccessibleNameAsync(name);
        await Expect(panel).ToBeVisibleAsync();
        Assert.True(await tabs.CountAsync() > 1);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptEachTabIsALinkToAPanelInThisDocument(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        // The page has a <base> of the mode and a query: a bare #fragment would resolve to the start page.
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/tabs?theme=dark&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        Assert.EndsWith($"/{mode.Segment()}/", await page.EvaluateAsync<string>("() => document.baseURI"), StringComparison.Ordinal);

        ILocator set = page.Locator(Project);
        // Not a tab list: tab roles that no script operates would promise keys that do nothing.
        await Expect(page.GetByRole(AriaRole.Tab)).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Tablist)).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Tabpanel)).ToHaveCountAsync(0);
        ILocator list = set.GetByRole(AriaRole.Navigation, new() { Name = "Project", Exact = true });
        await Expect(list.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Overview", "Members", "Files", "Settings"]);
        await Expect(list.Locator("a[aria-disabled='true']")).ToHaveTextAsync("Billing");
        await Expect(list.Locator("a[aria-disabled='true']")).Not.ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex(".*"));

        string[] panels = ["Overview", "Members", "Files", "Settings"];
        await Expect(set.Locator("div.fl-tabs__panel")).ToHaveCountAsync(4);
        foreach (ILocator panel in await set.Locator("div.fl-tabs__panel").AllAsync())
        {
            await Expect(panel).ToBeVisibleAsync();
        }

        foreach (string name in panels.Reverse())
        {
            ILocator link = list.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
            string target = (await link.GetAttributeAsync("aria-controls"))!;
            await link.ClickAsync();
            await Expect(page).ToHaveURLAsync($"{address.AbsoluteUri}#{target}");
            await Expect(page.Locator("main h1")).ToHaveTextAsync("Tabs");
            await Expect(page.Locator($"#{target}")).ToBeInViewportAsync();
            await Expect(page.Locator($"#{target}")).ToContainTextAsync(name, new() { IgnoreCase = true });
        }

        // As pages, each tab is a link to a page of the gallery: a new document in the same mode and appearance.
        ILocator pages = page.Locator("#tabs-pages").GetByRole(AriaRole.Navigation, new() { Name = "Layout pages", Exact = true });
        await Expect(pages.Locator("[aria-current='page']")).ToHaveTextAsync("Tabs");
        await Expect(pages.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Tabs", "Card", "Segmented 3", "Table"]);
        await Expect(pages.GetByRole(AriaRole.Link, new() { Name = "Table", Exact = true })).ToHaveAttributeAsync("aria-disabled", "true");
        await pages.GetByRole(AriaRole.Link, new() { Name = "Card", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/card?theme=dark&dir=rtl").AbsoluteUri);
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Card");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
        Assert.EndsWith($"/{mode.Segment()}/", await page.EvaluateAsync<string>("() => document.baseURI"), StringComparison.Ordinal);
    }

    [Theory]
    [ModeData]
    public async Task RovingFocusFollowsTheReadingDirectionAndPassesOverTheDisabledTab(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new GalleryOptions { Direction = direction });
            IPage page = sample.Page;
            await FormsPage.FocusSettledAsync(page, mode);
            await TabsReadyAsync(page);
            KeyboardDriver keys = page.Keys();
            string forward = direction == "rtl" ? "ArrowLeft" : "ArrowRight";
            string backward = direction == "rtl" ? "ArrowRight" : "ArrowLeft";

            await ExpectSelectedAsync(page, Project, "Overview");
            await Expect(Tab(page, Project, "Billing")).ToHaveAttributeAsync("aria-disabled", "true");
            await Expect(Tab(page, Project, "Billing")).Not.ToHaveAttributeAsync("tabindex", new System.Text.RegularExpressions.Regex(".*"));
            await keys.TabToAsync($"{Project} [role='tab']", maxPresses: 80);
            await keys.AssertFocusAsync($"{Project} [role='tab'][aria-selected='true']");
            await keys.AssertFocusNameAsync("Overview");

            async Task StepAsync(string key, string name)
            {
                await keys.PressAsync(key);
                await keys.AssertFocusNameAsync(name);
                await ExpectSelectedAsync(page, Project, name);
            }

            await StepAsync(forward, "Members");
            await StepAsync(forward, "Files");
            await StepAsync(forward, "Settings");
            await StepAsync(forward, "Overview");
            await StepAsync(backward, "Settings");
            await StepAsync(backward, "Files");
            await StepAsync("Home", "Overview");
            await StepAsync("End", "Settings");

            // The panel is the next stop, and the other set kept its own selection throughout.
            await keys.TabAsync();
            await keys.AssertFocusAsync($"{Project} > [role='tabpanel']:not([hidden])");
            await ExpectSelectedAsync(page, Bound, "Summary");

            await keys.ShiftTabAsync();
            await keys.AssertFocusNameAsync("Settings");
        }
    }

    [Theory]
    [ModeData]
    public async Task APointerChoosesATabAndSpaceDoesNotScrollThePage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await TabsReadyAsync(page);
        string before = page.Url;
        await Tab(page, Project, "Files").ClickAsync();
        await ExpectSelectedAsync(page, Project, "Files");
        await Expect(page).ToHaveURLAsync(before);
        await Tab(page, Project, "Billing").ClickAsync(new() { Force = true });
        await ExpectSelectedAsync(page, Project, "Files");

        await Tab(page, Project, "Files").FocusAsync();
        double scrolled = await page.EvaluateAsync<double>("() => scrollY");
        await page.Keyboard.PressAsync(" ");
        await ExpectSelectedAsync(page, Project, "Files");
        Assert.Equal(scrolled, await page.EvaluateAsync<double>("() => scrollY"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EachChangeReachesDotNetOnceAndARefusingHostKeepsItsTab(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await TabsReadyAsync(page);
        ILocator value = page.Locator("#tabs-bound-value");
        ILocator changes = page.Locator("#tabs-bound-changes");
        string[] ids = await page.Locator($"{Bound} [id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id)");

        await Tab(page, Bound, "Traffic").ClickAsync();
        await Expect(value).ToHaveTextAsync("traffic");
        await Expect(changes).ToHaveTextAsync("1");
        await ExpectSelectedAsync(page, Bound, "Traffic");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(value).ToHaveTextAsync("sources");
        await Expect(changes).ToHaveTextAsync("2");
        await ExpectSelectedAsync(page, Bound, "Sources");
        await page.Keyboard.PressAsync("End");
        await Expect(changes).ToHaveTextAsync("2");

        // Refused: the host hears each press, keeps Sources, and Sources is what the page shows.
        await page.Locator("#tabs-bound-refuse").ClickAsync();
        await Expect(page.Locator("#tabs-bound-refuse")).ToHaveAttributeAsync("aria-pressed", "true");
        await Tab(page, Bound, "Summary").ClickAsync();
        await Expect(changes).ToHaveTextAsync("3");
        await Expect(value).ToHaveTextAsync("sources");
        await ExpectSelectedAsync(page, Bound, "Sources");
        await Tab(page, Bound, "Traffic").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(changes).ToHaveTextAsync("4");
        await ExpectSelectedAsync(page, Bound, "Sources");

        // Accepted again, then set from .NET; the ids stay and the other set never moved.
        await page.Locator("#tabs-bound-refuse").ClickAsync();
        await Tab(page, Bound, "Summary").ClickAsync();
        await Expect(value).ToHaveTextAsync("summary");
        await Expect(changes).ToHaveTextAsync("5");
        await page.Locator("#tabs-bound-sources").ClickAsync();
        await ExpectSelectedAsync(page, Bound, "Sources");
        await Expect(changes).ToHaveTextAsync("5");
        Assert.Equal(ids, await page.Locator($"{Bound} [id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id)"));
        await ExpectSelectedAsync(page, Project, "Overview");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task PressesFasterThanTheAnswersNeverDrawAnOlderTabBack(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        await TabsReadyAsync(page);
        await Tab(page, Bound, "Summary").FocusAsync();
        // Three presses in one task: all three go out before .NET can answer the first. Every selection
        // the page shows from then on is recorded.
        string[] shown = await page.EvaluateAsync<string[]>("""
            async () => {
              const shown = [];
              const set = document.querySelector('#tabs-bound');
              const record = () => {
                const tab = set.querySelector('[role="tab"][aria-selected="true"]')?.textContent;
                if (tab && tab !== shown.at(-1)) shown.push(tab);
              };
              const observer = new MutationObserver(record);
              observer.observe(set, { subtree: true, attributes: true });
              for (let i = 0; i < 3; i++) {
                document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }));
                record();
              }
              // Wait, for a bounded time, until .NET has heard all three and answered all three.
              const changes = document.querySelector('#tabs-bound-changes');
              const settled = () => changes.textContent === '3' && set.getAttribute('data-fl-tabs') === '3';
              const deadline = performance.now() + 10000;
              while (!settled()) {
                if (performance.now() > deadline) {
                  observer.disconnect();
                  throw new Error(`After 10 s .NET heard ${changes.textContent} changes and answered ${set.getAttribute('data-fl-tabs')} of 3 presses; the page showed ${shown.join(', ')}.`);
                }
                await new Promise(resolve => setTimeout(resolve, 20));
              }
              record();
              observer.disconnect();
              return shown;
            }
            """);
        Assert.Equal(["Traffic", "Sources", "Summary"], shown);
        await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("summary");
        await ExpectSelectedAsync(page, Bound, "Summary");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.Locator("#tabs-bound-changes")).ToHaveTextAsync("4");
        await ExpectSelectedAsync(page, Bound, "Traffic");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticModeTheScriptSelectsAndNothingIsSent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await TabsReadyAsync(page);
        await Tab(page, Bound, "Sources").ClickAsync();
        await ExpectSelectedAsync(page, Bound, "Sources");
        await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("summary");
        await Expect(page.Locator("#tabs-bound-changes")).ToHaveTextAsync("0");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EnhancedNavigationToTheSamePageMakesTheTabsAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await TabsReadyAsync(page);
        await page.EvaluateAsync("() => window.sameDocument = true");
        await Tab(page, Project, "Members").ClickAsync();
        await ExpectSelectedAsync(page, Project, "Members");

        // The theme switch of the header is a link; Blazor merges the new page into this document.
        await page.GetByRole(AriaRole.Group, new() { Name = "Theme", Exact = true }).GetByRole(AriaRole.Link, new() { Name = "Dark", Exact = true }).ClickAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
        Assert.True(await page.EvaluateAsync<bool>("() => window.sameDocument === true"));
        await TabsReadyAsync(page);
        await ExpectSelectedAsync(page, Project, "Overview");
        await Tab(page, Project, "Files").ClickAsync();
        await ExpectSelectedAsync(page, Project, "Files");
    }

    [Theory]
    [ModeData]
    public async Task PagesAreLinksWithTheCurrentPageAndNoTabRoles(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        IPage page = sample.Page;
        await TabsReadyAsync(page);
        ILocator pages = page.Locator("#tabs-pages");
        await Expect(pages.GetByRole(AriaRole.Tab)).ToHaveCountAsync(0);
        await Expect(pages.GetByRole(AriaRole.Tablist)).ToHaveCountAsync(0);
        ILocator nav = pages.GetByRole(AriaRole.Navigation, new() { Name = "Layout pages", Exact = true });
        await Expect(nav.GetByRole(AriaRole.Link)).ToHaveCountAsync(4);
        await Expect(nav.GetByRole(AriaRole.Link, new() { Name = "Tabs", Exact = true })).ToHaveAttributeAsync("aria-current", "page");
        await Expect(nav.GetByRole(AriaRole.Link, new() { Name = "Table", Exact = true })).ToHaveAttributeAsync("aria-disabled", "true");
        // A panel tab, by contrast, is a tab and not a link once the script has run.
        await Expect(page.Locator(Project).GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await Expect(page.Locator(Project).GetByRole(AriaRole.Tab)).ToHaveCountAsync(5);
    }

    // The dot comes first in the reading direction, and what it means ends the name after a comma, with no space
    // before it. A dot that came after the text, or a name such as "Access , 2 problems", fails here.
    [Theory]
    [ModeData(Page = "tabs", Check = PageCheck.Look)]
    public async Task TheDotLeadsTheTabAndWhatItMeansEndsTheName(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new GalleryOptions { Direction = direction });
            IPage page = sample.Page;
            await TabsReadyAsync(page);
            ILocator dots = page.Locator("#tabs-dots");
            await Expect(Tab(page, "#tabs-dots", "Access, 2 problems")).ToBeVisibleAsync();
            await Expect(Tab(page, "#tabs-dots", "Notifications, changes not saved")).ToBeVisibleAsync();
            await Expect(Tab(page, "#tabs-dots", "General")).ToBeVisibleAsync();

            foreach (ILocator tab in await dots.Locator(".fl-tabs__tab:has(> .fl-tabs__dot)").AllAsync())
            {
                double[] edges = await tab.EvaluateAsync<double[]>("""
                    tab => {
                      const range = document.createRange();
                      range.selectNodeContents([...tab.childNodes].find(node => node.nodeType === Node.TEXT_NODE && node.textContent.trim()));
                      const text = range.getBoundingClientRect();
                      const dot = tab.querySelector('.fl-tabs__dot').getBoundingClientRect();
                      return [dot.left, dot.right, text.left, text.right, dot.top + dot.height / 2, text.top + text.height / 2];
                    }
                    """);
                Assert.True(direction == "rtl" ? edges[0] >= edges[3] : edges[1] <= edges[2], $"The dot of a tab does not come before its text in {direction}.");
                Assert.True(Math.Abs(edges[4] - edges[5]) <= 1.5, "The dot is not centred on the text of its tab.");
            }
        }
    }
}
