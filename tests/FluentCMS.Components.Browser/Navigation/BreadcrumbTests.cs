using System.Collections.Concurrent;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Navigation;

public sealed class BreadcrumbTests(GalleryFixture gallery)
{
    private const string Long = "#breadcrumb-long";

    private static readonly string[] EnhancedStates = ["collapsed", "expanded"];
    private static readonly string[] LongNames = ["Northwind", "Files", "Marketing", "Campaigns", "Spring launch"];

    private static async Task<string[]> LinkNamesAsync(IPage page, string nav) =>
        await page.Locator($"{nav} a.fl-breadcrumb__link").EvaluateAllAsync<string[]>(
            "links => links.filter(l => l.getClientRects().length > 0).map(l => l.getAttribute('aria-label') ?? l.textContent)");

    private static Task WaitCollapsedAsync(IPage page, string nav = Long) =>
        Expect(page.Locator($"{nav}[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);

    [Theory]
    [ModeData]
    public async Task EveryLevelIsANamedLinkInOrderAndOnlyTheCurrentPageIsMarked(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=native]")).ToBeVisibleAsync();

        ILocator trail = page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb", Exact = true });
        await Expect(trail).ToHaveCountAsync(1);
        await Expect(trail.GetByRole(AriaRole.Link)).ToHaveCountAsync(2);
        Assert.Equal(["Northwind", "Projects"], await trail.GetByRole(AriaRole.Link).AllInnerTextsAsync());
        await Expect(trail.Locator("[aria-current]")).ToHaveCountAsync(1);
        await Expect(trail.Locator("span[aria-current=page]")).ToHaveTextAsync("Quarterly report");
        Assert.Equal(0, await trail.Locator(".fl-breadcrumb__separator:not([aria-hidden=true])").CountAsync());
        await Expect(trail.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(3);

        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Home", Exact = true })).ToHaveCountAsync(1);
        ILocator one = page.Locator("#breadcrumb-one");
        await Expect(one.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await Expect(one.Locator("[aria-current=page]")).ToHaveTextAsync("Dashboard");
    }

    [Theory]
    [ModeData]
    public async Task LevelsThatReadTheSameKeepTheirDestinationsAndOrder(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;

        ILocator same = page.Locator("#breadcrumb-duplicates a.fl-breadcrumb__link");
        await Expect(same).ToHaveCountAsync(3);
        string[] hrefs = await same.EvaluateAllAsync<string[]>("links => links.map(l => l.getAttribute('href'))");
        Assert.Equal(["Northwind", "Settings", "Settings"], await same.AllInnerTextsAsync());
        Assert.Equal(3, hrefs.Distinct().Count());
        Assert.EndsWith("#duplicates", hrefs[0]);
        Assert.EndsWith("#trail", hrefs[1]);
        Assert.EndsWith("#one-level", hrefs[2]);
        await Expect(page.Locator("#breadcrumb-duplicates [aria-current=page]")).ToHaveTextAsync("Settings");
    }

    [Theory]
    [ModeData]
    public async Task ALongTrailIsShortenedAndTheButtonStaysOutOfTheLinkCount(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);

        Assert.Equal(["Northwind", "Spring launch"], await LinkNamesAsync(page, Long));
        ILocator button = page.Locator($"{Long} button.fl-breadcrumb__more");
        await Expect(button).ToBeVisibleAsync();
        await Expect(button).ToHaveAccessibleNameAsync("Show 3 more levels");
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.Locator($"{Long} [aria-current=page]")).ToHaveTextAsync("Brand guidelines.pdf");
        ILocator link = page.Locator($"{Long} a[href$='#trail']");
        await Expect(link).ToBeHiddenAsync();
        Assert.Equal(3, await page.Locator($"{Long} [data-fl-overflow]").CountAsync());
    }

    [Theory]
    [ModeData]
    public async Task EnterOnTheButtonShowsTheLevelsInPlaceAndFocusesTheFirstOne(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);
        string address = page.Url;
        var requests = new ConcurrentQueue<string>();
        page.Request += (_, request) => requests.Enqueue(request.Url);

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"{Long} button.fl-breadcrumb__more", maxPresses: 120);
        await keys.PressAsync("Enter");

