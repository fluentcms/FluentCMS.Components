using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class SortableListPrerenderTests(GalleryFixture gallery)
{
    // A page that will be interactive is prerendered as the list it becomes, with its handles and plain buttons, and
    // not as the submit buttons of static rendering: the ids of the help and of the status are the same before and
    // after. The script writes nothing on a list at rest, so nothing is left out of the comparison.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveListsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/sortable-list");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main ol.fl-sortable-list")).ToHaveCountAsync(10);
            await Expect(page.Locator("#sortable-state-disabled .fl-sortable-list__handle")).ToBeAttachedAsync();
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const trees = () => [...document.querySelectorAll('main ol.fl-sortable-list, main ol.fl-sortable-list ~ p.fl-visually-hidden')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // Blazor sets the value of an input as a property after takeover.
                    const inputs = el.querySelectorAll('input:not([type=hidden])');
                    copy.querySelectorAll('input:not([type=hidden])').forEach((input, i) => input.setAttribute('value', inputs[i].value));
                    // A button of the page that needs .NET is disabled until the page is interactive, which is the page's doing.
                    if (copy.matches('button[id]')) copy.removeAttribute('disabled');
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
                    window.firstInteractive = {replaced: nodes.every(el => !el.isConnected), markup: snapshot(trees())};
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
        await page.WaitForFunctionAsync("() => !!window.firstInteractive", null, new() { Timeout = 10_000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractive.replaced"));
        string[] after = await page.EvaluateAsync<string[]>("() => window.firstInteractive.markup");
        Assert.Equal(29, before.Length);
        Assert.Contains(before, markup => markup.Contains("id=\"sortable-columns\"", StringComparison.Ordinal)
            && markup.Contains("aria-describedby=\"sortable-columns-help\"", StringComparison.Ordinal)
            && markup.Contains("data-fl-sortable-item=\"status\"", StringComparison.Ordinal)
            && !markup.Contains("type=\"submit\"", StringComparison.Ordinal));
        Assert.Contains(before, markup => markup.Contains("id=\"sortable-columns-status\"", StringComparison.Ordinal));
        Assert.Equal(before, after);
    }
}
