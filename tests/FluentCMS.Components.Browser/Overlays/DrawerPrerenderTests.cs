using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class DrawerPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveDrawersAndTheirButtonsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/drawer");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main dialog.fl-drawer")).ToHaveCountAsync(8);
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  // The drawers and the buttons that name them.
                  const trees = () => [...document.querySelectorAll('main dialog.fl-drawer, main button[commandfor]')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // The gallery disables the controls in these drawers until .NET runs; the parts around them are the drawer's.
                    if (['drawer-bound', 'drawer-entry', 'drawer-post'].includes(copy.id)) {
                      for (const part of copy.querySelectorAll(':scope > .fl-drawer__body, :scope > .fl-drawer__footer')) part.replaceChildren();
                    }
                    // Blazor sets the host's input values as properties after takeover.
                    const inputs = el.querySelectorAll('input');
                    copy.querySelectorAll('input').forEach((input, i) => input.setAttribute('value', inputs[i].value));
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
                    window.firstInteractiveDrawers = {replaced: nodes.every(el => !el.isConnected), markup: snapshot(trees())};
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
        await page.WaitForFunctionAsync("() => !!window.firstInteractiveDrawers", null, new() { Timeout = 10_000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveDrawers.replaced"));
        string[] after = await page.EvaluateAsync<string[]>("() => window.firstInteractiveDrawers.markup");
        Assert.Equal(before, after);
        Assert.Contains(after, markup => markup.Contains("id=\"drawer-edit-title\"", StringComparison.Ordinal));
        Assert.Contains(after, markup => markup.Contains("data-fl-overlay-open=\"0:0\"", StringComparison.Ordinal));
    }
}
