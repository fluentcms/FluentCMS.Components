using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class DataPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["badge", "tag", "avatar"])]
    public async Task FirstInteractiveTreesMatchThePrerenderTheyReplaced(RenderMode mode, string page)
    {
        string parts = $"main .fl-{page}";
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage browser = sample.Page;
        var intercepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await browser.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            intercepted.TrySetResult();
            await resume.Task;
            await route.ContinueAsync();
        });

        string[] before;
        try
        {
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/{page}");
            Assert.True((await browser.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(browser.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(browser.Locator(parts).First).ToBeAttachedAsync();

            before = await browser.EvaluateAsync<string[]>("""
                selector => {
                  const parts = () => [...document.querySelectorAll(selector)];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor adds one framework-owned marker attribute (_bl_*) to an element whose reference is captured.
                    // Remove exactly those; every other attribute is compared as it is.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) {
                      for (const name of node.getAttributeNames()) {
                        if (/^_bl_/.test(name)) node.removeAttribute(name);
                      }
                    }
                    // Strip only Blazor's <!--!--> comment nodes, never text or attribute values.
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = parts();
                  const oldElements = original.flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveParts = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      if (!document.querySelector('main[data-interactive="true"]')) return;
                      observer.disconnect();
                      resolve({replaced: oldElements.every(el => !el.isConnected), markup: snapshot(parts())});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return snapshot(original);
                }
                """, parts);
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(browser.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await browser.EvaluateAsync<bool>("async () => (await window.firstInteractiveParts).replaced"));
        string[] after = await browser.EvaluateAsync<string[]>("async () => (await window.firstInteractiveParts).markup");
        Assert.NotEmpty(before);
        Assert.Equal(before, after);
    }
}
