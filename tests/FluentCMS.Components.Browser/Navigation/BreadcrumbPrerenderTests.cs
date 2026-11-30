using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Navigation;

public sealed class BreadcrumbPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveBreadcrumbsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/breadcrumb");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#breadcrumb-long")).ToBeAttachedAsync();

            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const trails = () => [...document.querySelectorAll('main nav.fl-breadcrumb')];
                  // The script owns the state of a trail; what the components own is everything else.
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    for (const nav of [copy, ...copy.querySelectorAll('nav')]) {
                      if (nav.hasAttribute('data-fl-breadcrumb')) nav.setAttribute('data-fl-breadcrumb', '');
                    }
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = trails();
                  const oldElements = original.flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveTrails = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      if (!document.querySelector('main[data-interactive="true"]')) return;
                      observer.disconnect();
                      resolve({replaced: oldElements.every(el => !el.isConnected), markup: snapshot(trails())});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return snapshot(original);
                }
                """);
            Assert.NotEmpty(before);
            // The components render no ids of their own, so there is none to differ at takeover.
            Assert.Equal(0, await page.Locator("main nav.fl-breadcrumb [id]").CountAsync());
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveTrails).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveTrails).markup");
        Assert.Equal(before, after);
        // Once the script has run, every trail with a button is in a state of the script's.
        await Expect(page.Locator("#breadcrumb-long[data-fl-breadcrumb='collapsed']")).ToHaveCountAsync(1);
    }
}
