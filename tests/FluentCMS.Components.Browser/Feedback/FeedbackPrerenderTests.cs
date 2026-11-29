using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class FeedbackPrerenderTests(GalleryFixture gallery)
{
    // The first interactive markup of each page's components must be the prerendered markup it replaced, ids included.
    // The one declared difference is the close button of an alert that calls back into .NET, which only an interactive page can draw:
    // the markup after takeover must equal the prerender plus exactly that button, and the button must then work (AlertTests).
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
                  // The close buttons that exist only once the page is interactive; each is returned whole, never dropped unseen.
                  const callbackClose = ["alert-callback", "alert-urgent-callback"];
                  const snapshot = (els, withoutCallbackClose) => els.map(el => {
                    const copy = el.cloneNode(true);
                    if (withoutCallbackClose && callbackClose.includes(el.id)) {
                      for (const button of copy.querySelectorAll(":scope > .fl-alert__close")) button.remove();
                    }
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
                      resolve({
                        replaced: oldElements.every(el => !el.isConnected),
                        markup: snapshot(parts(), true),
                        full: snapshot(parts(), false),
                        closes: callbackClose.map(id => document.getElementById(id)?.querySelector(":scope > .fl-alert__close")?.outerHTML.replaceAll("<!--!-->", "") ?? null),
                      });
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
            string[] full = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveParts).full");
            string?[] closes = await page.EvaluateAsync<string?[]>("async () => (await window.firstInteractiveParts).closes");
            // Whole difference: one button on each callback alert, named Close, with a hidden icon, and nothing else.
            Assert.Equal(before.Length, full.Length);
            Assert.Equal(2, full.Where((markup, index) => markup != before[index]).Count());
            Assert.All(closes, close =>
            {
                Assert.NotNull(close);
                Assert.StartsWith("<button class=\"fl-alert__close\" type=\"button\" aria-label=\"Close\"><svg ", close);
                Assert.Contains("aria-hidden=\"true\"", close);
                Assert.EndsWith("</svg></button>", close);
            });
            await Expect(page.Locator("#alert-callback button.fl-alert__close, #alert-urgent-callback button.fl-alert__close")).ToHaveCountAsync(2);
        }
    }
}
