using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using System.Web;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Foundations;

public sealed class PatternTests(GalleryFixture gallery)
{
    private const string Path = "patterns";

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task BothDensitiesKeepProseLinksUnderlinedAndAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = density, Width = 320 });
            ILocator targets = sample.Page.Locator("#pattern-prose .fl-link");
            await Expect(targets).ToHaveCountAsync(2);
            var geometry = await targets.EvaluateAllAsync<string[]>("""
                els => els.flatMap(el => {
                  const rects = [...el.getClientRects()];
                  return rects.some(r => r.width >= 24 && r.height >= 24) && getComputedStyle(el).textDecorationLine.includes('underline')
                    ? [] : [`${el.localName}: ${rects.map(r => `${r.width} x ${r.height}`).join(', ')}`];
                })
                """);
            Assert.True(geometry.Length == 0, $"{density}: {string.Join("; ", geometry)}");
        }
    }

    // A link inside a sentence that wraps leaves the words after it on its last line, and each of its lines shows the
    // focus ring (#261).
    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task AnInlineLinkThatWrapsKeepsTheWordsAfterItOnItsLastLineAndARingOnEachLine(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 320 });
        IPage page = sample.Page;
        ILocator link = page.Locator("#pattern-inline-prose a");
        await link.ScrollIntoViewIfNeededAsync();
        int lines = await link.EvaluateAsync<int>("el => el.getClientRects().length");
        Assert.True(lines >= 2, $"The link takes {lines} line at 320 pixels.");
        Assert.True(await link.EvaluateAsync<bool>("""
            el => {
              const text = el.nextSibling;
              const start = text.nodeValue.search(/\S/);
              const range = document.createRange();
              range.setStart(text, start);
              range.setEnd(text, start + 1);
              const word = range.getBoundingClientRect();
              const last = [...el.getClientRects()].at(-1);
              const middle = (word.top + word.bottom) / 2;
              return middle > last.top && middle < last.bottom;
            }
            """), "The words after the link went to the next line.");

        string[] before = await LineStartsAsync(page, link);
        await page.Locator("#pattern-prose button").FocusAsync();
        await page.Keys().TabAsync();
        await Expect(link).ToBeFocusedAsync();
        string[] after = await LineStartsAsync(page, link);
        Assert.Equal(before.Length, after.Length);
        for (int line = 0; line < before.Length; line++)
        {
            Assert.True(before[line] != after[line], $"Line {line + 1} of the focused link shows no focus ring at its start.");
        }
    }

    // A pixel just before the start of each line of a link, where its focus ring is drawn.
    private static async Task<string[]> LineStartsAsync(IPage page, ILocator link)
    {
        double[][] lines = await link.EvaluateAsync<double[][]>("el => [...el.getClientRects()].map(r => [r.left - 3, r.top + r.height / 2])");
        List<string> pixels = [];
        foreach (double[] line in lines)
        {
            byte[] png = await page.ScreenshotAsync(new()
            {
                Clip = new() { X = (float)Math.Floor(line[0]), Y = (float)Math.Floor(line[1]), Width = 1, Height = 1 },
                Scale = ScreenshotScale.Css,
            });
            pixels.Add(Convert.ToBase64String(png));
        }

        return [.. pixels];
    }

    // A title made of a person's data wraps instead of losing its end (#263).
    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task AWrappingPageHeaderTitleKeepsAllOfItsTextAt320(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = density, Width = 320 });
            ILocator title = sample.Page.Locator("#page-header .fl-page-header--wrap .fl-page-header__title");
            await Expect(title).ToHaveCSSAsync("white-space", "normal");
            string[] geometry = await title.EvaluateAsync<string[]>("""
                el => {
                  const text = document.createRange();
                  text.selectNodeContents(el);
                  const rects = [...text.getClientRects()];
                  const box = el.getBoundingClientRect();
                  const lines = new Set(rects.map(r => Math.round(r.top))).size;
                  const inside = rects.every(r => r.left >= box.left - 1 && r.right <= box.right + 1);
                  return lines >= 2 && inside && el.scrollWidth <= el.clientWidth ? [] : [`${lines} lines, inside: ${inside}, ${el.scrollWidth} of ${el.clientWidth} px`];
                }
                """);
            Assert.True(geometry.Length == 0, $"{density}: {string.Join("; ", geometry)}");
        }
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task AStateOfTwoBadgesWrapsUnderTheTitleAt320(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 320 });
        string[] problems = await sample.Page.Locator("#page-header-state").EvaluateAsync<string[]>(
            "el => { const s = el.querySelector('.fl-page-header__state'); const t = el.querySelector('.fl-page-header__title');"
            + " const out = []; const e = el.getBoundingClientRect(); const r = s.getBoundingClientRect();"
            + " if (r.top < t.getBoundingClientRect().bottom - 1) out.push('state beside title');"
            + " if (r.left < e.left - 1 || r.right > e.right + 1) out.push(`state ${r.left}-${r.right} outside ${e.left}-${e.right}`);"
            + " return out; }");
        Assert.True(problems.Length == 0, string.Join("; ", problems));
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task ToolbarKeepsSearchAndEveryEndActionInsideAt320(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Density = density, Width = 320 });
            ILocator toolbar = sample.Page.Locator("#pattern-search");
            await Expect(toolbar.Locator("input[type=search]")).ToBeVisibleAsync();
            await Expect(toolbar.Locator("button")).ToHaveCountAsync(3);
            string[] geometry = await toolbar.EvaluateAsync<string[]>("""
                el => {
                  const toolbar = el.getBoundingClientRect();
                  const controls = [...el.querySelectorAll('input[type=search], button')];
                  const boxes = controls.map(control => control.getBoundingClientRect());
                  return boxes.flatMap((r, i) => r.width >= 24 && r.height >= 24 && r.left >= toolbar.left && r.right <= toolbar.right
                    ? [] : [`${controls[i].textContent || controls[i].name}: [${r.left}, ${r.right}] outside toolbar [${toolbar.left}, ${toolbar.right}] or undersized (${r.width} x ${r.height})`]);
                }
                """);
            Assert.True(geometry.Length == 0, $"{density}: {string.Join("; ", geometry)}");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ACutValueKeepsToOneLineInsideItsContainerAt320(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = 320 });
        ILocator value = sample.Page.Locator("#pattern-truncate");
        // A browser that takes two values, such as Firefox, gets an ellipsis at both ends from the stylesheet.
        bool twoEnds = await sample.Page.EvaluateAsync<bool>("() => CSS.supports('text-overflow', 'ellipsis ellipsis')");
        await Expect(value).ToHaveCSSAsync("text-overflow", twoEnds ? "ellipsis ellipsis" : "ellipsis");
        bool cut = await value.EvaluateAsync<bool>("""
            el => {
              const box = el.getBoundingClientRect(), list = el.closest('ul').getBoundingClientRect();
              return el.scrollWidth > el.clientWidth && box.right <= list.right + 0.5 && box.height <= parseFloat(getComputedStyle(el).lineHeight) + 1;
            }
            """);
        Assert.True(cut, "The long file name is not cut to one line inside its list.");
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task ToolbarFilterInputsAndButtonShareARowAt1280AndWrapAt320(RenderMode mode)
    {
        foreach ((int width, bool sameRow) in new[] { (1280, true), (320, false) })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path, new() { Width = width });
            ILocator controls = sample.Page.Locator("#pattern-filters").Locator("input, button");
            await Expect(controls).ToHaveCountAsync(3);
            double[] tops = await controls.EvaluateAllAsync<double[]>("els => els.map(el => Math.round(el.getBoundingClientRect().top))");
            Assert.True(sameRow == (tops.Distinct().Count() == 1), $"{width}: tops {string.Join(", ", tops)}");
        }
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task EachPatternRendersItsSemanticsAndReflows(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, Path,
                new() { Density = density, Theme = "dark", Direction = "rtl", Width = 320 });
            IPage page = sample.Page;
            await Expect(page.Locator("#stack .gallery-demo > .fl-stack")).ToHaveCSSAsync("flex-direction", "column");
            await Expect(page.Locator("#stack .gallery-demo > .fl-stack")).ToHaveCSSAsync("gap", density == "compact" ? "12px" : "16px");
            await Expect(page.Locator("#cluster ul.fl-cluster")).ToHaveRoleAsync(AriaRole.List);
            await Expect(page.Locator("#cluster ul.fl-cluster")).ToHaveCSSAsync("flex-wrap", "wrap");
            // At 320 pixels the side column goes under the main column, at the same width.
            await Expect(page.Locator("#columns .fl-columns")).ToHaveCSSAsync("flex-wrap", "wrap");
            Assert.True(await page.Locator("#columns .fl-columns").EvaluateAsync<bool>(
                "el => { const [a, b] = [...el.children].map(c => c.getBoundingClientRect()); return b.top >= a.bottom && Math.abs(a.width - b.width) < 0.5; }"));
            ILocator title = page.GetByRole(AriaRole.Heading, new() { Level = 3, NameRegex = new("publishing in multiple languages") });
            // The English title ends at the start of its right-to-left box. Firefox puts a single ellipsis at the box's end
            // only, and leaves what overflows at its start out of scrollWidth, so the width of the text is measured.
            bool twoEnds = await page.EvaluateAsync<bool>("() => CSS.supports('text-overflow', 'ellipsis ellipsis')");
            await Expect(title).ToHaveCSSAsync("text-overflow", twoEnds ? "ellipsis ellipsis" : "ellipsis");
            Assert.True(await title.EvaluateAsync<bool>("el => { const text = document.createRange(); text.selectNodeContents(el); return text.getBoundingClientRect().width > el.clientWidth; }"));
            await Expect(page.GetByRole(AriaRole.Search, new() { Name = "Article filters" }).GetByRole(AriaRole.Searchbox)).ToHaveAccessibleNameAsync("Search articles");
            await Expect(page.Locator("#divider hr.fl-divider")).ToHaveRoleAsync(AriaRole.Separator);
            await Expect(page.Locator("#divider .fl-divider--vertical")).ToHaveAttributeAsync("aria-orientation", "vertical");
            await Expect(page.Locator("#kbd kbd.fl-kbd")).ToHaveCountAsync(2);
            await Expect(page.Locator("#skeleton [aria-busy=true] .fl-skeleton[aria-hidden=true]")).ToHaveCountAsync(3);
            await Expect(page.Locator("#description-list dl:first-of-type .fl-description-list__item > dt + dd")).ToHaveCountAsync(3);
            await Expect(page.Locator("#stat-tile a.fl-stat-tile")).ToHaveAccessibleNameAsync("Drafts waiting for you 7 3 updated today");
            await Expect(page.Locator("#timeline ol.fl-timeline").GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
            await Expect(page.Locator("#timeline time[datetime]")).ToHaveCountAsync(2);
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
        }
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData]
    public async Task KeyboardTraversesTheActionsAndFollowsTheProseLink(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#pattern-query", maxPresses: 120);
        await keys.AssertFocusNameAsync("Search articles");
        await keys.TypeAsync("publication");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Search all articles");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Find unpublished drafts");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Find scheduled articles");
        await keys.TabToAndAssertPaintChangeAsync("#pattern-prose a", -3);
        await keys.AssertFocusNameAsync("EN");
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("reset the search");
        await keys.PressAsync("Space");
        await Expect(page.Locator("#pattern-query")).ToHaveValueAsync("");
        await keys.ShiftTabAsync();
        var address = new Uri(page.Url);
        await keys.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(new Uri(address, "#description-list").AbsoluteUri);
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NativeSearchSendsTheQueryAndPressedSubmitterWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}?theme=dark&density=compact&dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator field = page.GetByRole(AriaRole.Searchbox, new() { Name = "Search articles" });
        await field.PressAsync("Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keys().AssertFocusAsync("#pattern-query");
        await page.Keyboard.TypeAsync("spring & summer");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keys().AssertFocusNameAsync("Find unpublished drafts");
        Task<IRequest> submission = page.WaitForRequestAsync(request => request.IsNavigationRequest && request.Url.Contains("q=", StringComparison.Ordinal));
        await page.Keyboard.PressAsync("Enter");
        IRequest request = await submission;
        Assert.Equal("GET", request.Method);
        Uri target = new(request.Url);
        Assert.Equal(address.AbsolutePath, target.AbsolutePath);
        var query = HttpUtility.ParseQueryString(target.Query);
        Assert.Equal("spring & summer", query["q"]);
        Assert.Equal("draft", query["view"]);
        await Expect(page.Locator("#pattern-search-result")).ToHaveTextAsync("Search: spring & summer. View: draft.");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-theme", "dark");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", "compact");
    }

    [Theory]
    [ModeData]
    public async Task SkeletonStopsPulsingInReducedMotionAndHasAnEdgeInForcedColors(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        ILocator skeleton = page.Locator("#skeleton .fl-skeleton--block");
        await Expect(skeleton).ToHaveCSSAsync("animation-name", "fl-skeleton-pulse");
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));
        await Expect(skeleton).ToHaveCSSAsync("animation-name", "none");
        await Expect(skeleton).ToHaveCSSAsync("opacity", "1");
        Assert.True(await skeleton.EvaluateAsync<bool>("""
            el => { const css = getComputedStyle(el);
              return css.borderTopStyle === 'solid' && parseFloat(css.borderTopWidth) > 0 && css.borderTopColor !== css.backgroundColor;
            }
            """));
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync("#pattern-query", maxPresses: 120);
        await keys.TypeAsync("spring");
        await keys.TabToAndAssertPaintChangeAsync("#pattern-prose button", -3);
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("Space");
            await Expect(page.Locator("#pattern-query")).ToHaveValueAsync("");
        });
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task FirstInteractiveSpecimensMatchThePrerenderTheyReplaced(RenderMode mode)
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
            var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}?theme=dark&density=compact&dir=rtl");
            Assert.True((await page.GotoAsync(address.AbsoluteUri, new() { WaitUntil = WaitUntilState.Commit }))?.Ok);
            await intercepted.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await Expect(main).ToHaveAttributeAsync("data-interactive", "false");
            await Expect(page.Locator("#timeline time")).ToHaveCountAsync(2);
            before = await main.EvaluateAsync<string[]>("""
                main => {
                  const specimens = el => [...el.querySelectorAll('.gallery-section .gallery-demo')];
                  const snapshot = list => list.map(el => {
                    const copy = el.cloneNode(true);
                    // A check of the tile grid: the prerender writes checked as an attribute, the interactive render as a property.
                    const live = [...el.querySelectorAll('input')];
                    [...copy.querySelectorAll('input')].forEach((input, i) => {
                      input.removeAttribute('checked');
                      input.setAttribute('data-live-checked', String(live[i].checked));
                    });
                    // Blazor marks an element whose reference is captured with a framework-owned _bl_* attribute; only that is removed.
                    for (const node of [copy, ...copy.querySelectorAll('*')]) for (const name of node.getAttributeNames()) if (name.startsWith('_bl_')) node.removeAttribute(name);
                    const walker = document.createTreeWalker(copy, NodeFilter.SHOW_COMMENT);
                    const comments = [];
                    while (walker.nextNode()) if (walker.currentNode.data === '!') comments.push(walker.currentNode);
                    comments.forEach(node => node.remove());
                    return copy.outerHTML;
                  });
                  const original = specimens(main);
                  window.firstInteractivePatterns = new Promise(resolve => {
                    const observer = new MutationObserver(() => {
                      const interactive = document.querySelector('main[data-interactive="true"]');
                      if (!interactive) return;
                      observer.disconnect();
                      resolve({replaced: original.every(el => !el.isConnected), markup: snapshot(specimens(interactive))});
                    });
                    observer.observe(document.body, {subtree: true, childList: true, attributes: true});
                  });
                  return snapshot(original);
                }
                """);
        }
        finally
        {
            resume.TrySetResult();
        }

        Assert.Equal(22, before.Length);
        await Expect(main).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30000 });
        Assert.True(await page.EvaluateAsync<bool>("async () => (await window.firstInteractivePatterns).replaced"));
        Assert.Equal(before, await page.EvaluateAsync<string[]>("async () => (await window.firstInteractivePatterns).markup"));
    }
}
