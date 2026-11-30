using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TreePrerenderTests(GalleryFixture gallery)
{
    // A page that will be interactive is prerendered as the tree it becomes, not as the list of links: roles, levels,
    // states and a branch that waits for its load are the same before and after. The script then gives the new nodes
    // their tabindex, which is left out of the comparison and checked on the interactive nodes instead.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveTreesMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/tree?dir=rtl&density=compact");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#tree-pages")).ToBeAttachedAsync();
            await Expect(page.Locator("main ul.fl-tree [tabindex]")).ToHaveCountAsync(0);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  // Each tree and the status region after it.
                  const parts = root => [...root.querySelectorAll('ul.fl-tree, ul.fl-tree + [role="status"]')];
                  const capture = root => parts(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    for (const node of [copy, ...copy.querySelectorAll('*')]) {
                      const keep = [...node.attributes].filter(a => a.name !== 'tabindex').map(a => [a.name, a.value]).sort();
                      for (const a of [...node.attributes]) node.removeAttribute(a.name);
                      for (const [name, value] of keep) node.setAttribute(name, value);
                    }
                    return copy.outerHTML;
                  });
                  const old = parts(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveTrees = new Promise(resolve => {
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
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveTrees).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveTrees).markup");

        // The prerender is the tree: the files with their selection, the shares with a branch that waits, the matrix, the pages.
        Assert.True(before.Length > 18);
        Assert.Contains(before, tree => tree.Contains("id=\"tree-files\"", StringComparison.Ordinal) && tree.Contains("role=\"tree\"", StringComparison.Ordinal)
            && tree.Contains("aria-selected=\"true\"", StringComparison.Ordinal) && tree.Contains("aria-level=\"3\"", StringComparison.Ordinal));
        Assert.Contains(before, tree => tree.Contains("id=\"tree-shares\"", StringComparison.Ordinal) && tree.Contains("aria-busy=\"true\"", StringComparison.Ordinal));
        Assert.Contains(before, tree => tree.Contains("id=\"tree-pages\"", StringComparison.Ordinal) && tree.Contains("aria-current=\"page\"", StringComparison.Ordinal)
            && tree.Contains("href=\"table?density=compact&amp;dir=rtl\"", StringComparison.Ordinal));
        Assert.Contains(before, part => part.Contains("role=\"status\"", StringComparison.Ordinal));
        Assert.Equal(before, after);

        // The script made each new tree one Tab stop, on the selected item or the current page, and the load ran once.
        await Expect(page.Locator("#tree-files [tabindex='0']")).ToHaveAttributeAsync("data-fl-tree-item", "brief");
        await Expect(page.Locator("#tree-pages [tabindex='0']")).ToHaveAttributeAsync("data-fl-tree-item", "tree");
        await Expect(page.Locator("#tree-shares [data-fl-tree-item='reports-answer']")).ToHaveTextAsync("Answer 1.txt");
        await Expect(page.Locator("#tree-loads-started")).ToHaveTextAsync("1");
        Assert.Equal(await page.Locator("main ul.fl-tree[data-fl-tree]").CountAsync(), await page.Locator("main ul.fl-tree [role='treeitem'][tabindex='0']").CountAsync());
    }
}
