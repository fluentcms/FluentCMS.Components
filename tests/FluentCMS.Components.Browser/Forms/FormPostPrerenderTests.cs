using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class FormPostPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveFormKeepsComponentOwnedFieldsAndNames(RenderMode mode)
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
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/form-post?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#integration-locked")).ToBeAttachedAsync();
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const fields = root => [...root.querySelectorAll('#integration-form :is(.fl-field, .fl-checkbox, .fl-switch)')];
                  const capture = root => fields(root).map(el => {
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
                        if (input.type === 'radio' || input.type === 'checkbox') {
                          input.removeAttribute('checked');
                          input.setAttribute('data-live-checked', originals[i].checked);
                        }
                      // Form controls expose value as a property; textarea's prerendered text is only its serialization.
                      if (input.localName === 'textarea') input.textContent = '';
                      // The framework captures InputNumber.Element with an interactive-only reference marker.
                      if (input.type === 'number') {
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
                  const originals = fields(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveFormPost = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: originals.every(el => !el.isConnected), markup: capture(interactive)});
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

        Assert.Equal(16, before.Length);
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveFormPost).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveFormPost).markup"));
        await Expect(page.Locator("#integration-tag-one")).ToHaveAttributeAsync("name", "Model.Tags[1]");
        await Expect(page.Locator("#integration-alias")).ToHaveAttributeAsync("name", "support_alias");
        await Expect(page.Locator("#integration-review input[name='Model.ReviewMode']")).ToHaveCountAsync(3);
        await Expect(page.Locator("#integration-review input[value=personal]")).ToBeCheckedAsync();
        await Expect(page.Locator("#integration-audience input[name='Model.Audience']")).ToHaveCountAsync(3);
        await Expect(page.Locator("#integration-audience input[value=authors]")).ToBeCheckedAsync();
        await Expect(page.Locator("#integration-notify")).ToHaveAttributeAsync("name", "Model.NotifyOwners");
        await Expect(page.Locator("#integration-digest")).ToBeCheckedAsync();
        await FieldIdentity.AssertAsync(page);
    }
}
