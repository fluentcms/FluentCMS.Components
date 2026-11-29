using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class PaginationAccessibilityTests(GalleryFixture gallery)
{
    private const string LongSizeCaption = "Zeilenanzahlanzeigeseitengrößenauswahlvoreinstellungen";
    private const string FindCaption = """
        label => {
          const texts = document.createTreeWalker(label, NodeFilter.SHOW_TEXT);
          while (texts.nextNode()) {
            const text = texts.currentNode;
            if (text.data.trim() && !text.parentElement.closest('select')) return text;
          }
          throw new Error('The native size label has no caption.');
        }
        """;

    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "pagination");

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task RoomyPagerKeepsCaptionAndSelectOnTheSameRow(RenderMode mode)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions { Width = 1280, Direction = direction });
            ILocator label = sample.Page.Locator("#review-pages .fl-pagination__size");
            SizeLayout actual = await ReadLayoutAsync(label);
            Assert.True(actual.Inline, $"{direction}: caption and select are not adjacent: {actual}");
            Assert.InRange(actual.PagerHeight - actual.SelectHeight, -1, 1);
            Assert.True(actual.LabelWidth > actual.SelectWidth, $"{direction}: select fills the label: {actual}");
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task LongSizeCaptionWrapsAt320WithoutClippingTheNativeHitAreaOrForm(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions
        {
            Width = 320, Height = 640, Density = "compact", Direction = "rtl",
        });
        IPage page = sample.Page;
        ILocator label = page.Locator("#review-pages .fl-pagination__size");
        // Emulate the output of a long translation on the actual gallery label; bUnit verifies the provider itself.
        await label.EvaluateAsync($"(label, caption) => {{ ({FindCaption})(label).data = caption; }}", LongSizeCaption);
        ILocator select = label.Locator("select");
        await Expect(select).ToBeVisibleAsync();
        await Expect(select).ToHaveAccessibleNameAsync(LongSizeCaption);
        SizeLayout actual = await ReadLayoutAsync(label);
        Assert.True(actual.Contained && actual.DocumentWidth == actual.ViewportWidth, $"Caption or select spills outside its pager: {actual}");
        Assert.True(actual.SelectWidth >= 24 && actual.SelectHeight >= 24, $"Select target is too small: {actual}");
        await Wcag.AssertTargetSizesAsync(page);
        Assert.Equal("review-page-size", await select.EvaluateAsync<string>("el => el.form.id"));

        await select.ClickAsync();
        await select.PressAsync("Escape");
        await select.SelectOptionAsync("5");
        IResponse sized = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Apply page size" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "GET");
        Assert.True(sized.Ok);
        Assert.Contains("size=5", sized.Url, StringComparison.Ordinal);
        await Expect(page.Locator("#pagination-records li")).ToHaveTextAsync(["north review 2", "north review 4", "north review 6", "north review 8", "north review 10"]);
    }

    private static Task<SizeLayout> ReadLayoutAsync(ILocator label) => label.EvaluateAsync<SizeLayout>("label => { const caption = (" + FindCaption + ")(label);" + """
          const range = document.createRange();
          const text = caption.data;
          range.setStart(caption, text.length - text.trimStart().length);
          range.setEnd(caption, text.trimEnd().length);
          const words = range.getBoundingClientRect();
          const target = label.querySelector('select').getBoundingClientRect();
          const own = label.getBoundingClientRect();
          const pager = label.closest('nav').getBoundingClientRect();
          const fits = bounds => bounds.left >= own.left - 1 && bounds.right <= own.right + 1 &&
            bounds.top >= own.top - 1 && bounds.bottom <= own.bottom + 1;
          const inline = words.top < target.bottom && words.bottom > target.top && (getComputedStyle(label).direction === 'rtl'
            ? words.left >= target.right - 1 : words.right <= target.left + 1);
          const root = document.documentElement;
          return { inline, contained: [...range.getClientRects()].every(fits) && fits(target) && own.left >= pager.left - 1 && own.right <= pager.right + 1,
            pagerHeight: pager.height, labelWidth: own.width, selectWidth: target.width, selectHeight: target.height,
            documentWidth: root.scrollWidth, viewportWidth: root.clientWidth };
        }
        """);

    private sealed record SizeLayout
    {
        public bool Inline { get; set; }
        public bool Contained { get; set; }
        public double PagerHeight { get; set; }
        public double LabelWidth { get; set; }
        public double SelectWidth { get; set; }
        public double SelectHeight { get; set; }
        public int DocumentWidth { get; set; }
        public int ViewportWidth { get; set; }
    }

    [Theory]
    [ModeData]
    public async Task NarrowRtlKeepsSizeAndStepsOperableInBothDensities(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Theme = "dark", Direction = "rtl",
            });
            IPage page = sample.Page;
            ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-fl-density", density);
            await Expect(pager.Locator(".fl-pagination__page:visible")).ToHaveCountAsync(1);
            await Expect(pager.Locator("[aria-current=page]")).ToHaveAccessibleNameAsync("Page 1");
            await Expect(pager.Locator(".fl-pagination__step svg").Last).ToHaveCSSAsync("transform", "matrix(-1, 0, 0, 1, 0, 0)");
            await Expect(pager.GetByLabel("Rows per page")).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);

            if (mode.IsInteractive())
            {
                await pager.GetByLabel("Rows per page").FocusAsync();
                await page.Keyboard.PressAsync("Tab");
                await Expect(pager.Locator("[aria-current=page]")).ToBeFocusedAsync();
                await page.Keyboard.PressAsync("Tab");
                await Expect(pager.Locator(".fl-pagination__step").Last).ToBeFocusedAsync();
            }
            else
            {
                ILocator previous = pager.Locator(".fl-pagination__step").First;
                await Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");
                Assert.Null(await previous.GetAttributeAsync("href"));
                Assert.Equal(-1, await previous.EvaluateAsync<int>("el => el.tabIndex"));
            }
        }
    }

    [Theory]
    [ModeData]
    public async Task ForcedColourFocusAndReducedMotionHoldDuringAPress(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "pagination", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        ILocator pager = page.GetByRole(AriaRole.Navigation, new() { Name = "Review pages" });
        ILocator next = pager.Locator(".fl-pagination__step").Last;
        await next.ScrollIntoViewIfNeededAsync();
        await page.Keyboard.PressAsync("Tab");
        await next.FocusAsync();
        await Expect(next).ToBeFocusedAsync();
        await Expect(next).ToHaveCSSAsync("outline-style", "solid");
        await Expect(pager.Locator("[aria-current=page]")).ToHaveCSSAsync("border-block-start-style", "solid");

        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await next.HoverAsync();
            await page.Mouse.DownAsync();
            try
            {
                await Expect(pager.Locator(".fl-pagination__step:active")).ToHaveCountAsync(1);
            }
            finally
            {
                await page.Mouse.MoveAsync(1, 1);
                await page.Mouse.UpAsync();
            }
        });
    }
}
