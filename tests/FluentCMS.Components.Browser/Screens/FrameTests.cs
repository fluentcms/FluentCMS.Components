using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// The parts of the frame that open: the menus of the site, the content locale and the user, the notifications with
// their tooltip, and the split button of the dashboard.
public sealed class FrameTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task MenusOfTheFrameAreLinksThatWorkWithTheKeyboardAndKeepTheAppearance(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard", new() { Theme = "dark" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        // The user menu: Enter opens it on its first item, End and Home move, Escape gives focus back to its button.
        ILocator user = page.GetByRole(AriaRole.Menu, new() { Name = "Elena Marsh" });
        await Expect(page.Locator("#screen-user")).ToHaveAccessibleNameAsync("Elena Marsh, Super Admin. Open the user menu");
        await page.OpenWithKeyAsync("#screen-user");
        await Expect(user.GetByRole(AriaRole.Menuitem, new() { Name = "Preferences" })).ToBeFocusedAsync();
        await Expect(page.Locator("#screen-user")).ToHaveAttributeAsync("aria-expanded", "true");
        await keys.PressAsync("End");
        await Expect(user.GetByRole(AriaRole.Menuitem, new() { Name = "Sign out" })).ToBeFocusedAsync();
        await keys.PressAsync("Escape");
        await Expect(user).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#screen-user");
        await keys.PressAsync("Enter");
        await Expect(user.GetByRole(AriaRole.Menuitem, new() { Name = "Preferences" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "settings?theme=dark"));
        await ScreenChecks.AssertFrameAsync(page, mode, "Site settings", "Site settings");

        // The content locale is a choice of one: its items are radio items, and the address keeps the choice on every screen.
        ILocator locale = page.GetByRole(AriaRole.Menu, new() { Name = "Content locale" });
        await Expect(page.Locator("#screen-locale")).ToHaveAccessibleNameAsync("Content locale: EN, English");
        await page.OpenWithKeyAsync("#screen-locale", "ArrowDown");
        await Expect(locale.GetByRole(AriaRole.Menuitemradio, new() { Name = "English" })).ToBeFocusedAsync();
        await Expect(locale.GetByRole(AriaRole.Menuitemradio, new() { Name = "English" })).ToHaveAttributeAsync("aria-checked", "true");
        await keys.PressAsync("ArrowDown");
        await Expect(locale.GetByRole(AriaRole.Menuitemradio, new() { Name = "Français" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "settings?theme=dark&locale=fr"));
        await Expect(page.Locator("#screen-locale")).ToHaveAccessibleNameAsync("Content locale: FR, French");
        await page.Locator("#screen-locale").ClickAsync();
        await Expect(locale.GetByRole(AriaRole.Menuitemradio, new() { Name = "Français" })).ToHaveAttributeAsync("aria-checked", "true");
        await keys.PressAsync("Escape");
        await page.Locator("nav#screen-nav").GetByRole(AriaRole.Link, new() { Name = "Articles" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list?theme=dark&locale=fr"));
        await page.Row("whats-new-spring-release").GetByRole(AriaRole.Link, new() { Name = "What's new in the spring release" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?theme=dark&locale=fr&id=whats-new-spring-release"));
        await Expect(page.Locator("#entry-locales [aria-current=page]")).ToContainTextAsync("FR · French");

        // The site switcher: the sample holds one site, so the other two cannot be chosen.
        ILocator sites = page.GetByRole(AriaRole.Menu, new() { Name = "Sites" });
        await Expect(page.Locator("#screen-site")).ToHaveAccessibleNameAsync("Site: Northwind Journal, 3 locales. Switch site");
        await page.Locator("#screen-site").ClickAsync();
        await Expect(sites.GetByRole(AriaRole.Menuitemradio, new() { Name = "Northwind Journal" })).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(sites.GetByRole(AriaRole.Menuitemradio, new() { Name = "Northwind Docs" })).ToHaveAttributeAsync("aria-disabled", "true");
        // The menu fades in; a scan before the fade ends measures the contrast of text that is not yet opaque. WebKit was
        // still fading after the menu's animations had been waited for, so the wait is on the opacity itself (#249).
        await Expect(sites).ToHaveCSSAsync("opacity", "1");
        await Accessibility.AssertNoViolationsAsync(page);
        await sites.GetByRole(AriaRole.Menuitem, new() { Name = "Manage sites" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "settings?theme=dark&locale=fr"));
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
    }

    [Theory]
    [ModeData]
    public async Task NotificationsButtonShowsItsTooltipAndOpensAPopoverOfLinks(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator button = page.Locator("#screen-notifications");
        ILocator tip = page.Locator($"#{await button.GetAttributeAsync("interestfor")}");
        await Expect(button).ToHaveAccessibleNameAsync("Notifications, 2 new");
        // The tooltip repeats a part of the name, so it does not describe the button a second time.
        await Expect(button).ToHaveAccessibleDescriptionAsync("");
        await Expect(tip).ToHaveTextAsync("Notifications");

        // Keyboard focus shows the tooltip, and opening the popover takes it away.
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Locator("#screen-locale").FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#screen-notifications");
        await Expect(tip).ToBeVisibleAsync(new() { Timeout = 15000 });
        await keys.PressAsync("Enter");
        ILocator panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Notifications" });
        await Expect(panel).ToBeVisibleAsync();
        await Expect(tip).ToBeHiddenAsync(new() { Timeout = 15000 });
        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(panel.GetByRole(AriaRole.Link)).ToHaveTextAsync(["How we localize at scale", "Release notes 1.0"]);
        await Accessibility.AssertNoViolationsAsync(page);
        await Wcag.AssertTargetSizesAsync(page);

        // Escape closes the popover and focus is back on its button; a link of it opens the entry.
        await keys.PressAsync("Escape");
        await Expect(panel).ToBeHiddenAsync();
        await keys.AssertFocusAsync("#screen-notifications");
        await keys.PressAsync("Enter");
        await keys.TabAsync();
        await Expect(panel.GetByRole(AriaRole.Link, new() { Name = "How we localize at scale" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?id=how-we-localize-at-scale"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("How we localize at scale");
        await Expect(page.Locator("#entry-state")).ToHaveTextAsync("Draft");
    }

    [Theory]
    [ModeData]
    public async Task NewEntrySplitButtonAndTheEntriesOfTheDashboardOpenTheEditor(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard", new() { Direction = "rtl" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();

        // The menu of content types, with the keyboard alone. Each item is a link.
        ILocator menu = page.GetByRole(AriaRole.Menu, new() { Name = "Choose a content type" });
        await page.OpenWithKeyAsync("#dashboard-new__toggle");
        await Expect(menu.GetByRole(AriaRole.Menuitem)).ToHaveTextAsync(["Article", "Author", "Page", "Event", "Tag"]);
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Article" })).ToBeFocusedAsync();
        await keys.PressAsync("p");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Page" })).ToBeFocusedAsync();
        await keys.PressAsync("Escape");
        await keys.AssertFocusAsync("#dashboard-new__toggle");
        // Focus reaches the first item a moment after the menu opens; a key sent before that is still the button's.
        await keys.PressAsync("Enter");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Article" })).ToBeFocusedAsync();
        await keys.PressAsync("End");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Tag" })).ToBeFocusedAsync();
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?dir=rtl&new=tag"));
        await ScreenChecks.AssertFrameAsync(page, mode, "New tag", "Articles");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");

        // The action of the split button is a link to a new article; an entry of the dashboard opens in the editor.
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb" }).GetByRole(AriaRole.Link, new() { Name = "Home" }).ClickAsync();
        await Expect(page.Locator("#dashboard-new__action")).ToHaveAttributeAsync("href", "content-list/entry?dir=rtl&new=article");
        await page.Locator("#dashboard-drafts").GetByRole(AriaRole.Link, new() { Name = "Release notes 1.0", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?dir=rtl&id=release-notes-1-0"));
        await Expect(page.Locator("#entry-title")).ToHaveValueAsync("Release notes 1.0");
        await Expect(page.Locator("#entry-schedule-note")).ToContainTextAsync("Publishes 1 Dec, 09:00 · EN");
    }

    [Theory]
    [ModeData]
    public async Task SearchIsInAPopoverWhereTheHeaderIsNarrowAndTheHeaderStaysOneRow(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "dashboard", new() { Width = 320, Height = 700, Direction = "rtl" });
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await Expect(page.Locator("#screen-search")).ToBeHiddenAsync();
        // The menu button, the search, the locale, the notifications and the user fit in one row of the header.
        Assert.InRange((await page.Locator(".fl-app-shell__header").BoundingBoxAsync())!.Height, 48, 64);
        await Wcag.AssertNoHorizontalScrollAsync(page);

        await page.OpenWithKeyAsync("#screen-search-open");
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Search" })).ToBeVisibleAsync();
        await Expect(page.Locator("#screen-search-narrow-input")).ToBeFocusedAsync();
        await Wcag.AssertTargetSizesAsync(page);
        await keys.TypeAsync("spring");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address(mode, "search?dir=rtl&q=spring"));
        await Expect(page.Locator("#search-articles .gallery-results a")).ToHaveCountAsync(1);
        await ScreenChecks.AssertResultsFrameAsync(page, mode);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task MenusAndThePopoverOfTheFrameOpenWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(Address(mode, "dashboard?density=compact")))?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));

        await page.Locator("#screen-notifications").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Notifications" })).ToBeVisibleAsync();
        await page.Locator("#screen-locale").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Notifications" })).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Menu, new() { Name = "Content locale" }).GetByRole(AriaRole.Menuitemradio, new() { Name = "Deutsch" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "dashboard?density=compact&locale=de"));

        await page.Locator("#dashboard-new__toggle").ClickAsync();
        await page.GetByRole(AriaRole.Menu, new() { Name = "Choose a content type" }).GetByRole(AriaRole.Menuitem, new() { Name = "Event" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "content-list/entry?density=compact&locale=de&new=event"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("New event");

        await page.Locator("#screen-user").ClickAsync();
        await page.GetByRole(AriaRole.Menu, new() { Name = "Elena Marsh" }).GetByRole(AriaRole.Menuitem, new() { Name = "Preferences" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address(mode, "settings?density=compact&locale=de"));
    }

    private string Address(RenderMode mode, string rest) => new Uri(gallery.BaseAddress, $"{mode.Segment()}/{rest}").AbsoluteUri;
}
