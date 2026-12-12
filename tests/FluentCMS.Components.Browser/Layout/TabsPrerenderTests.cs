using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class TabsPrerenderTests(GalleryFixture gallery)
{
    // The server renders the same tabs before and after the page becomes interactive, ids included. The script
    // then adds role, aria-selected, tabindex, hidden and the panel's name to whichever nodes are in the page; those are left out
    // of the comparison and checked on the interactive nodes instead.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveTabsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/tabs?dir=rtl&density=compact");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#tabs-bound div.fl-tabs__panel")).ToHaveCountAsync(3);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const sets = root => [...root.querySelectorAll('.fl-tabs')];
                  const scriptOwned = ['role', 'aria-selected', 'tabindex', 'hidden', 'aria-labelledby'];
                  const capture = root => sets(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    // A control's name comes from the server's form mapping, which WebAssembly has not.
                    const mapped = (node, a) => a.name === 'name' && node.matches('input, select, textarea');
                    for (const node of [copy, ...copy.querySelectorAll('*')]) {
                      const keep = [...node.attributes].filter(a => !mapped(node, a) && !(scriptOwned.includes(a.name) && node.matches('.fl-tabs[data-fl-tabs] > *, .fl-tabs[data-fl-tabs] > nav > a'))).map(a => [a.name, a.value]).sort();
                      for (const a of [...node.attributes]) node.removeAttribute(a.name);
                      for (const [name, value] of keep) node.setAttribute(name, value);
                    }
                    return copy.outerHTML;
                  });
                  const old = sets(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveTabs = new Promise(resolve => {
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
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveTabs).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveTabs).markup");
        Assert.True(before.Length > 10);
        Assert.Contains(before, set => set.Contains("id=\"tabs-project__tab-6d656d62657273\"", StringComparison.Ordinal));
        Assert.Contains(before, set => set.Contains("id=\"fl-tabs-sample-icons_", StringComparison.Ordinal));
        Assert.Equal(before, after);

        // The script made the new nodes tabs, from the selection the server rendered.
        await Expect(page.Locator("#tabs-project > nav")).ToHaveAttributeAsync("role", "tablist");
        await Expect(page.Locator("#tabs-project [role='tab'][aria-selected='true']")).ToHaveTextAsync("Overview");
        await Expect(page.Locator("#tabs-project > [role='tabpanel']:not([hidden])")).ToHaveCountAsync(1);
        await Expect(page.Locator("#tabs-bound [role='tab'][aria-selected='true']")).ToHaveTextAsync("Summary");
    }
}
