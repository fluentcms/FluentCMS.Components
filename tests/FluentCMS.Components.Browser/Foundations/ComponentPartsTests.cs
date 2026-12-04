using FluentCMS.Components.Browser.Harness;
using FluentCMS.Components.Browser.Screens;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Foundations;

// Parts of components that the reference screens drew by hand: a directional icon in a button, the text beside an
// avatar, an ancestor of the breadcrumb that is not a page, and a badge at the end of a menu item.
public sealed class ComponentPartsTests(GalleryFixture gallery)
{
    private static Task<string> TransformAsync(ILocator icon) => icon.EvaluateAsync<string>("el => getComputedStyle(el).transform");

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "button")]
    public async Task ADirectionalIconTurnsInRightToLeftAndAnotherIconDoesNot(RenderMode mode)
    {
        await using (GalleryPage ltr = await gallery.OpenAsync(mode, "button"))
        {
            Assert.Equal("none", await TransformAsync(ltr.Page.Locator("#button-back svg")));
        }

        await using GalleryPage rtl = await gallery.OpenAsync(mode, "button", new() { Direction = "rtl" });
        IPage page = rtl.Page;
        Assert.Equal("matrix(-1, 0, 0, 1, 0, 0)", await TransformAsync(page.Locator("#button-back svg")));
        Assert.Equal("matrix(-1, 0, 0, 1, 0, 0)", await TransformAsync(page.Locator("#button-next svg")));
        Assert.Equal("none", await TransformAsync(page.Locator("#button-link svg")));
        await Expect(page.Locator("#button-back")).ToHaveAccessibleNameAsync("Back");
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "avatar")]
    public async Task TheTextBesideAnAvatarFillsTheRowAndCutsEachLine(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "avatar", new() { Direction = "rtl" });
        ILocator text = sample.Page.Locator("#avatar-text .fl-avatar__text");
        ILocator line = text.Locator("small");
        await Expect(line).ToHaveCSSAsync("text-overflow", "ellipsis");
        Assert.True(await line.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"), "The second line is not cut.");
        Assert.True(await text.EvaluateAsync<bool>(
            "el => { const row = el.parentElement.getBoundingClientRect(), box = el.getBoundingClientRect(); return Math.abs(box.left - row.left) < 0.5 && box.right <= row.right; }"),
            "The text does not end at the end of the row in right to left.");
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "breadcrumb")]
    public async Task AnAncestorThatIsNotAPageIsTextAndTheTabOrderPassesIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        ILocator trail = page.GetByRole(AriaRole.Navigation, new() { Name = "Breadcrumb, with a section", Exact = true });
        await Expect(trail.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Northwind", "Articles"]);
        await Expect(trail.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(4);
        ILocator text = trail.Locator(".fl-breadcrumb__text");
        await Expect(text).ToHaveTextAsync("Content");
        // A browser that takes two values, such as Firefox, puts an ellipsis at both ends, so a value in the other
        // direction ends at its start.
        bool twoEnds = await page.EvaluateAsync<bool>("() => CSS.supports('text-overflow', 'ellipsis ellipsis')");
        await Expect(text).ToHaveCSSAsync("text-overflow", twoEnds ? "ellipsis ellipsis" : "ellipsis");

        await trail.GetByRole(AriaRole.Link, new() { Name = "Northwind" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(trail.GetByRole(AriaRole.Link, new() { Name = "Articles" })).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "tabs")]
    public async Task ActionsOfTheTabsStandOnTheLineOfTheListAndOutsideIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tabs", new() { Direction = "rtl" });
        IPage page = sample.Page;
        ILocator tabs = page.Locator("#tabs-actions");
        await Expect(tabs.Locator(".fl-tabs__list #tabs-save-view")).ToHaveCountAsync(0);
        Assert.True(await tabs.EvaluateAsync<bool>("""
            el => { const list = el.querySelector(':scope > .fl-tabs__list').getBoundingClientRect(),
                          actions = el.querySelector(':scope > .fl-tabs__actions').getBoundingClientRect(), box = el.getBoundingClientRect();
                    return Math.abs(list.bottom - actions.bottom) < 0.5 && actions.right <= list.left + 0.5 && Math.abs(actions.left - box.left) < 0.5; }
            """), "The actions are not at the end of the line of the tabs in right to left.");
    }

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "settings")]
    public async Task AShortValueKeepsItsWidthAndTheHelpOfATallControlFollowsItsLabel(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "settings", new() { Width = 1440 });
        IPage page = sample.Page;
        Assert.Equal(192, await page.Locator("#set-page-size").EvaluateAsync<double>("el => el.closest('.fl-input').getBoundingClientRect().width"), 0.5);
        Assert.True(await page.Locator("#set-description").EvaluateAsync<bool>("""
            el => { const field = el.closest('.fl-field'), label = field.querySelector('.fl-field__label').getBoundingClientRect(),
                          help = field.querySelector('.fl-field__help').getBoundingClientRect(), control = el.getBoundingClientRect();
                    return help.top < control.bottom && help.top - label.bottom < 16; }
            """), "The help is not under its label beside the tall control.");
    }

    // A box of one line keeps the help in the rows of the error: the error stays right under its control.
    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "field")]
    public async Task TheErrorOfAShortControlInAHorizontalFieldStaysUnderIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "field", new() { Width = 1440 });
        double gap = await sample.Page.GetByLabel("Support address").EvaluateAsync<double>(
            "el => { const field = el.closest('.fl-field'); return field.querySelector('.fl-field__error').getBoundingClientRect().top - el.closest('.fl-input').getBoundingClientRect().bottom; }");
        Assert.InRange(gap, 0, 12);
    }

    [Theory]
    [ModeData]
    public async Task ShowingTheLevelsLeftOutPutsFocusOnTheFirstEvenWhenItIsText(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "breadcrumb");
        IPage page = sample.Page;
        ILocator trail = page.Locator("#breadcrumb-text-short");
        await Expect(trail).ToHaveAttributeAsync("data-fl-breadcrumb", "collapsed");
        await trail.Locator(".fl-breadcrumb__more").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(trail).ToHaveAttributeAsync("data-fl-breadcrumb", "expanded");
        await Expect(trail.Locator(".fl-breadcrumb__text")).ToBeFocusedAsync();
        await Expect(trail.Locator(".fl-breadcrumb__text")).ToHaveTextAsync("Content");
    }

    [Theory]
    [ModeData]
    public async Task ABadgeEndsTheItemAndIsPartOfItsName(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "menu");
        IPage page = sample.Page;
        await page.OpenWithKeyAsync("#menu-locale-open");
        ILocator item = page.Locator("#menu-locale-en");
        await Expect(item).ToBeFocusedAsync();
        await Expect(item).ToHaveAccessibleNameAsync("English EN");
        Assert.True(await item.EvaluateAsync<bool>(
            "el => { const badge = el.querySelector(':scope > .fl-menu__badge').getBoundingClientRect(), text = el.querySelector(':scope > .fl-menu__text').getBoundingClientRect(); return badge.left >= text.right && badge.right <= el.getBoundingClientRect().right; }"),
            "The badge is not at the end of the item.");
    }
}
