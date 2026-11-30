using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SelectPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveSelectsKeepTheirIdsOptionsAndLiveSelection(RenderMode mode)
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
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/select?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#select-locale option[selected]")).ToHaveAttributeAsync("value", "en");
            await Expect(page.Locator("#select-city")).ToHaveValueAsync("lisbon");
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const controls = root => [...root.querySelectorAll('.fl-select')];
                  const capture = root => controls(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    const select = copy.querySelector('select');
                    select.removeAttribute('value');
                    select.setAttribute('data-live-value', el.querySelector('select').value);
                    const field = el.closest('.fl-field');
                    const label = field?.querySelector('label');
                    return JSON.stringify([copy.outerHTML, label?.htmlFor, label?.textContent]);
                  });
                  const old = controls(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveSelects = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: old.every(el => !el.isConnected), markup: capture(interactive)});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return capture(main);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        Assert.Equal(11, before.Length);
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveSelects).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveSelects).markup"));
        await FieldIdentity.AssertAsync(page);
    }
}
