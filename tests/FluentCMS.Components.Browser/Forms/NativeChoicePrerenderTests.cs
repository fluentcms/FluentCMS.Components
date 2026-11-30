using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class NativeChoicePrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveChoicesKeepTheirIdsLabelsAndCheckedValues(RenderMode mode)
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

        Capture before;
        ILocator main = page.Locator($"main[data-render-mode='{mode.Segment()}']");
        try
        {
            Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/choices?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#choice-locked input:disabled")).ToHaveCountAsync(3);
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<Capture>("""
                main => {
                  const controls = root => [...root.querySelectorAll('.fl-field, .fl-checkbox, .fl-switch, .fl-radio-group')];
                  const capture = root => ({
                    markup: controls(root).map(el => {
                      const copy = el.cloneNode(true);
                      // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                      for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                      const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                      const comments = [];
                      while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                      comments.forEach(node => node.remove());
                      const originals = [...el.querySelectorAll('input')];
                      [...copy.querySelectorAll('input')].forEach((input, i) => {
                        input.removeAttribute('checked');
                        input.setAttribute('data-live-checked', originals[i].checked);
                        if (originals[i].closest('#choice-preview')) input.removeAttribute('name');
                      });
                      // A live render can append a field's ARIA attributes after its control registers.
                      // Compare every key and value without depending on insertion order.
                      for (const node of [copy, ...copy.querySelectorAll('*')]) {
                        const attributes = [...node.attributes].map(a => [a.name, a.value]).sort();
                        for (const [name] of attributes) node.removeAttribute(name);
                        for (const [name, value] of attributes) node.setAttribute(name, value);
                      }
                      return copy.outerHTML;
                    }),
                    previewNames: [...root.querySelectorAll('#choice-preview input')].map(el => el.name),
                  });
                  const old = controls(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveChoices = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: old.every(el => !el.isConnected), capture: capture(interactive)});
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

        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveChoices).replaced"));
        Capture after = await page.EvaluateAsync<Capture>("async () => (await window.firstInteractiveChoices).capture");
        Assert.True(before.Markup.Length > 10);
        Assert.Equal(before.Markup, after.Markup);
        Assert.Equal(3, before.PreviewNames.Length);
        Assert.All(before.PreviewNames, name => Assert.Equal("_preview", name));
        Assert.Equal(3, after.PreviewNames.Length);
        Assert.All(after.PreviewNames, name => Assert.Equal(mode == RenderMode.Wasm ? "__fl_radio_choice-preview" : "_preview", name));
        await Expect(page.Locator("#choice-mixed")).ToHaveJSPropertyAsync("indeterminate", true);
        await FieldIdentity.AssertAsync(page);
    }

    public sealed class Capture
    {
        public string[] Markup { get; set; } = [];
        public string[] PreviewNames { get; set; } = [];
    }
}
