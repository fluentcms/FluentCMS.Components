using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class FileDropZonePrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveZonesKeepTheirMarkupIdsAndNames(RenderMode mode)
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
        ILocator main = page.Locator($"main[data-render-mode='{mode.Segment()}']");
        try
        {
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/file-drop-zone?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            // The prerender of an interactive mode is already the area, never the plain input of static rendering.
            await Expect(page.Locator("main .fl-file-drop-zone > input")).ToHaveCountAsync(0);
            await Expect(page.Locator("#fdz-attachments")).ToHaveAccessibleNameAsync("Attachments");
            await Expect(page.Locator(".fl-file-drop-zone:has(#fdz-statuses) .fl-file-drop-zone__file")).ToHaveCountAsync(6);
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const zones = root => [...root.querySelectorAll('.fl-file-drop-zone')];
                  const capture = root => zones(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    // The framework marks the input of an interactive InputFile with an attribute of its own.
                    for (const node of copy.querySelectorAll('*')) {
                      for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    }
                    // The gallery sets this one on a cell of the state table, as the script of the library would.
                    copy.querySelector('.fl-file-drop-zone__area')?.removeAttribute('data-fl-dragover');
                    const field = el.closest('.fl-field');
                    const label = field?.querySelector('label');
                    return JSON.stringify([copy.outerHTML.replace(/>\s+</g, '><'), label?.htmlFor, label?.textContent]);
                  });
                  const old = zones(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveZones = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: old.every(el => !el.isConnected), markup: capture(interactive)});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return capture(main);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        Assert.Equal(10, before.Length);
        Assert.Contains(before, html => html.Contains("id=\\\"fdz-attachments\\\"", StringComparison.Ordinal) && html.Contains("name=\\\"attachments\\\"", StringComparison.Ordinal));
        Assert.Contains(before, html => html.Contains("id=\\\"fdz-contract\\\"", StringComparison.Ordinal) && html.Contains("aria-invalid=\\\"true\\\"", StringComparison.Ordinal));
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveZones).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveZones).markup"));
        await FieldIdentity.AssertAsync(page);
    }
}
