using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class ComboboxPrerenderTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveComboboxesKeepTheirMarkupIdsNamesAndValues(RenderMode mode)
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
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/combobox?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            // The prerender of an interactive mode is already the combobox, never the select or the checkboxes of static rendering.
            await Expect(page.Locator("#combo-form-owner")).ToHaveRoleAsync(AriaRole.Combobox);
            await Expect(page.Locator("main select, main input[type=checkbox]")).ToHaveCountAsync(0);
            await Expect(page.Locator("#combo-assignee")).ToHaveValueAsync("Jonas Weber");
            await FieldIdentity.AssertAsync(page);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const controls = root => [...root.querySelectorAll('.fl-combobox')];
                  const capture = root => controls(root).map(el => {
                    const copy = el.cloneNode(true);
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    // Blazor sets the value of an input as a property; compare the live value in place of the attribute.
                    const live = [...el.querySelectorAll('input')];
                    [...copy.querySelectorAll('input')].forEach((input, index) => {
                      input.removeAttribute('value');
                      input.setAttribute('data-live-value', live[index].value);
                    });
                    const field = el.closest('.fl-field');
                    const label = field?.querySelector('label');
                    return JSON.stringify([copy.outerHTML.replace(/>\s+</g, '><'), label?.htmlFor, label?.textContent]);
                  });
                  const old = controls(main).flatMap(el => [el, ...el.querySelectorAll('*')]);
                  window.firstInteractiveComboboxes = new Promise(resolve => {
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

        Assert.Equal(26, before.Length);
        // A combobox that takes a new value prerenders its tags and no option to add, since nothing is typed yet.
        Assert.Contains(before, html => html.Contains("id=\\\"combo-labels\\\"", StringComparison.Ordinal) && html.Contains("Launch", StringComparison.Ordinal)
            && !html.Contains("fl-combobox__option--new", StringComparison.Ordinal));
        Assert.Contains(before, html => html.Contains("id=\\\"combo-form-teams\\\"", StringComparison.Ordinal) && html.Contains("name=\\\"Draft.Teams\\\"", StringComparison.Ordinal));
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractiveComboboxes).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstInteractiveComboboxes).markup"));
        await FieldIdentity.AssertAsync(page);
    }
}
