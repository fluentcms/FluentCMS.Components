using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class NavigationTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task EachNavigationIsANamedLandmarkWithOneCurrentLinkAndNoCurrentGroup(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=native]")).ToBeVisibleAsync();

        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Anatomy sample" })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Shell sample" })).ToHaveCountAsync(1);
        await Expect(page.Locator("#nav-anatomy [aria-current='page']")).ToHaveCountAsync(1);
        await Expect(page.Locator("main nav summary[aria-current], main nav details[aria-current]")).ToHaveCountAsync(0);
        await Expect(page.Locator("#nav-anatomy a[aria-current]")).ToHaveAccessibleNameAsync("Projects 128");

        // Every other navigation shows at most one current link.
        int[] counts = await page.Locator("main nav.fl-navigation").EvaluateAllAsync<int[]>("navs => navs.map(nav => nav.querySelectorAll('[aria-current]').length)");
        Assert.All(counts, count => Assert.InRange(count, 0, 1));
    }

    [Theory]
    [ModeData]
    public async Task OnlyThePagesOwnLinkIsCurrentBesideLinksThatAreNeverCurrent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator nav = page.Locator("#nav-never");
        await Expect(nav).ToBeVisibleAsync();

        await Expect(nav.Locator("[aria-current]")).ToHaveCountAsync(1);
        await Expect(nav.Locator("a[aria-current='page']")).ToHaveAccessibleNameAsync("Projects 128");
        await Expect(nav.Locator("a[aria-current='page']")).ToHaveAttributeAsync("href", "navigation");
        ILocator never = page.Locator("#nav-never-locale a");
        await Expect(never).ToHaveCountAsync(2);
        await Expect(never.Nth(0)).ToHaveAttributeAsync("href", "navigation?locale=en");
        await Expect(never.Nth(1)).ToHaveAttributeAsync("href", "navigation?locale=fr");
        await Expect(never.Nth(0)).Not.ToHaveAttributeAsync("aria-current", new Regex("."));
        await Expect(never.Nth(1)).Not.ToHaveAttributeAsync("aria-current", new Regex("."));
    }

    [Theory]
    [ModeData]
    public async Task ALinkFollowsItsDestinationWithinTheBaseOfTheMode(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;

        await Expect(page.Locator("#nav-anatomy a:has(.fl-navigation__label:text-is('Roles'))")).ToHaveAttributeAsync("href", "button");
        await page.Locator("#nav-anatomy a:has(.fl-navigation__label:text-is('Roles'))").ClickAsync();
        await page.WaitForURLAsync(new Regex($"/{mode.Segment()}/button$"));
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Button");
    }

    [Theory]
    [ModeData]
    public async Task KeyboardEntersAGroupOpensItAndTabGoesIntoItsLinks(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator group = page.Locator("#nav-group-closed");
        await Expect(page.Locator("#nav-group-closed summary")).ToHaveCountAsync(1);

        await keys.StartAtTopAsync();
        await keys.TabToAsync("#nav-group-closed summary", maxPresses: 150);
        await Expect(group).Not.ToHaveAttributeAsync("open", "");
        // A closed group has its children out of the tab order: Tab goes on to the next group.
        await keys.TabAsync();
        await keys.AssertFocusAsync("#nav-group-open summary");
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#nav-group-closed summary");

        await keys.PressAsync("Enter");
        await Expect(group).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-group-closed summary");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("General");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Roles");
        await keys.ShiftTabAsync();
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#nav-group-closed summary");

        await keys.PressAsync("Space");
        await Expect(group).Not.ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-group-closed summary");
    }

    [Theory]
    [ModeData]
    public async Task ADisabledLinkIsNotATabStopAndGoesNowhere(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator disabled = page.Locator("#nav-disabled");

        await Expect(disabled).Not.ToHaveAttributeAsync("href", new Regex(".*"));
        await Expect(disabled).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(disabled).ToHaveAttributeAsync("role", "link");
        string before = page.Url;
        await disabled.ClickAsync(new() { Force = true });
        Assert.Equal(before, page.Url);

        KeyboardDriver keys = page.Keys();
        await page.Locator("#nav-long-link").FocusAsync();
        await keys.TabAsync();
        // The next stop is not the disabled link.
        Assert.False(await page.EvaluateAsync<bool>("() => document.activeElement?.id === 'nav-disabled'"));
    }

    // The badge shows its word, and the name of the link holds its hidden part (#265).
    [Theory]
    [ModeData]
    public async Task ABadgeShowsItsWordAndTheLinkIsNamedWithItsHiddenPart(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        ILocator link = sample.Page.Locator("#nav-anatomy-files");

        await Expect(link).ToHaveAccessibleNameAsync("Files New since your last visit 2,310");
        double[] shown = await link.Locator(".fl-navigation__badge").EvaluateAsync<double[]>("""
            el => {
              const word = document.createRange();
              word.selectNodeContents(el.firstChild);
              const hidden = el.querySelector('.fl-visually-hidden').getBoundingClientRect();
              return [el.getBoundingClientRect().width, word.getBoundingClientRect().width, hidden.width * hidden.height];
            }
            """);
        Assert.True(shown[0] < shown[1] + 16, $"The badge is {shown[0]} pixels wide for a word of {shown[1]}.");
        Assert.True(shown[2] <= 1, "The hidden part of the badge is drawn.");
    }

    [Theory]
    [ModeData]
    public async Task ALongTranslatedLabelTruncatesInsideTheSidebarAndKeepsItsBadgeAndCount(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator link = page.Locator("#nav-long-link");
        ILocator side = page.Locator("#nav-long").Locator("xpath=ancestor::div[contains(@class,'gallery-nav-side')]");

        await Expect(link.Locator(".fl-navigation__label")).ToHaveTextAsync("Konfigurationseinstellungen für übersetzte Inhalte und Veröffentlichungsabläufe");
        Assert.True(await link.Locator(".fl-navigation__label").EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), "The label did not truncate.");
        var box = await link.BoundingBoxAsync();
        var frame = await side.BoundingBoxAsync();
        Assert.NotNull(box);
        Assert.NotNull(frame);
        Assert.InRange(box.X, frame.X, frame.X + frame.Width);
        Assert.True(box.X + box.Width <= frame.X + frame.Width + 0.5, "The link overflows its sidebar.");
        foreach (string part in new[] { ".fl-navigation__badge", ".fl-navigation__count" })
        {
            var partBox = await link.Locator(part).BoundingBoxAsync();
            Assert.NotNull(partBox);
            Assert.True(partBox.X >= frame.X && partBox.X + partBox.Width <= frame.X + frame.Width + 0.5, $"{part} left the sidebar.");
        }
        await Wcag.AssertNoHorizontalScrollAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task ARailKeepsItsTextsInThePageAndNamesEachLinkWithATitle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator nav = page.Locator("#nav-rail");

        await Expect(nav).ToHaveClassAsync(new Regex(@"\bfl-navigation--collapsed\b"));
        await Expect(nav.Locator("a:has(.fl-navigation__label:text-is('Projects'))")).ToHaveAttributeAsync("title", "Projects");
        await Expect(nav.Locator("a:has(.fl-navigation__label:text-is('Projects'))")).ToHaveAccessibleNameAsync("Projects");
        // The text is in the page and not on the screen.
        var label = await nav.Locator("a .fl-navigation__label").First.BoundingBoxAsync();
        Assert.NotNull(label);
        Assert.True(label.Width <= 1.01 && label.Height <= 1.01, $"The label of the rail is {label.Width} x {label.Height}.");
        // The rail is as narrow as the design says: 56px.
        var side = await page.Locator("#nav-rail").Locator("xpath=ancestor::div[contains(@class,'gallery-nav-side')]").BoundingBoxAsync();
        Assert.NotNull(side);
        Assert.Equal(56, Math.Round(side.Width));
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptARailGroupStillReachesItsDestination(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/navigation").AbsoluteUri))?.Ok);
        var documents = new ConcurrentQueue<string>();
        page.Request += (_, request) =>
        {
            if (request.IsNavigationRequest && request.Frame == page.MainFrame)
            {
                documents.Enqueue(request.Url);
            }
        };

        await AssertRailGroupAsync(page, follow: false);
        Assert.Empty(documents);
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Keys().PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal($"/{mode.Segment()}/tag", new Uri(response.Url).AbsolutePath);
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Tag");
    }

    // Without the script the rail cannot expand: the group shows its links in a panel. Focuses the group with Tab, opens it with Enter and goes into its first link.
    private static async Task AssertRailGroupAsync(IPage page, bool follow = true)
    {
        KeyboardDriver keys = page.Keys();
        ILocator group = page.Locator("#nav-rail-group");
        ILocator children = group.Locator(".fl-navigation__children");
        await Expect(children).ToBeHiddenAsync();

        await keys.StartAtTopAsync();
        await keys.TabToAsync("#nav-rail-group summary", maxPresses: 150);
        await keys.PressAsync("Enter");
        await Expect(group).ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-rail-group summary");
        await Expect(children).ToBeVisibleAsync();

        // The panel lies beside the rail, not over its icons, and shows the texts.
        var rail = await page.Locator("#nav-rail").BoundingBoxAsync();
        var panel = await children.BoundingBoxAsync();
        Assert.NotNull(rail);
        Assert.NotNull(panel);
        bool rtl = await page.Locator("html").GetAttributeAsync("dir") == "rtl";
        Assert.True(rtl ? panel.X + panel.Width <= rail.X + 1 : panel.X >= rail.X + rail.Width - 1, "The panel overlaps the rail.");
        var text = await children.Locator(".fl-navigation__label").First.BoundingBoxAsync();
        Assert.NotNull(text);
        Assert.True(text.Width > 20, "The links of the panel show no text.");

        await keys.TabAsync();
        await keys.AssertFocusNameAsync("General");
        await keys.AssertFocusAsync("#nav-rail-general");
        await Expect(children).ToBeVisibleAsync();
        if (follow)
        {
            await keys.ShiftTabAsync();
            await keys.AssertFocusAsync("#nav-rail-group summary");
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OpeningAGroupInTheRailAsksTheHostToExpandAndKeepsFocusOnTheSameSummary(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator side = page.Locator("#nav-shell-frame .gallery-nav-side");

        await page.Locator("#nav-shell-toggle").ClickAsync();
        await Expect(page.Locator("#nav-shell-state")).ToHaveTextAsync("yes");
        await Expect(page.Locator("#nav-shell")).ToHaveClassAsync(new Regex(@"\bfl-navigation--collapsed\b"));
        await Expect(page.Locator("#nav-shell-toggle")).ToHaveAttributeAsync("aria-expanded", "false");
        Assert.Equal(56, Math.Round((await side.BoundingBoxAsync())!.Width));

        await keys.StartAtTopAsync();
        await page.Locator("#nav-shell-group summary").FocusAsync();
        await page.EvaluateAsync("() => { document.activeElement.dataset.same = 'yes'; }");
        await keys.PressAsync("Enter");

        await Expect(page.Locator("#nav-shell-state")).ToHaveTextAsync("no");
        await Expect(page.Locator("#nav-shell-requests")).ToHaveTextAsync("1");
        await Expect(page.Locator("#nav-shell")).Not.ToHaveClassAsync(new Regex(@"\bfl-navigation--collapsed\b"));
        await Expect(page.Locator("#nav-shell-toggle")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.Locator("#nav-shell-group")).ToHaveAttributeAsync("open", "");
        Assert.Equal(256, Math.Round((await side.BoundingBoxAsync())!.Width));
        // The element is the one that had focus: it was patched, not replaced.
        await keys.AssertFocusAsync("#nav-shell-group summary[data-same=yes]");
        await Expect(page.Locator("#nav-shell-group .fl-navigation__children")).ToBeVisibleAsync();

        await keys.TabAsync();
        await keys.AssertFocusNameAsync("General");
        await keys.ShiftTabAsync();
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#nav-shell-group")).Not.ToHaveAttributeAsync("open", "");
        await keys.AssertFocusAsync("#nav-shell-group summary[data-same=yes]");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AGroupThatTheBrowserOpenedItselfClosesWithOneActivationAndStaysClosed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator group = page.Locator("#nav-group-closed");
        await Expect(group).ToHaveJSPropertyAsync("open", false);

        // Find in page and a fragment open a details with no click. To the page, setting the property is the same.
        await group.EvaluateAsync("el => { el.open = true; }");
        await Expect(group.Locator(".fl-navigation__children")).ToBeVisibleAsync();
        await group.Locator("summary").ClickAsync();

        await Expect(group).ToHaveJSPropertyAsync("open", false);
        await page.WaitForTimeoutAsync(400);
        Assert.False(await group.EvaluateAsync<bool>("el => el.open"), "A render opened the group again.");

        await group.Locator("summary").ClickAsync();
        await Expect(group).ToHaveJSPropertyAsync("open", true);
        await page.WaitForTimeoutAsync(400);
        Assert.True(await group.EvaluateAsync<bool>("el => el.open"), "A render closed the group again.");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AGroupReportsAChangeTheBrowserMadeItselfAndThenTheActivationAfterIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator group = page.Locator("#nav-refuse-group");
        ILocator reports = page.Locator("#nav-refuse-group-reports");
        // The group holds the current link, so it starts open and has reported nothing.
        await Expect(group).ToHaveJSPropertyAsync("open", true);
        await Expect(reports).ToHaveTextAsync("");

        await group.EvaluateAsync("el => { el.open = false; }");
        await Expect(reports).ToHaveTextAsync("close");

        await group.Locator("summary").PressAsync("Enter");
        await Expect(reports).ToHaveTextAsync("close open");
        await page.WaitForTimeoutAsync(400);
        Assert.True(await group.EvaluateAsync<bool>("el => el.open"), "A render closed the group again.");
        await Expect(group.Locator("summary")).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData]
    public async Task AGroupClosedOverTheCurrentLinkIsDrawnAsCurrentWithoutASecondCurrent(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "navigation");
        IPage page = sample.Page;
        ILocator nav = page.Locator("nav[aria-label='Group, Rest']");
        ILocator current = page.Locator("nav[aria-label='Group, Current']");
        ILocator details = current.Locator("details");
        ILocator summary = current.Locator("summary");

        await Expect(details).ToHaveAttributeAsync("open", "");
        await Expect(current.Locator("[aria-current='page']")).ToHaveCountAsync(1);
        string rest = await summary.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor");
        await summary.ClickAsync();
        await page.Mouse.MoveAsync(1, 1);
        await Expect(details).Not.ToHaveAttributeAsync("open", "");
        await Expect(current.Locator("[aria-current]")).ToHaveCountAsync(1);
        await Expect(summary).Not.ToHaveAttributeAsync("aria-current", new Regex(".*"));
        Assert.Equal(await page.Locator("nav[aria-label='Current, Rest'] a").EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"),
            await summary.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        Assert.NotEqual(rest, await summary.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        Assert.Equal("rgba(0, 0, 0, 0)", await nav.Locator("summary").EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
    }
}
