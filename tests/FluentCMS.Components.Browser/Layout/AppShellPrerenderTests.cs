using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class AppShellPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveShellMarkupAndIdsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/app-shell");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"#shell[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#shell-main")).ToBeAttachedAsync();

            before = await page.EvaluateAsync<string[]>("""
                () => {
                  // The parts of the shell. The shell itself carries the instrumentation of the gallery, which changes.
                  const parts = () => [...document.querySelectorAll('#shell > *')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // The page in the main region has its own rules (the gallery focuses its title); the region is the shell's.
                    if (copy.localName === 'main') copy.replaceChildren();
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
                  window.firstInteractiveShell = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      if (!document.querySelector('#shell[data-interactive="true"]')) return;
                      observer.disconnect();
                      resolve({replaced: oldElements.every(el => !el.isConnected), markup: snapshot(parts())});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return snapshot(original);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        await Expect(page.Locator($"#shell[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveShell).replaced"));
        string[] after = await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveShell).markup");
        Assert.Equal(before, after);
    }
}
