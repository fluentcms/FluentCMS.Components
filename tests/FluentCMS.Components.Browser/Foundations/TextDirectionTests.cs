using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Foundations;

// Record 0015: a value takes its direction from its own text. Each case puts text in the other direction into a specimen
// of the gallery, an English title in a right-to-left page and an Arabic one in a left-to-right page, and reads where its
// first and its last character are drawn. Static alone: the text is put in by script, which a render would not know of.
public sealed class TextDirectionTests(GalleryFixture gallery)
{
    private const string English = "What's new in the spring release, our guide to publishing in many languages and regions?";
    private const string Arabic = "ما الجديد في إصدار الربيع، دليلنا إلى النشر بلغات ومناطق كثيرة!";

    // A value in a cell, in a description list, among the actions of a card and in a tag keeps the order of its own text.
    private static readonly (string Page, string Selector)[] Values =
    [
        ("table", "#table-reviews > tbody > tr:first-child .fl-table__title > a"),
        ("table", "#table-reviews > tbody > tr:first-child .fl-table__meta"),
        ("patterns", "#description-list dd"),
        ("card", "#card-text-action .fl-card__actions > a"),
        ("tag", "#tag-plain .fl-tag__label"),
    ];

    // A part that cuts its text keeps the beginning of a value in the other direction.
    private static readonly (string Page, string Selector)[] Cuts =
    [
        ("patterns", "#page-header .fl-page-header__title"),
        ("card", "#card-actions .fl-card__title"),
        ("avatar", "#avatar-text .fl-avatar__text > small"),
        ("breadcrumb", "#breadcrumb-narrow .fl-breadcrumb__current"),
        ("tag", "#tag-plain .fl-tag__label"),
        ("disclosure", "#disclosure-plain .fl-disclosure__label"),
        ("navigation", "#nav-long .fl-navigation__label"),
    ];

    private const string Measure = """
        ([selector, text, ltr]) => {
          const el = document.querySelector(selector);
          if (!el) return [true, false, false, false];
          el.textContent = text;
          const node = el.firstChild;
          const at = i => { const range = document.createRange(); range.setStart(node, i); range.setEnd(node, i + 1); return range.getBoundingClientRect(); };
          const first = at(0), last = at(text.length - 1), box = el.getBoundingClientRect();
          // Missing, laid out in its own direction, beginning shown, cut.
          return [false, ltr ? last.left > first.left : last.left < first.left,
                  first.left >= box.left - 1 && first.right <= box.right + 1, el.scrollWidth > el.clientWidth + 1];
        }
        """;

    private sealed record Seen(bool Missing, bool Ordered, bool StartShown, bool Cut);

    private async Task<List<string>> CheckAsync(RenderMode mode, (string Page, string Selector)[] cases, int width, bool mustCut)
    {
        List<string> faults = [];
        foreach ((string direction, string text, bool ltr) in new[] { ("rtl", English, true), ("ltr", Arabic, false) })
        {
            foreach (IGrouping<string, (string Page, string Selector)> page in cases.GroupBy(c => c.Page))
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, page.Key, new() { Direction = direction, Width = width });
                foreach ((_, string selector) in page)
                {
                    bool[] read = await sample.Page.EvaluateAsync<bool[]>(Measure, new object[] { selector, text, ltr });
                    Seen seen = new(read[0], read[1], read[2], read[3]);
                    string where = $"{selector} on {page.Key}, page {direction}";
                    if (seen.Missing)
                    {
                        faults.Add($"{where}: no such element");
                        continue;
                    }
                    if (!seen.Ordered)
                    {
                        faults.Add($"{where}: the text is not laid out in its own direction");
                    }
                    if (mustCut && !seen.Cut)
                    {
                        faults.Add($"{where}: the text is not cut, so the case proves nothing");
                    }
                    if (seen.Cut && !seen.StartShown)
                    {
                        faults.Add($"{where}: the cut took the beginning of the text");
                    }
                }
            }
        }
        return faults;
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AValueKeepsTheOrderOfItsOwnText(RenderMode mode) => AssertNone(await CheckAsync(mode, Values, 1280, mustCut: false));

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ACutValueLosesItsOwnEnd(RenderMode mode) => AssertNone(await CheckAsync(mode, Cuts, 320, mustCut: true));

    private static void AssertNone(List<string> faults)
    {
        if (faults.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, faults));
        }
    }
}
