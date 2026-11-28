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

        await keys.StartAtTopAsync();
        await keys.TabToAsync($"#tag-2 {Remove}", maxPresses: 150);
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
    public async Task StaticRenderingDoesNotPretendTheCallbackRemovesAnything(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"#tag-2 {Remove}", maxPresses: 150);
        await keys.PressAsync("Enter");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#tag-list > li")).ToHaveCountAsync(4);
        await keys.AssertFocusAsync($"#tag-2 {Remove}");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptRemovalPostsTheFormAndTheResultDocumentLacksTheTag(RenderMode mode)
    {
        foreach ((string key, string label, string[] left) in new[]
        {
            ("Enter", "Finance", new[] { "Design", "Marketing" }),
            ("Space", "Design", new[] { "Finance", "Marketing" }),
        })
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

            ILocator list = page.Locator("#tag-form-list > li");
            await Expect(list).ToHaveCountAsync(3);
            KeyboardDriver keys = page.Keys();
            await keys.StartAtTopAsync();
            await keys.TabToAsync($"#tag-form-list button[aria-label='Remove {label}']", maxPresses: 150);
            Assert.Empty(documents);
            IResponse response = await page.RunAndWaitForResponseAsync(
                () => keys.PressAsync(key),
                res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);

            Assert.True(response.Ok);
            Assert.Equal("GET", response.Request.Method);
            Assert.Equal(response.Url, Assert.Single(documents));
            var query = HttpUtility.ParseQueryString(new Uri(response.Url).Query);
            Assert.Equal(label, query["tag-remove"]);
            Assert.Equal("dark", query["theme"]);
            Assert.Equal("compact", query["density"]);
            Assert.Equal("rtl", query["dir"]);
            await Expect(list).ToHaveCountAsync(2);
            Assert.Equal(left, await page.Locator("#tag-form-list .fl-tag__label").AllTextContentsAsync());
            await Expect(page.Locator("#tag-form-result")).ToContainTextAsync($"tag-remove={label}");
        }
    }

    [Theory]
    [ModeData]
    public async Task EveryRemoveButtonHasAUniqueValueNameAndADisabledOneIsNotATabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tag");
        IPage page = sample.Page;
        await Expect(page.Locator("main [data-level=static]")).ToBeVisibleAsync();
        string[] names = await page.Locator($"#tag-list {Remove}").EvaluateAllAsync<string[]>("buttons => buttons.map(b => b.getAttribute('aria-label'))");
        Assert.Equal(["Remove Ada", "Remove Jonas", "Remove Priya", "Remove Elena"], names);
        Assert.Equal(0, await page.Locator($"main .fl-tag {Remove}").EvaluateAllAsync<int>("buttons => buttons.filter(b => !b.getAttribute('aria-label')?.trim()).length"));
        await Expect(page.Locator($"#tag-disabled {Remove}")).ToBeDisabledAsync();
        await Expect(page.Locator("#tag-plain button")).ToHaveCountAsync(0);

        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#tag-removable .fl-tag__remove", maxPresses: 150);
        await keys.TabAsync();
        // The next stop after "Design" is the one after the disabled tag's button, not that button.
        Assert.False(await page.EvaluateAsync<bool>("() => !!document.activeElement?.closest('#tag-disabled')"));
    }
}