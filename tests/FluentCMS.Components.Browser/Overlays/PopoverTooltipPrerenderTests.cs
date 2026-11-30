using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class PopoverTooltipPrerenderTests(GalleryFixture gallery)
{
    // Every popover and tooltip, and every control that names one, with the ids that tie them together.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm, Pages = ["popover", "tooltip"])]
    public async Task FirstInteractivePanelsAndTheirControlsMatchThePrerenderTheyReplaced(RenderMode mode, string path)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/{path}");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main #contract")).ToBeAttachedAsync();
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const parts = () => [...document.querySelectorAll('main :is(.fl-popover, .fl-tooltip, [popovertarget], [interestfor], [aria-describedby])')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // Blazor sets the values of the host's inputs as properties after takeover.
                    const inputs = el.querySelectorAll('input');
                    copy.querySelectorAll('input').forEach((input, i) => {
                      input.setAttribute('value', inputs[i].value);
                      input.toggleAttribute('checked', inputs[i].checked);
                    });
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      // The script of the library gives a popover button its expanded state, and the gallery
                      // disables what needs .NET until the page is interactive.
                      parent.removeAttribute('aria-expanded');
                      parent.removeAttribute('disabled');
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = parts();
                  const nodes = original.flatMap(el => [el, ...el.querySelectorAll('*')]);
                  const observer = new MutationObserver(() => {
                    if (!document.querySelector('main[data-interactive="true"]')) return;
                    observer.disconnect();
                    window.firstInteractiveParts = {replaced: nodes.every(el => !el.isConnected), markup: snapshot(parts())};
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
        await page.WaitForFunctionAsync("() => !!window.firstInteractiveParts", null, new() { Timeout = 10_000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveParts.replaced"));
        string[] after = await page.EvaluateAsync<string[]>("() => window.firstInteractiveParts.markup");
        Assert.True(before.Length >= 12, $"Only {before.Length} parts were found on /{path}.");
        Assert.Equal(before, after);
    }
}
