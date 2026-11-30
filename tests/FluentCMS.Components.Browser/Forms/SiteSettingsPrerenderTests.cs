using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SiteSettingsPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveScreenKeepsTheSettingsControlsAndNames(RenderMode mode)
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
        ILocator main = page.Locator($"#screen[data-render-mode='{mode.Segment()}']");
        try
        {
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/settings?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#settings-delete-open")).ToBeAttachedAsync();
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const parts = root => [...root.querySelectorAll('.gallery-screen-band .fl-page-header, .gallery-settings .fl-card')];
                  const capture = root => parts(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    const originals = [...el.querySelectorAll('input, textarea, select')];
                    [...copy.querySelectorAll('input, textarea, select')].forEach((input, i) => {
                      input.removeAttribute('value');
                      input.setAttribute('data-live-value', originals[i].value);
                      if (input.localName === 'textarea') input.textContent = '';
                      if (input.type === 'checkbox' || input.type === 'radio') {
                        input.removeAttribute('checked');
                        input.setAttribute('data-live-checked', originals[i].checked);
                      }
                      // InputNumber and InputFile capture the framework ElementReference only in interactive mode.
                      if (input.type === 'number' || input.type === 'file') {
                        for (const attr of [...input.attributes]) if (attr.name.startsWith('_bl_')) input.removeAttribute(attr.name);
                      }
                    });
                    for (const node of [copy, ...copy.querySelectorAll('*')]) {
                      const attributes = [...node.attributes].map(a => [a.name, a.value]).sort();
                      for (const [name] of attributes) node.removeAttribute(name);
                      for (const [name, value] of attributes) node.setAttribute(name, value);
                    }
                    return copy.outerHTML;
                  });
                  const before = parts(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstSettings = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('#screen[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: before.every(el => !el.isConnected), markup: capture(interactive)});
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

        Assert.Equal(6, before.Length);
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstSettings).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstSettings).markup"));
        await Expect(page.Locator("#settings-unsaved")).ToHaveCountAsync(0);
        await Expect(page.Locator("#set-date-style input[name='Settings.DateFormat']")).ToHaveCountAsync(4);
        await Expect(page.Locator("#set-date-style input[value=written]")).ToBeCheckedAsync();
        await Expect(page.Locator("#set-signup input[name='Settings.Signup']")).ToHaveCountAsync(3);
        await Expect(page.Locator("#set-signup input[value=invited]")).ToBeCheckedAsync();
        await FieldIdentity.AssertAsync(page);
    }
}
