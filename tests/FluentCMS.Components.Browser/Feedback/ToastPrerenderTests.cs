using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Feedback;

public sealed class ToastPrerenderTests(GalleryFixture gallery)
{
    // ADR 0001: the prerender of an interactive page draws the empty region, its two lists and its id, and the first
    // interactive render replaces it with the same markup. The script has not run when the first copy is taken, and
    // showing a popover writes no attribute, so nothing is left out of the comparison.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheFirstInteractiveRegionMatchesThePrerenderItReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/toast");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main .fl-toast-region-home")).ToHaveCountAsync(1);
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const trees = () => [...document.querySelectorAll('main .fl-toast-region-home')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = trees();
                  const nodes = original.flatMap(el => [el, ...el.querySelectorAll('*')]);
                  const observer = new MutationObserver(() => {
                    if (!document.querySelector('main[data-interactive="true"]')) return;
                    observer.disconnect();
                    window.firstInteractiveRegion = {replaced: nodes.every(el => !el.isConnected), markup: snapshot(trees())};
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

        await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        await page.WaitForFunctionAsync("() => !!window.firstInteractiveRegion", null, new() { Timeout = 10_000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveRegion.replaced"));
        string[] after = await page.EvaluateAsync<string[]>("() => window.firstInteractiveRegion.markup");
        string markup = Assert.Single(before);
        Assert.Contains("id=\"toast-region\"", markup, StringComparison.Ordinal);
        Assert.Contains("aria-live=\"assertive\"", markup, StringComparison.Ordinal);
        Assert.Contains("aria-live=\"polite\"", markup, StringComparison.Ordinal);
        Assert.DoesNotContain("fl-toast\"", markup, StringComparison.Ordinal);
        Assert.Equal(before, after);

        // The region of the prerender is gone with its place, and the one that replaced it is shown.
        await Expect(page.Locator(".fl-toast-region")).ToHaveCountAsync(1);
        await page.WaitForFunctionAsync("() => document.querySelector('.fl-toast-region-home > .fl-toast-region').matches(':popover-open')");
    }
}
