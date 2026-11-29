using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class FeedbackPrerenderTests(GalleryFixture gallery)
{
    // The first interactive markup of each page's components must be the prerendered markup it replaced, ids included.
    // The one declared difference is the callback close button of an alert, which only an interactive page can draw.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["alert", "empty-state", "progress"])]
    public async Task FirstInteractiveMarkupMatchesThePrerenderItReplaced(RenderMode mode, string path)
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

        const string Parts = "main .fl-alert:not(#alert-callback), main .fl-empty-state, main progress.fl-progress, main .fl-cluster:has(> progress)";
        string[] before;
        try
        {
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/{path}");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main h1")).ToBeAttachedAsync();

            if (path == "alert")
            {
                Assert.Equal(0, await page.Locator("#alert-callback button").CountAsync());
            }

            before = await page.EvaluateAsync<string[]>("""
                selector => {
                  const parts = () => [...document.querySelectorAll(selector)];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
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
                """, Parts);
            Assert.NotEmpty(before);
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveParts).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveParts).markup");
        Assert.Equal(before, after);
        if (path == "alert")
        {
            await Expect(page.Locator("#alert-callback button.fl-alert__close")).ToHaveCountAsync(1);
        }
    }
}
