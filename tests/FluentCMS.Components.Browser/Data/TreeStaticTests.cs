using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

// The static form: nested lists of links that work with no code and no script.
public sealed class TreeStaticTests(GalleryFixture gallery)
{
    private const string TreeParts = "[role='tree'], [role='treeitem'], [role='group'], [aria-expanded], [aria-selected], [aria-level], [tabindex], .fl-tree__toggle";

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithScriptsOffEveryRowIsALinkThatLoadsThePageItNames(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/tree?theme=dark&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator files = page.Locator("#tree-files");

        // Lists of links, every listed level open, and nothing of the tree pattern that no code could answer.
        await Expect(page.Locator("main ul.fl-tree").First).ToBeVisibleAsync();
        await Expect(page.Locator("main ul.fl-tree").Locator(TreeParts)).ToHaveCountAsync(0);
        await Expect(page.Locator("main ul.fl-tree[role], main ul.fl-tree[data-fl-tree]")).ToHaveCountAsync(0);
        await Expect(files).ToHaveAccessibleNameAsync("Files");
        await Expect(files.GetByRole(AriaRole.Link, new() { Name = "Home.png" })).ToBeVisibleAsync();
        await Expect(files.GetByRole(AriaRole.Link, new() { Name = "Projects 3 items", Exact = true })).ToBeVisibleAsync();
        await Expect(files.Locator("[aria-current]")).ToHaveCountAsync(0);

        // A row is followed by the browser, and the page it loads marks it as the current one.
        IResponse loaded = await page.RunAndWaitForResponseAsync(() => files.GetByRole(AriaRole.Link, new() { Name = "Budget.xlsx" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(loaded.Ok);
        Assert.Contains("file=budget", loaded.Url, StringComparison.Ordinal);
        Assert.Contains("theme=dark", loaded.Url, StringComparison.Ordinal);
        Assert.Contains("dir=rtl", loaded.Url, StringComparison.Ordinal);
        await Expect(files.Locator("[aria-current='page']")).ToHaveTextAsync("Budget.xlsx");
        await Expect(files.Locator("[aria-current]")).ToHaveCountAsync(1);

        // A branch that would load has no toggle and lists nothing: its row is the link to the page that lists its children.
        ILocator archive = files.GetByRole(AriaRole.Link, new() { Name = "Archive", Exact = true });
        await Expect(archive.Locator("xpath=..").Locator("ul")).ToHaveCountAsync(0);
        IResponse opened = await page.RunAndWaitForResponseAsync(() => archive.ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(opened.Ok);
        Assert.Contains("open=archive", opened.Url, StringComparison.Ordinal);
        await Expect(archive.Locator("xpath=..").Locator("ul > li")).ToHaveCountAsync(2);
        await Expect(files.GetByRole(AriaRole.Link, new() { Name = "Brief 2024.pdf" })).ToBeVisibleAsync();

        // With no address a branch that would load is a row of text, and still no toggle.
        ILocator shares = page.Locator("#tree-shares");
        await Expect(shares.Locator("a")).ToHaveCountAsync(0);
        await Expect(shares.Locator("li")).ToHaveCountAsync(4);
        await Expect(shares.Locator("li > span.fl-tree__row").First).ToHaveCSSAsync("cursor", "auto");

        // The tree of pages: the current page, a branch with an address, and a disabled link that is no link.
        ILocator pages = page.Locator("#tree-pages");
        await Expect(pages.Locator("[aria-current='page']")).ToHaveTextAsync("Tree");
        await Expect(pages.GetByRole(AriaRole.Link, new() { Name = "Layout" })).ToHaveAttributeAsync("href", "tabs?theme=dark&dir=rtl");
        ILocator forms = pages.GetByRole(AriaRole.Link, new() { Name = "Forms", Disabled = true });
        await Expect(forms).ToHaveCountAsync(1);
        await Expect(forms).Not.ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex(".*"));
        IResponse followed = await page.RunAndWaitForResponseAsync(() => pages.GetByRole(AriaRole.Link, new() { Name = "Table" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(followed.Ok);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Table", Level = 1 })).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheScriptLeavesTheStaticFormAloneAndTabMovesThroughItsLinks(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        // Blazor loads the script of the library before it starts.
        await page.WaitForFunctionAsync("() => window.Blazor?.addEventListener");
        await Expect(page.Locator("main ul.fl-tree").Locator(TreeParts)).ToHaveCountAsync(0);

        KeyboardDriver keys = page.Keys();
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Projects 3 items");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Website redesign 14 items");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Brief.pdf");
        // The arrow keys are the page's: the links are plain links.
        await keys.PressAsync("ArrowDown");
        await keys.AssertFocusNameAsync("Brief.pdf");
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("file=brief#files$"));
        await Expect(page.Locator("#tree-files [aria-current='page']")).ToHaveTextAsync("Brief.pdf");
    }

    // A page that is prerendered for an interactive mode holds the tree. Until its code runs, or if its script never
    // does, the rows that are links are still links.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task APrerenderedTreeOfLinksIsFollowedWithScriptsOff(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/tree").AbsoluteUri))?.Ok);
        ILocator pages = page.Locator("#tree-pages");
        await Expect(pages).ToHaveAttributeAsync("role", "tree");
        await Expect(pages.Locator("[tabindex]")).ToHaveCountAsync(0);
        ILocator pagination = pages.Locator("[data-fl-tree-item='pagination'] > a.fl-tree__row");
        await pagination.FocusAsync();
        await Expect(pagination).ToBeFocusedAsync();
        IResponse followed = await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Enter"),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(followed.Ok);
        Assert.EndsWith("/server/pagination", followed.Url, StringComparison.Ordinal);
    }
}
