using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class FeedbackPrerenderTests(GalleryFixture gallery)
{
    // ADR 0001: the markup of the first interactive render is the markup that was prerendered, ids included. There is no
    // accepted difference. The snapshot is taken in the first mutation callback after the prerendered nodes were replaced,
    // before anything else the page does. An alert that calls back into .NET then gains its close button in a later render,
    // on the very node that the first render made, and that button must work (AlertTests).
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["alert", "empty-state", "progress"])]
    public Task FirstInteractiveMarkupIsExactlyThePrerenderItReplaced(RenderMode mode, string path) =>
        AssertFirstInteractiveAsync(mode, path, new GalleryOptions());

    // The figure of a progress bar is text in a culture. The gallery names its culture for the server and for the client, so
    // a browser in another language changes nothing in the markup: the text a user reads is not different after takeover.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["progress"])]
    public async Task FirstInteractiveMarkupDoesNotDependOnTheLanguageOfTheBrowser(RenderMode mode, string path)
    {
        foreach (string locale in new[] { "fr-FR", "de-DE", "tr-TR" })
        {
            await AssertFirstInteractiveAsync(mode, path, new GalleryOptions { Locale = locale });
        }
    }

    private async Task AssertFirstInteractiveAsync(RenderMode mode, string path, GalleryOptions options)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("", options);
        IPage page = sample.Page;
        var intercepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            intercepted.TrySetResult();
            await resume.Task;
            await route.ContinueAsync();
        });

        const string Parts = "main .fl-alert, main .fl-empty-state, main progress.fl-progress, main .fl-cluster:has(> progress), main [id^=alert-live]";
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
                Assert.Equal(0, await page.Locator("#alert-callback button, #alert-urgent-callback button").CountAsync());
            }

            before = await page.EvaluateAsync<string[]>("""
                selector => {
                  const parts = () => [...document.querySelectorAll(selector)];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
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
                      // The first callback in which every prerendered node has been replaced is the first interactive render.
                      if (!oldElements.every(el => !el.isConnected)) return;
                      observer.disconnect();
                      const nodes = parts();
                      window.firstInteractiveNodes = nodes;
                      resolve({markup: snapshot(nodes), count: nodes.length});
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
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveParts).markup");
        Assert.Equal(before, after);

        // The components of the first interactive render are the components that stay: nothing was replaced again.
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveNodes.every(el => el.isConnected)"));
        Assert.Equal(0, await page.Locator("main nav.fl-breadcrumb [id]").CountAsync());
        if (path == "alert")
        {
            // The action that only a live page can offer arrives later, on the same nodes, and is then named and usable.
            await Expect(page.Locator("#alert-callback > button.fl-alert__close, #alert-urgent-callback > button.fl-alert__close")).ToHaveCountAsync(2);
            Assert.True(await page.EvaluateAsync<bool>("""
                () => ['alert-callback', 'alert-urgent-callback'].every(id => {
                  const alert = document.getElementById(id);
                  const button = alert.querySelector(':scope > .fl-alert__close');
                  return window.firstInteractiveNodes.includes(alert) && button.getAttribute('aria-label') === 'Close'
                    && button.type === 'button' && button.querySelector('svg')?.getAttribute('aria-hidden') === 'true';
                })
                """));
            await Expect(page.Locator("#alert-callback > button.fl-alert__close")).ToHaveAccessibleNameAsync("Close");
        }
    }
}
