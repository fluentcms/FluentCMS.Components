using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Data;

// The Wrapped values section of the table page: an English name, an Arabic one and an address with no space, each
// kept whole on more lines by fl-table__wrap.
public sealed class TableWrapTests(GalleryFixture gallery)
{
    private const string Values = "#table-wrap-values .fl-table__wrap";

    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "table")]
    public async Task AWrappedValueStaysWholeOnMoreLinesInEitherDirectionAndDensity(RenderMode mode)
    {
        List<string> faults = [];
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            foreach (string density in new[] { "comfortable", "compact" })
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions
                {
                    Width = 320, Height = 640, Direction = direction, Density = density,
                });
                IPage page = sample.Page;
                foreach (bool forced in new[] { false, true })
                {
                    if (forced)
                    {
                        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ForcedColors = ForcedColors.Active });
                    }

                    string[] read = await page.EvaluateAsync<string[]>("""
                        selector => {
                          const values = [...document.querySelectorAll(selector)];
                          if (values.length !== 3) return [`${values.length} values`];
                          return values.flatMap(el => {
                            const style = getComputedStyle(el), box = el.getBoundingClientRect();
                            const node = el.firstChild, ltr = /^[A-Za-z]/.test(el.textContent);
                            const r = document.createRange(); r.setStart(node, 0); r.setEnd(node, 1);
                            const first = r.getBoundingClientRect();
                            const faults = [];
                            if (el.scrollWidth > el.clientWidth + 1 || el.scrollHeight > el.clientHeight + 1) faults.push('is cut');
                            if (box.height < 1.5 * parseFloat(style.lineHeight)) faults.push('is on one line');
                            if (box.width < parseFloat(style.minWidth) - 0.5) faults.push('is narrower than its least width');
                            // It takes the direction of its own text, so its first character is at the edge where it starts.
                            if ((ltr ? Math.abs(first.left - box.left) : Math.abs(box.right - first.right)) > 1) faults.push('does not start at its own start');
                            return faults.map(fault => `${el.textContent.slice(0, 12)}… ${fault}`);
                          });
                        }
                        """, Values);
                    faults.AddRange(read.Select(fault => $"{direction}, {density}{(forced ? ", forced colours" : "")}: {fault}"));
                }

                await Wcag.AssertNoHorizontalScrollAsync(page);
            }
        }
        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
    }

    // The least width is a custom property a host sets on the table or on one element.
    [Theory]
    [ModeData(Check = PageCheck.Look, Page = "table")]
    public async Task AHostSetsTheLeastWidthOfAWrappedValue(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new GalleryOptions { Width = 320 });
        double[] widths = await sample.Page.EvaluateAsync<double[]>("""
            selector => {
              const el = document.querySelector(selector), before = parseFloat(getComputedStyle(el).minWidth);
              el.closest('.fl-table').style.setProperty('--fl-table-wrap-min-width', '20ch');
              const after = parseFloat(getComputedStyle(el).minWidth);
              return [before, after, el.getBoundingClientRect().width];
            }
            """, Values);
        Assert.True(widths[1] > widths[0], $"The least width stayed {widths[0]} px after the host set 20ch.");
        Assert.InRange(widths[1] / widths[0], 20.0 / 12 - 0.01, 20.0 / 12 + 0.01);
        Assert.True(widths[2] >= widths[1] - 0.5, $"The value is {widths[2]} px wide, less than its least width {widths[1]} px.");
    }
}
