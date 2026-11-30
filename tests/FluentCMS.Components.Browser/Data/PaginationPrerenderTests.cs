using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class PaginationPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractivePagersMatchTheirReplacedPrerender(RenderMode mode)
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
        try
        {
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/pagination?size=5&page=2");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#pagination-boundaries nav")).ToHaveCountAsync(3);
            await Expect(page.Locator("#review-pages select")).ToHaveValueAsync("5");
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const pagers = () => [...document.querySelectorAll('main nav.fl-pagination')];
                  const snapshot = elements => elements.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const selects = el.querySelectorAll('select');
                    // Blazor promotes select.value to a property. Compare the live choice and every option instead.
                    copy.querySelectorAll('select').forEach((select, i) => {
                      select.removeAttribute('value');
                      for (const option of select.options) option.toggleAttribute('selected', option.value === selects[i].value);
                    });
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = pagers();
                  const nodes = original.flatMap(el => [el, ...el.querySelectorAll('*')]);
                  const observer = new MutationObserver(() => {
                    if (!document.querySelector('main[data-interactive="true"]')) return;
                    observer.disconnect();
                    window.firstInteractivePagers = { replaced: nodes.every(node => !node.isConnected), markup: snapshot(pagers()) };
                  });
                  observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  return snapshot(original);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        await page.WaitForFunctionAsync("() => !!window.firstInteractivePagers", null, new() { Timeout = 10000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractivePagers.replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("() => window.firstInteractivePagers.markup"));
        await Expect(page.Locator("#review-pages select")).ToHaveValueAsync("5");
    }
}
