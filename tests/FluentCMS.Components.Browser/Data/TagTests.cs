using System.Collections.Concurrent;
using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TagTests(GalleryFixture gallery)
{
    private const string Remove = ".fl-tag__remove";

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task EnterAndSpaceRemoveTheIntendedTagAndTheHostMovesFocusToNextPreviousThenAdd(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator tags = page.Locator("#tag-list > li.fl-tag");
        await Expect(tags).ToHaveCountAsync(4);
        await Expect(page.Locator("#tag-focus-static-note")).ToHaveCountAsync(0);

        await TabStart.BeforeAsync(page, "#tag-list");
        await keys.TabToAsync($"#tag-2 {Remove}", maxPresses: 25);
        await keys.AssertFocusNameAsync("Remove Jonas");

        // Next: removing a tag in the middle focuses the tag that took its place.
        await keys.PressAsync("Enter");
        await Expect(tags).ToHaveCountAsync(3);
        await Expect(page.Locator("#tag-2")).ToHaveCountAsync(0);
        await keys.AssertFocusAsync($"#tag-3 {Remove}");
        await keys.AssertFocusNameAsync("Remove Priya");
        await Expect(page.Locator("#tag-status")).ToHaveTextAsync("Jonas removed. 3 left.");

        // Previous: removing the last tag focuses the one before it. Space is the other native key.
        await keys.TabAsync();
        await keys.AssertFocusAsync($"#tag-4 {Remove}");
        await keys.PressAsync("Space");
        await Expect(tags).ToHaveCountAsync(2);
        await keys.AssertFocusAsync($"#tag-3 {Remove}");

        await keys.PressAsync("Enter");
        await keys.AssertFocusAsync($"#tag-1 {Remove}");
        await keys.PressAsync("Space");
        await Expect(tags).ToHaveCountAsync(0);
        // Add: with nothing left, the control that adds tags owns focus.
        await keys.AssertFocusAsync("#tag-add");

        await keys.PressAsync("Enter");
        await Expect(tags).ToHaveCountAsync(1);
        await Expect(page.Locator("#tag-5")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheStaticRouteOffersNoCallbackDemoAndPointsToTheInteractiveRoutes(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag", new GalleryOptions { Theme = "dark" });
        IPage page = sample.Page;
        await Expect(page.Locator("#tag-focus-static-note")).ToBeVisibleAsync();
        await Expect(page.Locator("#tag-list")).ToHaveCountAsync(0);
        await Expect(page.Locator("#tag-add")).ToHaveCountAsync(0);

        ILocator server = page.Locator("#tag-focus-static-note a", new() { HasText = "Server" });
        await Expect(server).ToHaveAttributeAsync("href", "../server/tag?theme=dark#remove");
        IResponse response = await Navigate(page, () => server.ClickAsync());
        Assert.Equal("/server/tag", new Uri(response.Url).AbsolutePath);
        await Expect(page.Locator("main[data-render-mode='server'][data-interactive='true']")).ToBeVisibleAsync();
        await Expect(page.Locator("#tag-list > li")).ToHaveCountAsync(4);
        await Expect(page.Locator("#tag-focus-static-note")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptRemovalsPostTheFormAndEachOneAddsToThePreviousOnes(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/tag?theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        var documents = new ConcurrentQueue<string>();
        page.Request += (_, request) =>
        {
            if (request.IsNavigationRequest && request.Frame == page.MainFrame)
            {
                documents.Enqueue(request.Url);
            }
        };

        await Expect(page.Locator("#tag-wrap-list > li")).ToHaveCountAsync(8);
        await Expect(page.Locator("#tag-form-result")).ToContainTextAsync("Nothing removed yet.");
        KeyboardDriver keys = page.Keys();

        // First removal, by Enter: a tag of the variants.
        await TabStart.BeforeAsync(page, "#tag-variant-design");
        await keys.TabToAsync($"#tag-variant-finance {Remove}", maxPresses: 25);
        Assert.Empty(documents);
        IResponse first = await Navigate(page, () => keys.PressAsync("Enter"));
        var query = HttpUtility.ParseQueryString(new Uri(first.Url).Query);
        Assert.Equal("variant:Finance", query["tag-remove"]);
        Assert.Null(query["tag-removed"]);
        Assert.Equal("dark", query["theme"]);
        Assert.Equal("compact", query["density"]);
        Assert.Equal("rtl", query["dir"]);
        await Expect(page.Locator("#tag-variant-finance")).ToHaveCountAsync(0);
        await Expect(page.Locator("#tag-variant-design")).ToHaveCountAsync(1);
        await Expect(page.Locator("#tag-form-result")).ToContainTextAsync("variant:Finance");

        // Second removal, by Space, in the document that came back: the first stays removed.
        await TabStart.BeforeAsync(page, "#tag-wrap-list");
        await keys.TabToAsync("#tag-wrap-list button[aria-label='Remove Europe']", maxPresses: 25);
        IResponse second = await Navigate(page, () => keys.PressAsync("Space"));
        query = HttpUtility.ParseQueryString(new Uri(second.Url).Query);
        Assert.Equal("wrap:Europe", query["tag-remove"]);
        Assert.Equal(["variant:Finance"], query.GetValues("tag-removed")!);
        Assert.Equal("rtl", query["dir"]);
        await Expect(page.Locator("#tag-variant-finance")).ToHaveCountAsync(0);
        await Expect(page.Locator("#tag-wrap-list > li")).ToHaveCountAsync(7);
        Assert.DoesNotContain("Europe", await page.Locator("#tag-wrap-list .fl-tag__label").AllTextContentsAsync());
        await Expect(page.Locator("#tag-form-result")).ToContainTextAsync("variant:Finance, wrap:Europe");

        // A third one: both earlier removals are still in effect.
        await TabStart.BeforeAsync(page, "#tag-variant-design");
        await keys.TabToAsync($"#tag-variant-mail {Remove}", maxPresses: 25);
        IResponse third = await Navigate(page, () => keys.PressAsync("Enter"));
        query = HttpUtility.ParseQueryString(new Uri(third.Url).Query);
        Assert.Equal("variant:ada@example.com", query["tag-remove"]);
        Assert.Equal(["variant:Finance", "wrap:Europe"], query.GetValues("tag-removed")!);
        await Expect(page.Locator("#tag-variant-finance, #tag-variant-mail")).ToHaveCountAsync(0);
        await Expect(page.Locator("#tag-wrap-list > li")).ToHaveCountAsync(7);

        // The link starts over.
        await TabStart.BeforeAsync(page, "#tag-form-result");
        await keys.TabToAsync("#tag-restore", maxPresses: 25);
        IResponse restored = await Navigate(page, () => keys.PressAsync("Enter"));
        Assert.Null(HttpUtility.ParseQueryString(new Uri(restored.Url).Query)["tag-removed"]);
        await Expect(page.Locator("#tag-variant-finance")).ToHaveCountAsync(1);
        await Expect(page.Locator("#tag-wrap-list > li")).ToHaveCountAsync(8);
        Assert.Equal(4, documents.Count);
    }

    [Theory]
    [ModeData]
    public async Task EveryOperableRemoveButtonHasAValueNameAndADisabledOneIsNotATabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=static]")).ToBeVisibleAsync();
        string[] names = await page.Locator($"main .fl-tag {Remove}").EvaluateAllAsync<string[]>(
            "buttons => buttons.filter(b => !b.closest('#tag-states-pictures')).map(b => b.getAttribute('aria-label'))");
        Assert.NotEmpty(names);
        Assert.All(names, name => Assert.StartsWith("Remove ", name));
        Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name["Remove ".Length..])));
        if (mode.IsInteractive())
        {
            Assert.Equal(["Remove Ada", "Remove Jonas", "Remove Priya", "Remove Elena"],
                await page.Locator($"#tag-list {Remove}").EvaluateAllAsync<string[]>("buttons => buttons.map(b => b.getAttribute('aria-label'))"));
        }

        await Expect(page.Locator($"#tag-disabled {Remove}")).ToBeDisabledAsync();
        await Expect(page.Locator("#tag-plain button")).ToHaveCountAsync(0);
        await Expect(page.Locator("#tag-icon button")).ToHaveCountAsync(0);

        KeyboardDriver keys = page.Keys();
        await TabStart.BeforeAsync(page, "#tag-variant-design");
        await keys.TabToAsync($"#tag-variant-mail {Remove}", maxPresses: 25);
        await keys.TabAsync();
        // The next stop is past the disabled tag's button, not that button.
        Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#tag-disabled')"));
    }

    private static async Task<IResponse> Navigate(IPage page, Func<Task> action)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            action,
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("document", response.Request.ResourceType);
        return response;
    }
}