        await keys.AssertFocusAsync($"{Long} a[href$='#trail']");
        await keys.AssertFocusNameAsync("Files");
        await Expect(page.Locator($"{Long}[data-fl-breadcrumb='expanded']")).ToHaveCountAsync(1);
        Assert.Equal(LongNames, await LinkNamesAsync(page, Long));
        await Expect(page.Locator($"{Long} button.fl-breadcrumb__more")).ToBeHiddenAsync();
        Assert.Equal(address, page.Url);
        Assert.DoesNotContain(requests, url => !url.StartsWith("data:", StringComparison.Ordinal));

        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Marketing");
        await keys.ShiftTabAsync();
        await keys.ShiftTabAsync();
        await keys.AssertFocusNameAsync("Northwind");
    }

    [Theory]
    [ModeData]
    public async Task SpaceActivatesTheButtonToo(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"{Long} button.fl-breadcrumb__more", maxPresses: 120);
        await keys.PressAsync("Space");

        await keys.AssertFocusAsync($"{Long} a[href$='#trail']");
        Assert.Equal(LongNames, await LinkNamesAsync(page, Long));
    }

    [Theory]
    [ModeData]
    public async Task APointerClickOpensThemToo(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);

        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();

        await Expect(page.Locator($"{Long} a[href$='#trail']")).ToBeFocusedAsync();
        Assert.Equal(LongNames, await LinkNamesAsync(page, Long));
    }

    [Theory]
    [ModeData]
    public async Task EachExpandedLevelKeepsItsOwnDestination(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);
        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();

        string[] hrefs = await page.Locator($"{Long} a.fl-breadcrumb__link").EvaluateAllAsync<string[]>("links => links.map(l => l.getAttribute('href'))");
        Assert.Equal(["long", "trail", "one-level", "narrow", "duplicates"], hrefs.Select(h => h[(h.IndexOf('#') + 1)..]));
        Assert.Equal(1, await page.Locator($"{Long} [aria-current=page]").CountAsync());
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptEveryAncestorIsAVisibleLinkReachedByTab(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/breadcrumb").AbsoluteUri))?.Ok);

        await Expect(page.Locator($"{Long}[data-fl-breadcrumb='']")).ToHaveCountAsync(1);
        Assert.Equal(LongNames, await LinkNamesAsync(page, Long));
        Assert.Equal(0, await page.Locator($"{Long} button.fl-breadcrumb__more").EvaluateAllAsync<int>("b => b.filter(x => x.getClientRects().length > 0).length"));
        Assert.Equal(0, await page.Locator($"{Long} [hidden]").CountAsync());

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"{Long} a", maxPresses: 120);
        foreach (string name in LongNames.Skip(1))
        {
            await keys.TabAsync();
            await keys.AssertFocusNameAsync(name);
        }

        await keys.ShiftTabAsync();
        await keys.ShiftTabAsync();
        // The ancestor in focus is a link to a section of this same document.
        ILocator marketing = page.Locator(Long).GetByRole(AriaRole.Link, new() { Name = "Marketing", Exact = true });
        await Expect(marketing).ToBeFocusedAsync();
        string expected = new Uri(gallery.BaseAddress, $"{mode.Segment()}/breadcrumb#one-level").AbsoluteUri;
        Assert.Equal(expected, await marketing.EvaluateAsync<string>("a => a.href"));
        var documents = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.IsNavigationRequest)
            {
                documents.Add(request.Url);
            }
        };
        await keys.PressAsync("Enter");
        // A web-first assertion, read from the browser: WaitForURLAsync after the key press could miss a
        // fragment navigation that the client heard between its URL check and its wait.
        await Expect(page).ToHaveURLAsync(expected);
        await Expect(page.Locator("#one-level")).ToBeInViewportAsync();
        Assert.Empty(documents);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptAtThreeHundredTwentyPixelsLongTrailsNeverScrollThePageAndStayReachable(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new()
        {
            JavaScriptEnabled = false,
            ViewportSize = new ViewportSize { Width = 320, Height = 640 },
        });
        IPage page = context.Pages.Count > 0 ? context.Pages[0] : await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/breadcrumb?dir=rtl").AbsoluteUri))?.Ok);

        await Wcag.AssertNoHorizontalScrollAsync(page);
        foreach (string nav in new[] { "#breadcrumb-deep", Long, "#breadcrumb-mixed", "#breadcrumb-mixed-rtl" })
        {
            string[] unreachable = await page.Locator($"{nav} a.fl-breadcrumb__link").EvaluateAllAsync<string[]>("""
                links => links.flatMap(link => {
                  const box = link.getBoundingClientRect();
                  const list = link.closest('ol').getBoundingClientRect();
                  const reachable = box.width >= 24 && box.height >= 24;
                  // A link outside the list's box is only reached by scrolling the list, which focus does.
                  return reachable ? [] : [`${link.textContent}: ${box.width} x ${box.height}`];
                })
                """);
            Assert.Empty(unreachable);
        }

        await page.Locator("#breadcrumb-deep a").Last.FocusAsync();
        Assert.True(await page.Locator("#breadcrumb-deep a").Last.EvaluateAsync<bool>("""
            link => {
              const box = link.getBoundingClientRect();
              const list = link.closest('ol').getBoundingClientRect();
              return box.left >= list.left - 1 && box.right <= list.right + 1;
            }
            """));
    }

    [Theory]
    [ModeData]
    public async Task TheCurrentPageGivesWayBeforeTheLevelsThatLeadToIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;

        string[] measured = await page.Locator("#breadcrumb-narrow").EvaluateAsync<string[]>("""
            nav => {
              const cut = el => el.scrollWidth > el.clientWidth;
              const [root, parent] = [...nav.querySelectorAll('a')];
              const current = nav.querySelector('.fl-breadcrumb__current');
              const out = [];
              for (const width of ['26rem', '22rem', '16rem', '9rem']) {
                nav.style.inlineSize = width;
                const atSmallest = current.closest('li').getBoundingClientRect().width <= 16 + 2 + 24 + 1;
                // The levels that lead to the page keep their text until the current page is at its smallest.
                if ((cut(root) || cut(parent)) && !atSmallest) out.push(`${width}: a level above the current page is cut while the current page is ${current.closest('li').getBoundingClientRect().width} px wide.`);
                if (width === '22rem' && !cut(current)) out.push(`${width}: the current page is not cut.`);
                for (const el of nav.querySelectorAll('a, .fl-breadcrumb__current')) {
                  if (el.getBoundingClientRect().width < 24) out.push(`${width}: ${el.textContent} is ${el.getBoundingClientRect().width} px wide.`);
                }
              }
              nav.style.inlineSize = '';
              if (!current.title) out.push('No tooltip.');
              return out;
            }
            """);        Assert.Empty(measured);
        await Expect(page.Locator("#breadcrumb-narrow .fl-breadcrumb__current")).ToHaveAttributeAsync("title", "Quarterly report for the board");
    }

    [Theory]
    [ModeData]
    public async Task ACutEndsEveryLevelWhereItsTextEndsWhateverTheLanguageOfThePage(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb", new GalleryOptions { Direction = direction, Width = 320, Height = 640 });
            IPage page = sample.Page;
            await Wcag.AssertNoHorizontalScrollAsync(page);

            string[] findings = await page.Locator("#breadcrumb-mixed, #breadcrumb-mixed-rtl").EvaluateAllAsync<string[]>("""
                navs => navs.flatMap(nav => [...nav.querySelectorAll('a.fl-breadcrumb__link, .fl-breadcrumb__current')].flatMap(el => {
                  const out = [];
                  const text = [...el.childNodes].find(n => n.nodeType === Node.TEXT_NODE);
                  const range = document.createRange();
                  range.setStart(text, 0);
                  range.setEnd(text, 1);
                  const first = range.getBoundingClientRect();
                  const box = el.getBoundingClientRect();
                  // The start of the text must stay in view: a cut removes its end.
                  if (first.left < box.left - 1 || first.right > box.right + 1) out.push(`${el.textContent}: its first letter is outside its box`);
                  if (getComputedStyle(el).unicodeBidi !== 'plaintext') out.push(`${el.textContent}: not isolated`);
                  return out;
                }))
                """);
            Assert.Empty(findings);
            Assert.Equal(direction, await page.Locator("html").GetAttributeAsync("dir"));
        }
    }

    [Theory]
    [ModeData]
    public async Task TheScriptHandlesTrailsThatAreInsertedLaterAndStateThatIsResetInPlace(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);

        await page.EvaluateAsync("""
            () => {
              const copy = document.querySelector('#breadcrumb-long').cloneNode(true);
              copy.id = 'breadcrumb-inserted';
              copy.setAttribute('aria-label', 'Breadcrumb, inserted');
              copy.setAttribute('data-fl-breadcrumb', '');
              document.querySelector('main').append(copy);
            }
            """);
        await WaitCollapsedAsync(page, "#breadcrumb-inserted");
        await page.Locator("#breadcrumb-inserted button.fl-breadcrumb__more").ClickAsync();
        await Expect(page.Locator("#breadcrumb-inserted a[href$='#trail']")).ToBeFocusedAsync();
        Assert.Equal(LongNames, await LinkNamesAsync(page, "#breadcrumb-inserted"));
        // The original was not touched by the click on its clone.
        await WaitCollapsedAsync(page);

        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();
        await Expect(page.Locator($"{Long}[data-fl-breadcrumb='expanded']")).ToHaveCountAsync(1);
        await Expect(page.Locator($"{Long} button.fl-breadcrumb__more")).ToHaveAttributeAsync("aria-expanded", "true");
        // An artificial, partial reset: only the state attribute goes back to the server's empty value, as if a page update had
        // written it over the nav and left the rest of the DOM alone. The real update is the separate test below.
        await page.EvaluateAsync("() => document.querySelector('#breadcrumb-long').setAttribute('data-fl-breadcrumb', '')");
        await WaitCollapsedAsync(page);
        // The button comes back in step with the hidden ancestors: collapsed, and saying so.
        await Expect(page.Locator($"{Long} button.fl-breadcrumb__more")).ToHaveAttributeAsync("aria-expanded", "false");
        Assert.Equal("Show 3 more levels", await page.Locator($"{Long} button.fl-breadcrumb__more").GetAttributeAsync("aria-label"));
        Assert.Equal(["Northwind", "Spring launch"], await LinkNamesAsync(page, Long));
        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();
        await Expect(page.Locator($"{Long} a[href$='#trail']")).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData]
    public async Task OneActivationFocusesOnceAndWritesTheStateOnce(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);
        await page.EvaluateAsync("""
            () => {
              window.crumbWrites = [];
              const set = Element.prototype.setAttribute;
              Element.prototype.setAttribute = function (name, value) {
                if (this.matches?.('nav.fl-breadcrumb') && name === 'data-fl-breadcrumb') window.crumbWrites.push(value);
                return set.call(this, name, value);
              };
              window.crumbFocus = 0;
              const focus = HTMLElement.prototype.focus;
              HTMLElement.prototype.focus = function (...args) {
                if (this.matches('nav.fl-breadcrumb a')) window.crumbFocus++;
                return focus.apply(this, args);
              };
            }
            """);

        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();

        await Expect(page.Locator($"{Long} a[href$='#trail']")).ToBeFocusedAsync();
        Assert.Equal(["expanded"], await page.EvaluateAsync<string[]>("() => window.crumbWrites"));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.crumbFocus"));
    }

    [Theory]
    [ModeData]
    public async Task AnEnhancedPageUpdateLeavesTheBreadcrumbsWorking(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        await WaitCollapsedAsync(page);
        await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();
        await Expect(page.Locator($"{Long}[data-fl-breadcrumb='expanded']")).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => { window.sameDocument = true; }");

        await page.GetByRole(AriaRole.Group, new() { Name = "Theme" }).GetByRole(AriaRole.Link, new() { Name = "Dark" }).ClickAsync();
        // The links of the page carry the theme, so they change when the page has been updated.
        await page.WaitForFunctionAsync("() => document.querySelector('#breadcrumb-trail a')?.getAttribute('href').includes('theme=dark')");

        Assert.True(await page.EvaluateAsync<bool>("() => window.sameDocument === true"), "The theme link loaded a new document, so the page was not updated in place.");
        string state = await page.Locator(Long).GetAttributeAsync("data-fl-breadcrumb") ?? "";
        Assert.Contains(state, EnhancedStates);
        if (state == "collapsed")
        {
            // Normal behaviour after a real update: shortened again, and the button says so.
            await Expect(page.Locator($"{Long} button.fl-breadcrumb__more")).ToHaveAttributeAsync("aria-expanded", "false");
            Assert.Equal(["Northwind", "Spring launch"], await LinkNamesAsync(page, Long));
            await page.Locator($"{Long} button.fl-breadcrumb__more").ClickAsync();
        }

        await Expect(page.Locator($"{Long} a[href$='#trail']")).ToBeVisibleAsync();
        Assert.Equal(LongNames, await LinkNamesAsync(page, Long));
        Assert.Equal(1, await page.Locator($"{Long} [aria-current=page]").CountAsync());
        // Every trail on the page is still in a state the script owns, never the bare markup of the server.
        Assert.Equal(0, await page.Locator("nav.fl-breadcrumb[data-fl-breadcrumb='']").CountAsync());
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ATrailThatChangesOnTheSameInstanceStartsShortenedAgainAndLeavesNothingStale(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        const string Changing = "#breadcrumb-changing";
        await WaitCollapsedAsync(page, Changing);
        ILocator button = page.Locator($"{Changing} button.fl-breadcrumb__more");
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await button.ClickAsync();
        await Expect(page.Locator($"{Changing} a[href$='#trail']")).ToBeFocusedAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        Assert.Equal(LongNames, await LinkNamesAsync(page, Changing));

        await page.Locator("#breadcrumb-to-short").ClickAsync();
        await Expect(page.Locator($"{Changing} .fl-breadcrumb__current")).ToHaveTextAsync("Overview");
        Assert.Equal(["Northwind"], await LinkNamesAsync(page, Changing));
        Assert.Equal(0, await page.Locator($"{Changing} button, {Changing}[data-fl-breadcrumb], {Changing} [data-fl-overflow]").CountAsync());
        Assert.Equal(1, await page.Locator($"{Changing} [aria-current=page]").CountAsync());

        await page.Locator("#breadcrumb-to-long").ClickAsync();
        await WaitCollapsedAsync(page, Changing);
        Assert.Equal(["Northwind", "Spring launch"], await LinkNamesAsync(page, Changing));
        await Expect(button).ToBeVisibleAsync();
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(button).ToHaveAccessibleNameAsync("Show 3 more levels");
        await Expect(page.Locator($"{Changing} a[href$='#trail']")).ToBeHiddenAsync();

        KeyboardDriver keys = page.Keys();
        await button.FocusAsync();
        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync($"{Changing} a[href$='#trail']");
        Assert.Equal(LongNames, await LinkNamesAsync(page, Changing));
        Assert.Equal(1, await page.Locator($"{Changing} [aria-current=page]").CountAsync());
    }
}