using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Data;

// The Long values section of the table page: a title, an English one and an Arabic one, and an address, each cut at
// one line by fl-table__truncate.
public sealed class TableLongValueTests(GalleryFixture gallery)
{
    private const string Values = "#table-long-values .fl-table__truncate";

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "table")]
    public async Task LongValuesKeepTheTableInsideItsRegionAt320(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            foreach (string density in new[] { "comfortable", "compact" })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions
                {
                    Width = 320, Height = 640, Direction = direction, Density = density,
                });
                IPage page = sample.Page;
                string where = $"{direction}, {density}";
                ILocator region = page.GetByRole(AriaRole.Region, new() { Name = "Published pages", Exact = true });
                Assert.True(await region.EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"), $"The table is wider than its region ({where}).");

                // The long values are cut and keep their whole text, in the page and in their title.
                string[] faults = await page.EvaluateAsync<string[]>("""
                    selector => [...document.querySelectorAll(selector)].filter(el => el.textContent.length > 40).flatMap(el => [
                      ...(el.scrollHeight > el.clientHeight + 1 ? [] : [`${el.textContent} is not cut`]),
                      ...(el.title === el.textContent ? [] : [`${el.textContent} has another title`]),
                    ])
                    """, Values);
                Assert.True(faults.Length == 0, $"{where}: {string.Join("; ", faults)}");
                await Wcag.AssertNoHorizontalScrollAsync(page);
            }
        }
    }

    // Record 0015: the value takes the direction of its own text, so its beginning stays at its own start and the
    // ellipsis is where it ends: an English title in a right-to-left page is cut at the right, an Arabic one in a
    // left-to-right page at the left. In a wide window a value is cut at its width, and a short one is not cut.
    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "table")]
    public async Task ACutValueLosesItsOwnEndInEitherDirection(RenderMode mode)
    {
        List<string> faults = [];
        foreach (int width in new[] { 1280, 320 })
        {
            foreach ((string direction, string other) in new[] { ("rtl", "What's new"), ("ltr", "دليل") })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions { Width = width, Direction = direction });
                string[] read = await sample.Page.EvaluateAsync<string[]>("""
                    ([selector, start]) => {
                      const el = [...document.querySelectorAll(selector)].find(e => e.textContent.startsWith(start));
                      if (!el) return ['no such value'];
                      const node = el.firstChild, ltr = /^[A-Za-z]/.test(start);
                      const at = i => { const r = document.createRange(); r.setStart(node, i); r.setEnd(node, i + 1); return r.getBoundingClientRect(); };
                      const box = el.getBoundingClientRect(), first = at(0), second = at(1);
                      const faults = [];
                      if (ltr ? second.left <= first.left : second.left >= first.left) faults.push('not laid out in its own direction');
                      // Its first character is on the line that shows, at the edge where the value starts.
                      if (first.top >= box.bottom || (ltr ? Math.abs(first.left - box.left) : Math.abs(box.right - first.right)) > 1) faults.push('its beginning is cut');
                      if (el.scrollHeight <= el.clientHeight + 1) faults.push('not cut');
                      if (box.width > parseFloat(getComputedStyle(el).maxWidth) + 0.5) faults.push('wider than its width');
                      const short = [...document.querySelectorAll(selector)].find(e => e.textContent === 'Field audit');
                      if (innerWidth > 320 && short.scrollHeight > short.clientHeight + 1) faults.push('a value that fits is cut');
                      return faults;
                    }
                    """, new object[] { Values, other });
                faults.AddRange(read.Select(fault => $"{other}… at {width} px, page {direction}: {fault}"));
            }
        }
        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
    }
}
