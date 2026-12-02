using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TablePrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ReplacedTablesKeepAuthoredMarkupAndIdsAndReceiveTheirOwnEnhancement(RenderMode mode)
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
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/table?sort=title%3Aasc%2Cscore%3Adesc");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#table-empty")).ToBeAttachedAsync();
            await Expect(page.Locator("#table-failed-reviews [role=alert] button[type=submit]")).ToBeAttachedAsync();
            await Expect(page.Locator("#table-reviews [data-fl-table-row][tabindex]")).ToHaveCountAsync(0);
            await Expect(page.Locator("#table-reviews thead .fl-checkbox")).ToHaveAttributeAsync("hidden", "");
            before = await page.EvaluateAsync<string[]>("""
                () => {
                  const tables = () => [...document.querySelectorAll('main table[data-fl-table]')];
                  const snapshot = els => els.map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    // The initializer owns the enhanced row tab stops and script-only header control.
                    for (const row of copy.querySelectorAll('tr[data-fl-table-row]')) row.removeAttribute('tabindex');
                    for (const box of copy.querySelectorAll('input[data-fl-table-page]')) box.parentElement.removeAttribute('hidden');
                    // Blazor's checkbox value and checked state become live properties at takeover.
                    const live = el.querySelectorAll('input[type="checkbox"]');
                    copy.querySelectorAll('input[type="checkbox"]').forEach((box, i) => {
                      box.removeAttribute('value');
                      if (box.hasAttribute('name')) box.setAttribute('value', live[i].value);
                      box.removeAttribute('checked');
                      box.toggleAttribute('checked', live[i].checked);
                    });
                    for (const parent of [copy, ...copy.querySelectorAll('*')]) {
                      for (const child of [...parent.childNodes]) {
                        if (child.nodeType === Node.COMMENT_NODE && child.data === '!') child.remove();
                      }
                    }
                    return copy.outerHTML;
                  });
                  const original = tables();
                  const nodes = original.flatMap(table => [table, ...table.querySelectorAll('*')]);
                  const observer = new MutationObserver(() => {
                    if (!document.querySelector('main[data-interactive="true"]')) return;
                    observer.disconnect();
                    window.firstInteractiveTables = {replaced: nodes.every(node => !node.isConnected), markup: snapshot(tables())};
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

        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        await page.WaitForFunctionAsync("() => !!window.firstInteractiveTables", null, new() { Timeout = 10000 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.firstInteractiveTables.replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("() => window.firstInteractiveTables.markup"));
        await Expect(page.Locator("#table-reviews [data-fl-table-row][tabindex='0']")).ToHaveCountAsync(1);
        await Expect(page.Locator("#table-reviews thead input")).ToHaveJSPropertyAsync("indeterminate", true);
        await Expect(page.Locator("#table-failed-reviews [role=alert]")).ToHaveCountAsync(1);
        await Expect(page.Locator("#table-failed-reviews thead input")).ToBeDisabledAsync();
    }
}
