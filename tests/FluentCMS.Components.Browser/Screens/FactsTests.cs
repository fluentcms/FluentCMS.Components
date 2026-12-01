using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Screens;

// The facts of a side card: a term and its value on one line. A long value must not take the place of its term.
public sealed class FactsTests(GalleryFixture gallery)
{
    private const string Overlaps = """
        list => [...list.querySelectorAll(':scope > .fl-description-list__item')].filter(item => {
          const term = item.querySelector(':scope > dt'), value = item.querySelector(':scope > dd');
          const range = document.createRange();
          range.selectNodeContents(term);
          const text = range.getBoundingClientRect(), box = value.getBoundingClientRect();
          return text.right > box.left + 0.5 && text.left < box.right - 0.5 && text.bottom > box.top && text.top < box.bottom;
        }).map(item => item.querySelector(':scope > dt').textContent)
        """;

    [Theory]
    [ModeData(Check = PageCheck.Look, Pages = ["content-list/entry", "dashboard"])]
    public async Task NoTermIsDrawnUnderItsValue(RenderMode mode, string path)
    {
        foreach (int width in new[] { 1280, 320 })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Width = width });
            // The dashboard has the System card; the editor has the Status and the Info card.
            IReadOnlyList<ILocator> lists = await sample.Page.Locator("dl.gallery-screen-facts").AllAsync();
            Assert.Equal(path == "dashboard" ? 1 : 2, lists.Count);
            foreach (ILocator list in lists)
            {
                Assert.Empty(await list.EvaluateAsync<string[]>(Overlaps));
            }
        }
    }
}
