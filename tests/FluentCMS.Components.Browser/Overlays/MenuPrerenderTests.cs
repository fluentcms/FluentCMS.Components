using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class MenuPrerenderTests(GalleryFixture gallery)
{
    // The server renders the same menus, split buttons and menu buttons before and after the page becomes interactive,
    // ids included. The script owns aria-expanded on a button and tabindex on an item; those are left out of the
    // comparison and checked on the interactive nodes instead.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["menu", "split-button"])]
    public async Task FirstInteractiveMenusMatchThePrerenderTheyReplaced(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var intercepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            intercepted.TrySetResult();
            await resume.Task;
            await route.ContinueAsync();
        });

        string[] before;
        ILocator main = page.Locator($"main[data-render-mode='{mode.Segment()}']");
        try
        {
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/{path}?dir=rtl&density=compact");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main .fl-menu[popover]").First).ToBeAttachedAsync();
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const parts = root => [...root.querySelectorAll(':is(.fl-menu, .fl-split-button, button[popovertarget]):not(:is(.fl-menu, .fl-split-button) *)')];
                  const capture = root => parts(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    for (const node of [copy, ...copy.querySelectorAll('*')]) {
                      const scriptOwned = name => (name === 'aria-expanded' && node.matches('button[popovertarget]')) || (name === 'tabindex' && node.matches('.fl-menu__item'));
                      const keep = [...node.attributes].filter(a => !scriptOwned(a.name)).map(a => [a.name, a.value]).sort();
                      for (const a of [...node.attributes]) node.removeAttribute(a.name);
                      for (const [name, value] of keep) node.setAttribute(name, value);
                    }
                    return copy.outerHTML;
                  });
                  const old = parts(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveMenus = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({ replaced: old.every(el => !el.isConnected), markup: capture(interactive) });
                    });
                    observer.observe(document.body, { subtree: true, childList: true, attributes: true });
                  });
                  return capture(main);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveMenus).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveMenus).markup");
        Assert.True(before.Length > 10, $"Only {before.Length} parts were compared.");
        if (path == "menu")
        {
            Assert.Contains(before, part => part.Contains("id=\"menu-view__label-436f6c756d6e73\"", StringComparison.Ordinal));
            Assert.Contains(before, part => part.Contains("role=\"menuitemradio\"", StringComparison.Ordinal));
        }
        else
        {
            // Generated ids: the matrix holds twelve split buttons with one toggle label.
            Assert.Contains(before, part => part.Contains("id=\"fl-split-button-more-actions_", StringComparison.Ordinal) && part.Contains("_12\"", StringComparison.Ordinal));
            Assert.Contains(before, part => part.Contains("id=\"split-save__menu\"", StringComparison.Ordinal));
        }
        Assert.Equal(before, after);

        // The script made the new nodes its own: every button that opens a menu says that the menu is closed.
        ILocator openers = page.Locator("main button[popovertarget]:not(:disabled)");
        await Expect(page.Locator("main button[popovertarget]:not(:disabled):not([aria-expanded='false'])")).ToHaveCountAsync(0);
        Assert.True(await openers.CountAsync() > 5);
    }
}
