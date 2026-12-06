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

    // A value in a cell, in a description list, among the actions of a card, in a tag and in a tile keeps the order of its own text.
    private static readonly (string Page, string Selector)[] Values =
    [
        ("table", "#table-reviews > tbody > tr:first-child .fl-table__title > a"),
        ("table", "#table-reviews > tbody > tr:first-child .fl-table__meta > *"),
        ("patterns", "#description-list dd > *"),
        ("card", "#card-text-action .fl-card__actions > a"),
        ("tag", "#tag-plain .fl-tag__label"),
        ("patterns", "#tile-grid ul[aria-label='Files'] > li:first-child .fl-tile-grid__action"),
        ("patterns", "#tile-grid ul[aria-label='Files'] > li:first-child .fl-tile-grid__meta > *"),
        ("patterns", "#tile-grid ul[aria-label='Layout'] > li:first-child .fl-tile-grid__action"),
    ];

    // A part that isolates the short value it shows keeps its order. Firefox isolates only text in a box that is its
    // own, not in a flex or grid box. The value is short, so that it fits an avatar and does not wrap.
    private const string ShortEnglish = "AB+";
    private const string ShortArabic = "عن+";

    private static readonly (string Page, string Selector)[] Marks =
    [
        ("badge", "#badge-count"),
        ("avatar", "#avatar-initials > *"),
        ("text-input", ".fl-input:has(> [name='site']) > .fl-input__affix > *"),
        ("patterns", "#stat-tile .fl-stat-tile__trend"),
        ("file-drop-zone", ".fl-file-drop-zone:has(#fdz-statuses) .fl-file-drop-zone__meta"),
        ("file-drop-zone", ".fl-file-drop-zone:has(#fdz-statuses) .fl-file-drop-zone__error"),
        ("card", "#card-members .fl-card__actions > .fl-button"),
    ];

    // A part that cuts its text keeps the beginning of a value in the other direction.
    private static readonly (string Page, string Selector)[] Cuts =
    [
        ("patterns", "#page-header .fl-page-header:not(.fl-page-header--wrap, #page-header-state) .fl-page-header__title"),
        ("breadcrumb", "#breadcrumb-narrow .fl-breadcrumb__current"),
        ("tag", "#tag-plain .fl-tag__label"),
    ];

    // The same parts, in boxes wide enough for a character and an ellipsis. At 320 pixels a level of the narrow
    // breadcrumb is as narrow as its target, where Firefox paints no ellipsis at all.
    private static readonly (string Page, string Selector)[] Painted =
    [
        ("patterns", "#page-header .fl-page-header:not(.fl-page-header--wrap, #page-header-state) .fl-page-header__title"),
        ("breadcrumb", "#breadcrumb-one .fl-breadcrumb__current"),
        ("tag", "#tag-plain .fl-tag__label"),
    ];

    private const string Measure = """
        ([selector, text, ltr]) => {
          // An element of a cell or of a value is what holds a value there: one is made where the specimen has text alone.
          const [outer, inner] = selector.split(' > *');
          let el = document.querySelector(inner === undefined ? selector : outer + ' > *');
          if (inner !== undefined && !el) {
            const host = document.querySelector(outer);
            if (host) { host.textContent = ''; el = host.appendChild(document.createElement('span')); }
          }
          if (!el) return [true, false, false, false, false];
          el.textContent = text;
          const node = el.firstChild;
          const at = i => { const range = document.createRange(); range.setStart(node, i); range.setEnd(node, i + 1); return range.getBoundingClientRect(); };
          // WebKit gives a character hidden by an ellipsis no width, so the characters are read with the text clipped.
          el.style.textOverflow = 'clip';
          const first = at(0), last = at(text.length - 1), box = el.getBoundingClientRect();
          // Not scrollWidth: Firefox leaves out what overflows on the box's start side, where a value in the other direction ends.
          const whole = document.createRange();
          whole.selectNodeContents(el);
          const cut = getComputedStyle(el).overflowX !== 'visible' && whole.getBoundingClientRect().width > el.clientWidth + 1;
          el.style.textOverflow = '';
          // Firefox puts a single ellipsis at the box's end only; where two values parse, the box needs one at each end.
          const ellipsis = CSS.supports('text-overflow', 'ellipsis ellipsis') ? 'ellipsis ellipsis' : 'ellipsis';
          // Missing, laid out in its own direction, beginning shown, cut, an ellipsis at its end.
          return [false, ltr ? last.left > first.left : last.left < first.left,
                  first.left >= box.left - 1 && first.right <= box.right + 1, cut, getComputedStyle(el).textOverflow === ellipsis];
        }
        """;

    // Puts the text in, away from the sticky header of the gallery, which would lie over the capture.
    private const string PutText = "(el, text) => { el.textContent = text; el.scrollIntoView({ block: 'center' }); }";

    // Cuts the text with no ellipsis and returns where its first character is, from the left of the box. Measured
    // here, since WebKit gives a character hidden by an ellipsis no width.
    private const string Clip = """
        el => {
          el.style.textOverflow = 'clip';
          const first = document.createRange();
          first.setStart(el.firstChild, 0);
          first.setEnd(el.firstChild, 1);
          const char = first.getBoundingClientRect(), box = el.getBoundingClientRect();
          return [char.left - box.left, char.right - box.left];
        }
        """;

    // The pixels that differ between the part with its ellipsis and with clip are the ellipsis: over the first
    // character, and on the half of the box where the text ends.
    private const string Compare = """
        async ([withEllipsis, clipped, [from, to], ltr]) => {
          const load = async png => {
            const bytes = Uint8Array.from(atob(png), c => c.charCodeAt(0));
            const image = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
            const context = Object.assign(document.createElement('canvas'), { width: image.width, height: image.height }).getContext('2d');
            context.drawImage(image, 0, 0);
            return context.getImageData(0, 0, image.width, image.height);
          };
          const [a, b] = [await load(withEllipsis), await load(clipped)];
          let overFirst = false, atEnd = false, min = a.width, max = -1;
          for (let i = 0; i < a.data.length; i += 4) {
            if (Math.abs(a.data[i] - b.data[i]) + Math.abs(a.data[i + 1] - b.data[i + 1]) + Math.abs(a.data[i + 2] - b.data[i + 2]) <= 60) continue;
            const x = (i / 4) % a.width;
            min = Math.min(min, x); max = Math.max(max, x);
            if (x > from + 1 && x < to - 1) overFirst = true;
            if (ltr ? x > a.width / 2 : x < a.width / 2) atEnd = true;
          }
          return [overFirst ? 1 : 0, atEnd ? 1 : 0, min, max, a.width];
        }
        """;

    private sealed record Seen(bool Missing, bool Ordered, bool StartShown, bool Cut, bool Ellipsis);

    private async Task<List<string>> CheckAsync(RenderMode mode, (string Page, string Selector)[] cases, int width, bool mustCut,
        string english = English, string arabic = Arabic)
    {
        List<string> faults = [];
        foreach ((string direction, string text, bool ltr) in new[] { ("rtl", english, true), ("ltr", arabic, false) })
        {
            foreach (IGrouping<string, (string Page, string Selector)> page in cases.GroupBy(c => c.Page))
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, page.Key, new() { Direction = direction, Width = width });
                foreach ((_, string selector) in page)
                {
                    bool[] read = await sample.Page.EvaluateAsync<bool[]>(Measure, new object[] { selector, text, ltr });
                    Seen seen = new(read[0], read[1], read[2], read[3], read[4]);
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
                    if (seen.Cut && !seen.Ellipsis)
                    {
                        faults.Add($"{where}: the cut has no ellipsis at the end of the text");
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
    public async Task AShortValueKeepsTheOrderOfItsOwnText(RenderMode mode) =>
        AssertNone(await CheckAsync(mode, Marks, 1280, mustCut: false, ShortEnglish, ShortArabic));

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ACutValueLosesItsOwnEnd(RenderMode mode) => AssertNone(await CheckAsync(mode, Cuts, 320, mustCut: true));

    // The layout does not say where the ellipsis is painted. Without dir="auto" WebKit painted it at the end of the box,
    // over the beginning of a value in the other direction (record 0018).
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ACutValueHasItsEllipsisPaintedAtItsOwnEnd(RenderMode mode)
    {
        LocatorScreenshotOptions shot = new() { Scale = ScreenshotScale.Css, Animations = ScreenshotAnimations.Disabled };
        List<string> faults = [];
        foreach ((string direction, string text, bool ltr) in new[] { ("rtl", English, true), ("ltr", Arabic, false) })
        {
            foreach (IGrouping<string, (string Page, string Selector)> page in Painted.GroupBy(c => c.Page))
            {
                await using GalleryPage sample = await gallery.OpenAsync(mode, page.Key, new() { Direction = direction, Width = 320 });
                foreach ((_, string selector) in page)
                {
                    ILocator part = sample.Page.Locator(selector);
                    await part.EvaluateAsync(PutText, text);
                    byte[] withEllipsis = await part.ScreenshotAsync(shot);
                    double[] first = await part.EvaluateAsync<double[]>(Clip);
                    byte[] clipped = await part.ScreenshotAsync(shot);
                    double[] painted = await sample.Page.EvaluateAsync<double[]>(Compare,
                        new object[] { Convert.ToBase64String(withEllipsis), Convert.ToBase64String(clipped), first, ltr });
                    string drawn = painted[3] < 0 ? "nothing painted" : $"ellipsis at {painted[2]}-{painted[3]}";
                    string where = $"{selector} on {page.Key}, page {direction} (first character at {first[0]:0}-{first[1]:0}, {drawn} of {painted[4]})";
                    if (painted[0] == 1)
                    {
                        faults.Add($"{where}: the ellipsis is painted over the beginning of the text");
                    }
                    if (painted[1] == 0)
                    {
                        faults.Add($"{where}: no ellipsis is painted where the text ends");
                    }
                }
            }
        }
        AssertNone(faults);
    }

    // In the page's own language a cell keeps the direction of the page: a number stays at the end of its column, and
    // a badge and the link of a title at its start, though each of them takes the direction of its own text.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ACellKeepsThePlaceOfWhatItHoldsInThePagesDirection(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "table", new() { Direction = "rtl" });
        bool[] read = await sample.Page.EvaluateAsync<bool[]>("""
            () => {
              const row = document.querySelector('#table-reviews > tbody > tr:first-child');
              row.querySelector('.fl-table__title > a').textContent = 'الربيع';
              // Where a box sits in its cell of a right-to-left table: nearer its right edge is the start. Only a clear margin counts.
              const box = el => { if (el.nodeType === Node.ELEMENT_NODE && !el.matches('td, th')) return el.getBoundingClientRect(); const r = document.createRange(); r.selectNodeContents(el); return r.getBoundingClientRect(); };
              const side = (cell, el) => { const c = cell.getBoundingClientRect(), b = box(el), start = c.right - b.right, end = b.left - c.left; return start + 8 < end ? 'start' : end + 8 < start ? 'end' : 'unclear'; };
              const number = row.querySelector('.fl-table__num');
              const numberText = number;
              const title = row.querySelector('.fl-table__title > a');
              const badge = row.querySelector('td .fl-badge');
              return [side(number, numberText) === 'end', side(title.closest('td, th'), title) === 'start', side(badge.closest('td'), badge) === 'start'];
            }
            """);
        Assert.True(read[0], "The number left the end of its column.");
        Assert.True(read[1], "The title in the page's language left the start of its cell.");
        Assert.True(read[2], "The badge left the start of its cell.");
    }

    // A box that stretches across its row keeps the page's direction, so a short name in the other language stays at
    // the start of its row, beside its icon (record 0015).
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task AStretchedLabelKeepsItsTextAtTheStartOfItsRow(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree", new() { Direction = "rtl" });
        bool atStart = await sample.Page.Locator("#tree-files .fl-tree__label").First.EvaluateAsync<bool>("""
            label => { label.textContent = 'Projects'; const r = document.createRange(); r.selectNodeContents(label);
                       const text = r.getBoundingClientRect(), box = label.getBoundingClientRect(); return box.right - text.right < 1; }
            """);
        Assert.True(atStart, "A short English name in a right-to-left tree left the start of its row.");
    }

    private static void AssertNone(List<string> faults)
    {
        if (faults.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, faults));
        }
    }
}
