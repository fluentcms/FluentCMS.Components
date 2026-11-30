using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Overlays;

public sealed class DialogPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveDialogsMatchThePrerenderTheyReplaced(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/dialog");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator($"main[data-render-mode='{mode.Segment()}']")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("main dialog.fl-dialog")).ToHaveCountAsync(9);
            await Expect(page.Locator("#dialog-terms-accept")).ToBeAttachedAsync();
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const trees = () => [...document.querySelectorAll('main dialog.fl-dialog, main button[commandfor]:not(dialog *)')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // Blazor sets the host's input values and checked states as properties after takeover.
                    const inputs = el.querySelectorAll('input:not([type=hidden])');
                    copy.querySelectorAll('input:not([type=hidden])').forEach((input, i) => {
                      input.setAttribute('value', inputs[i].value);
                      input.toggleAttribute('checked', inputs[i].checked);
                    });
                    // The hidden fields, the action and the post method of a form are the framework's, for a post
                    // with no circuit. A control of the page that needs .NET is disabled until the page is
                    // interactive, which is the page's doing and not the dialog's.
                    copy.querySelectorAll('input[type=hidden]').forEach(input => input.remove());
                    copy.querySelectorAll('form').forEach(form => {
                      form.removeAttribute('action');
                      if (form.getAttribute('method') === 'post') form.removeAttribute('method');
                    });
                    copy.querySelectorAll('[disabled]').forEach(control => control.removeAttribute('disabled'));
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
                    window.firstInteractiveDialogs = {replaced: nodes.every(el => !el.isConnected), markup: snapshot(trees())};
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
        await page.WaitForFunctionAsync("() => !!window.firstInteractiveDialogs", null, new() { Timeout = 10_000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveDialogs.replaced"));
        string[] after = await page.EvaluateAsync<string[]>("() => window.firstInteractiveDialogs.markup");
        Assert.Equal(17, before.Length);
        Assert.Contains(before, markup => markup.Contains("id=\"dialog-delete-title\"", StringComparison.Ordinal)
            && markup.Contains("aria-describedby=\"dialog-delete-description\"", StringComparison.Ordinal));
        Assert.Equal(before, after);
    }
}
