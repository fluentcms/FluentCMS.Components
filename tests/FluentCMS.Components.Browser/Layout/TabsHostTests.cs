using FluentCMS.Components.Browser.Forms;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

// The host owns the tabs: it decides, perhaps later, which tab is selected, and which tabs there are, in
// what order, as panels or pages, under which id.
public sealed class TabsHostTests(GalleryFixture gallery)
{
    private const string Bound = "#tabs-bound";

    private static ILocator Tab(IPage page, string set, string name) =>
        page.Locator(set).GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private static async Task<IPage> OpenAsync(GalleryFixture gallery, RenderMode mode, List<GalleryPage> open)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, "tabs");
        open.Add(sample);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        await TabsTests.TabsReadyAsync(sample.Page);
        return sample.Page;
    }

    // The tab, its panel, the one stop of the list and, when focus is in the list, the focused tab agree.
    private static async Task ExpectSettledAsync(IPage page, string set, string name, bool focusInList)
    {
        // Only this set's own tabs: a set may hold another in one of its panels.
        await Expect(page.Locator($"{set} > nav > [role='tab'][aria-selected='true']")).ToHaveTextAsync(name);
        await Expect(page.Locator($"{set} > nav > [role='tab'][tabindex='0']")).ToHaveTextAsync(name);
        await Expect(page.Locator($"{set} > [role='tabpanel']:not([hidden])")).ToHaveAccessibleNameAsync(name);
        if (focusInList)
        {
            await Expect(Tab(page, set, name)).ToBeFocusedAsync();
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHeldDecisionNeverLosesTheLastChoice(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            await page.Locator("#tabs-bound-hold").ClickAsync();
            await Expect(page.Locator("#tabs-bound-hold")).ToHaveAttributeAsync("aria-pressed", "true");

            // Summary is selected. Choose Traffic, then Summary again while the host still weighs Traffic.
            await Tab(page, Bound, "Traffic").ClickAsync();
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("1");
            await ExpectSettledAsync(page, Bound, "Traffic", focusInList: false);
            await Tab(page, Bound, "Summary").ClickAsync();
            await Expect(page.Locator("#tabs-bound-requests")).ToHaveTextAsync("traffic, summary");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("2");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: false);

            // The host accepts Traffic; the user's later Summary still stands, and then is accepted too. The
            // decisions are made from the keyboard, so that focus is on the button in every engine.
            await page.Locator("#tabs-bound-decide").FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("traffic");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("1");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: false);
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("summary");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("0");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: false);
            // The decision came while focus was on the button, outside the list, and did not pull it in.
            await Expect(page.Locator("#tabs-bound-decide")).ToBeFocusedAsync();
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ARefusedKeyMoveBringsFocusBackOnlyWhileItIsInTheList(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            await page.Locator("#tabs-bound-refuse").ClickAsync();
            await Tab(page, Bound, "Summary").FocusAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Expect(page.Locator("#tabs-bound-changes")).ToHaveTextAsync("1");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: true);
            await page.Keyboard.PressAsync("Tab");
            await Expect(page.Locator($"{Bound} > [role='tabpanel']:not([hidden])")).ToBeFocusedAsync();
            await Expect(page.Locator($"{Bound} > [role='tabpanel']:not([hidden])")).ToHaveAccessibleNameAsync("Summary");

            // A refusal that comes after focus left the list does not take it back.
            await page.Locator("#tabs-bound-hold").ClickAsync();
            await Tab(page, Bound, "Summary").FocusAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("1");
            await page.Locator("#tabs-bound-decide").FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("0");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: false);
            // The decision came while focus was on the button, outside the list, and did not pull it in.
            await Expect(page.Locator("#tabs-bound-decide")).ToBeFocusedAsync();
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TabsAndPanelsFollowTheHostOrderAndKeepTheirIds(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            ILocator set = page.Locator("#tabs-changing");
            async Task<string[]> PanelsAsync() => [.. await set.Locator(".fl-tabs__panel").AllTextContentsAsync()];
            await Expect(set.Locator(".fl-tabs__tab")).ToHaveTextAsync(["Card", "Segmented"]);
            string[] ids = await set.Locator("[id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id).sort()");
            await set.EvaluateAsync("set => { window.keptPanels = [...set.querySelectorAll('.fl-tabs__panel')]; }");

            await page.Locator("#tabs-changing-add").ClickAsync();
            await Expect(set.Locator(".fl-tabs__tab")).ToHaveTextAsync(["Badge", "Card", "Segmented"]);
            Assert.Equal(["The badge chart", "The card chart", "The segmented chart"], await PanelsAsync());
            Assert.True(await page.EvaluateAsync<bool>("() => window.keptPanels.every(panel => panel.isConnected)"));
            string[] now = await set.Locator("[id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id).sort()");
            Assert.All(ids, id => Assert.Contains(id, now));
            await ExpectSettledAsync(page, "#tabs-changing", "Card", focusInList: false);
            await Tab(page, "#tabs-changing", "Card").FocusAsync();
            await page.Keyboard.PressAsync("Home");
            await ExpectSettledAsync(page, "#tabs-changing", "Badge", focusInList: true);
            await page.Keyboard.PressAsync("End");
            await ExpectSettledAsync(page, "#tabs-changing", "Segmented", focusInList: true);

            await page.Locator("#tabs-changing-reverse").ClickAsync();
            await Expect(set.Locator(".fl-tabs__tab")).ToHaveTextAsync(["Segmented", "Card", "Badge"]);
            Assert.Equal(["The segmented chart", "The card chart", "The badge chart"], await PanelsAsync());
            Assert.True(await page.EvaluateAsync<bool>("() => window.keptPanels.every(panel => panel.isConnected)"));
            await ExpectSettledAsync(page, "#tabs-changing", "Segmented", focusInList: false);
            await Tab(page, "#tabs-changing", "Segmented").FocusAsync();
            await page.Keyboard.PressAsync("End");
            await ExpectSettledAsync(page, "#tabs-changing", "Badge", focusInList: true);
            Assert.Equal(now, await set.Locator("[id]").EvaluateAllAsync<string[]>("els => els.map(el => el.id).sort()"));
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OneSetBecomesPagesAndPanelsAgainAndFollowsANewId(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            ILocator set = page.Locator("#tabs-changing");
            await page.Locator("#tabs-changing-pages").ClickAsync();
            ILocator nav = set.GetByRole(AriaRole.Navigation, new() { Name = "Charts", Exact = true });
            await Expect(nav.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Card", "Segmented"]);
            await Expect(set.GetByRole(AriaRole.Tab)).ToHaveCountAsync(0);
            await Expect(set.GetByRole(AriaRole.Tablist)).ToHaveCountAsync(0);
            await Expect(set.Locator("[tabindex], [hidden], [aria-selected], .fl-tabs__panel")).ToHaveCountAsync(0);
            await Expect(nav.GetByRole(AriaRole.Link, new() { Name = "Card", Exact = true })).ToHaveAttributeAsync("aria-current", "page");
            Assert.EndsWith($"/{mode.Segment()}/segmented", new Uri(await nav.GetByRole(AriaRole.Link, new() { Name = "Segmented", Exact = true }).EvaluateAsync<string>("a => a.href")).AbsolutePath, StringComparison.Ordinal);
            // Both links are ordinary Tab stops; the Windows WebKit build leaves links out of the Tab order.
            if (RunSettings.Browser != "webkit")
            {
                await nav.GetByRole(AriaRole.Link, new() { Name = "Card", Exact = true }).FocusAsync();
                await page.Keyboard.PressAsync("Tab");
                await Expect(nav.GetByRole(AriaRole.Link, new() { Name = "Segmented", Exact = true })).ToBeFocusedAsync();
            }

            await page.Locator("#tabs-changing-pages").ClickAsync();
            await Expect(set.GetByRole(AriaRole.Tab)).ToHaveCountAsync(2);
            await ExpectSettledAsync(page, "#tabs-changing", "Card", focusInList: false);

            await page.Locator("#tabs-changing-id").ClickAsync();
            ILocator renamed = page.Locator("#tabs-changed");
            await Expect(renamed).ToHaveCountAsync(1);
            await Expect(page.Locator("#tabs-changing")).ToHaveCountAsync(0);
            string[] relations = await renamed.EvaluateAsync<string[]>("""
                set => [...set.querySelectorAll('[role="tab"]')].flatMap(tab => {
                  const panel = document.getElementById(tab.getAttribute('aria-controls'));
                  return [tab.id.startsWith('tabs-changed__') && panel?.parentElement === set && panel.getAttribute('aria-labelledby') === tab.id ? 'ok' : tab.outerHTML];
                })
                """);
            Assert.Equal(["ok", "ok"], relations);
            await ExpectSettledAsync(page, "#tabs-changed", "Card", focusInList: false);
            await Tab(page, "#tabs-changed", "Segmented").ClickAsync();
            await ExpectSettledAsync(page, "#tabs-changed", "Segmented", focusInList: false);
            await ExpectSettledAsync(page, "#tabs-project", "Overview", focusInList: false);
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task APressOnTheShownTabIsNotAChange(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            await page.Locator("#tabs-bound-hold").ClickAsync();
            await Expect(page.Locator("#tabs-bound-hold")).ToHaveAttributeAsync("aria-pressed", "true");
            ILocator traffic = Tab(page, Bound, "Traffic");
            await traffic.ClickAsync();
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("1");
            await ExpectSettledAsync(page, Bound, "Traffic", focusInList: false);

            // Traffic is what the page shows: pressing it again, by pointer, Enter or Space, changes nothing.
            await traffic.ClickAsync();
            await traffic.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.PressAsync(" ");
            // A change the host does hear, after them, shows that they had their turn and were not sent.
            await Tab(page, Bound, "Sources").ClickAsync();
            await Expect(page.Locator("#tabs-bound-requests")).ToHaveTextAsync("traffic, sources");
            await Expect(page.Locator("#tabs-bound-changes")).ToHaveTextAsync("2");

            await page.Locator("#tabs-bound-decide").FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("1");
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.Locator("#tabs-bound-waiting")).ToHaveTextAsync("0");
            await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("sources");
            await ExpectSettledAsync(page, Bound, "Sources", focusInList: false);
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EveryChangeThePageShowedReachesARefusingHost(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            await page.Locator("#tabs-bound-refuse").ClickAsync();
            await Expect(page.Locator("#tabs-bound-refuse")).ToHaveAttributeAsync("aria-pressed", "true");
            // Two presses in one task: the page shows Traffic, then Summary again, before .NET answers either.
            string[] shown = await page.Locator(Bound).EvaluateAsync<string[]>("""
                set => ['Traffic', 'Summary'].map(name => {
                  [...set.querySelectorAll('[role="tab"]')].find(tab => tab.textContent === name).click();
                  return set.querySelector('[role="tab"][aria-selected="true"]').textContent;
                })
                """);
            Assert.Equal(["Traffic", "Summary"], shown);
            await Expect(page.Locator("#tabs-bound-requests")).ToHaveTextAsync("traffic, summary");
            await Expect(page.Locator("#tabs-bound-changes")).ToHaveTextAsync("2");
            await Expect(page.Locator(Bound)).ToHaveAttributeAsync("data-fl-tabs", "2");
            await Expect(page.Locator("#tabs-bound-value")).ToHaveTextAsync("summary");
            await ExpectSettledAsync(page, Bound, "Summary", focusInList: false);
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TabsInAPanelBecomePagesWithoutTouchingTheOuterTabs(RenderMode mode)
    {
        List<GalleryPage> open = [];
        try
        {
            IPage page = await OpenAsync(gallery, mode, open);
            ILocator inner = page.Locator("#tabs-inner");
            await Expect(inner.GetByRole(AriaRole.Tab)).ToHaveCountAsync(2);
            await ExpectSettledAsync(page, "#tabs-outer", "Data", focusInList: false);

            await page.Locator("#tabs-inner-pages").ClickAsync();
            ILocator links = inner.GetByRole(AriaRole.Navigation, new() { Name = "Period", Exact = true }).GetByRole(AriaRole.Link);
            await Expect(links).ToHaveTextAsync(["Daily", "Weekly"]);
            await Expect(inner.Locator("[role], [tabindex], [aria-selected], [hidden]")).ToHaveCountAsync(0);
            await Expect(links.First).ToHaveAttributeAsync("aria-current", "page");
            await Expect(page.Locator("#tabs-outer").GetByRole(AriaRole.Tab)).ToHaveCountAsync(2);
            await ExpectSettledAsync(page, "#tabs-outer", "Data", focusInList: false);
            await Expect(page.Locator("#tabs-outer > [role='tabpanel']")).ToHaveCountAsync(2);

            await page.Locator("#tabs-inner-pages").ClickAsync();
            await Expect(inner.GetByRole(AriaRole.Tab)).ToHaveCountAsync(2);
            await ExpectSettledAsync(page, "#tabs-inner", "Daily", focusInList: false);
            await Tab(page, "#tabs-outer", "Notes").ClickAsync();
            await ExpectSettledAsync(page, "#tabs-outer", "Notes", focusInList: false);
        }
        finally
        {
            foreach (GalleryPage sample in open)
            {
                await sample.DisposeAsync();
            }
        }
    }
}