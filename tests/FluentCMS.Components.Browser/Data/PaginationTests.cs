using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class PaginationTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScriptlessPageAndSizeRequestsReturnActualFilteredRecords(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri url = new(gallery.BaseAddress, $"{mode.Segment()}/pagination?site=south&filter=ready&sort=desc&page=2&size=3&theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(url.AbsoluteUri))?.Ok);
        ILocator records = page.Locator("#pagination-records li");
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        await Expect(records).ToHaveTextAsync(["south review 18", "south review 16", "south review 14"]);
        await Expect(pager.Locator(".fl-pagination__range")).ToHaveTextAsync("4 to 6 of 12");

        IResponse stepped = await page.RunAndWaitForResponseAsync(() => pager.GetByRole(AriaRole.Link, new() { Name = "Next page" }).PressAsync("Enter"),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(stepped.Ok);
        Assert.Contains("page=3", stepped.Url, StringComparison.Ordinal);
        await Expect(records).ToHaveTextAsync(["south review 12", "south review 10", "south review 8"]);
        await Expect(pager.Locator(".fl-pagination__range")).ToHaveTextAsync("7 to 9 of 12");

        await pager.GetByLabel("Rows per page").SelectOptionAsync("5");
        IResponse sized = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Apply page size" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(sized.Ok);
        foreach (string part in new[] { "site=south", "filter=ready", "sort=desc", "size=5", "theme=dark", "density=compact", "dir=rtl" })
        {
            Assert.Contains(part, sized.Url, StringComparison.Ordinal);
        }
        await Expect(records).ToHaveTextAsync(["south review 24", "south review 22", "south review 20", "south review 18", "south review 16"]);
        await Expect(pager.Locator(".fl-pagination__range")).ToHaveTextAsync("1 to 5 of 12");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ControlledActionsRequestExactlyOnceAndKeepTheCallersState(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator records = page.Locator("#pagination-records li");
        ILocator next = pager.GetByRole(AriaRole.Button, new() { Name = "Next page" });
        string address = page.Url;
        await Expect(records).ToHaveTextAsync(["north review 2", "north review 4", "north review 6"]);
        await next.PressAsync("Space");
        await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("1");
        await Expect(records).ToHaveTextAsync(["north review 8", "north review 10", "north review 12"]);
        await Expect(next).ToBeFocusedAsync();
        ILocator current = pager.Locator("[aria-current=page]");
        await Expect(current).ToHaveAccessibleNameAsync("Page 2");
        await current.PressAsync("Enter");
        await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("1");
        await Expect(page.Locator("#review-page-size")).ToHaveCountAsync(0);

        await page.Locator("#pagination-decline").ClickAsync();
        await next.PressAsync("Enter");
        await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("2");
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 2");
        await Expect(next).ToBeFocusedAsync();

        ILocator size = pager.GetByLabel("Rows per page");
        await size.SelectOptionAsync("5");
        await Expect(page.Locator("#pagination-size-requests")).ToHaveTextAsync("1");
        await Expect(size).ToHaveValueAsync("3");
        await page.Locator("#pagination-rerender").ClickAsync();
        await Expect(page.Locator("#pagination-renders")).ToHaveTextAsync("1");
        await Expect(records).ToHaveTextAsync(["north review 8", "north review 10", "north review 12"]);
        await Expect(size).ToHaveValueAsync("3");

        await page.Locator("#pagination-decline").ClickAsync();
        await size.SelectOptionAsync("5");
        await Expect(page.Locator("#pagination-size-requests")).ToHaveTextAsync("2");
        await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("2");
        await Expect(records).ToHaveTextAsync(["north review 2", "north review 4", "north review 6", "north review 8", "north review 10"]);
        await Expect(pager.Locator(".fl-pagination__range")).ToHaveTextAsync("1 to 5 of 12");
        await Expect(pager.GetByRole(AriaRole.Button, new() { Name = "Previous page" })).ToBeDisabledAsync();
        await Expect(size).ToHaveValueAsync("5");
        Assert.Equal(address, page.Url);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task DestinationsStayUnderTheModeBaseForOrdinaryActivation(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?links=1&site=south&sort=desc");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator next = pager.GetByRole(AriaRole.Link, new() { Name = "Next page" });
        string expectedPath = $"/{mode.Segment()}/pagination";
        await next.PressAsync("Enter");
        await Expect(page.Locator("#pagination-records li")).ToHaveTextAsync(["south review 18", "south review 16", "south review 14"]);
        Assert.Equal(expectedPath, new Uri(page.Url).AbsolutePath);
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 2");
        await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("0");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NativeMiddleClickOpensTheSameModeAndLeavesTheOriginalPageAlone(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser != "webkit", "Playwright WebKit does not open a new tab on native middle-click; ordinary link navigation is tested separately.");
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?links=1&site=south&sort=desc");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator next = pager.GetByRole(AriaRole.Link, new() { Name = "Next page" });
        string origin = page.Url;
        IPage tab = await page.Context.RunAndWaitForPageAsync(() => next.ClickAsync(new() { Button = MouseButton.Middle }));
        try
        {
            await Expect(tab.Locator("#pagination-records li")).ToHaveTextAsync(["south review 18", "south review 16", "south review 14"]);
            Assert.Equal($"/{mode.Segment()}/pagination", new Uri(tab.Url).AbsolutePath);
            Assert.Equal(origin, page.Url);
            await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 1");
            await Expect(page.Locator("#pagination-page-requests")).ToHaveTextAsync("0");
        }
        finally
        {
            await tab.CloseAsync();
        }
    }

    // A step that reaches the first or the last page is drawn as text, or disabled, so it cannot keep focus (#267). Focus
    // goes to the current page, and the next Tab goes on from there.
    [Theory]
    [ModeData]
    public async Task AStepThatReachesAnEndGivesFocusToTheCurrentPage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?links=1&page=3");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator current = pager.Locator("[aria-current=page]");

        await pager.GetByRole(AriaRole.Link, new() { Name = "Next page" }).PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 4");
        await Expect(current).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(pager.GetByRole(AriaRole.Link, new() { Name = "Page 3" })).ToBeFocusedAsync();

        await pager.GetByRole(AriaRole.Link, new() { Name = "Page 2" }).PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 2");
        await pager.GetByRole(AriaRole.Link, new() { Name = "Previous page" }).PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 1");
        await Expect(current).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AStepButtonThatReachesAnEndGivesFocusToTheCurrentPage(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?page=3");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator current = pager.Locator("[aria-current=page]");
        ILocator next = pager.GetByRole(AriaRole.Button, new() { Name = "Next page" });

        await next.PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 4");
        await Expect(next).ToBeDisabledAsync();
        await Expect(current).ToBeFocusedAsync();

        await pager.GetByRole(AriaRole.Button, new() { Name = "Page 2" }).PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 2");
        await pager.GetByRole(AriaRole.Button, new() { Name = "Previous page" }).PressAsync("Enter");
        await Expect(current).ToHaveAccessibleNameAsync("Page 1");
        await Expect(current).ToBeFocusedAsync();
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task StaleAddressReturnsTheLastAvailableRecordsAndAnUnavailableNextStep(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination?page=2147483647&size=10");
        IPage page = sample.Page;
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        await Expect(page.Locator("#pagination-records li")).ToHaveTextAsync(["north review 22", "north review 24"]);
        await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 2");
        await Expect(pager.Locator(".fl-pagination__range")).ToHaveTextAsync("11 to 12 of 12");
        ILocator next = pager.GetByRole(AriaRole.Link, new() { Name = "Next page" });
        await Expect(next).ToHaveAttributeAsync("aria-disabled", "true");
        Assert.Null(await next.GetAttributeAsync("href"));
        ILocator empty = page.GetByRole(AriaRole.Navigation, new() { Name = "Empty example" });
        await Expect(empty.Locator("[aria-current], a[href]")).ToHaveCountAsync(0);
        await Expect(empty.Locator("button:disabled")).ToHaveCountAsync(2);
        await Expect(empty.Locator(".fl-pagination__range")).ToHaveTextAsync("No items");
    }
}
