using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

public sealed record FocusInfo(string Tag, string? Id, string? Role, string Snapshot)
{
    public override string ToString()
    {
        string prefix = $"- {Tag} ";
        string description = Snapshot.StartsWith(prefix, StringComparison.Ordinal) ? Snapshot[prefix.Length..] : Snapshot;
        return $"<{Tag}{(Id is null ? "" : "#" + Id)}{(Role is null ? "" : " role=" + Role)}> {description}";
    }
}

public static class KeyboardDriverExtensions
{
    public static KeyboardDriver Keys(this IPage page) => new(page);
}

// Uses the page with the keyboard alone and reads where focus is, so that a test of an ARIA
// pattern reads as the keys a person presses and the place focus must be after each.
//
//   KeyboardDriver keys = page.Keys();
//   await keys.TabToAsync("[role=tab]");
//   await keys.PressAsync("ArrowRight");
//   await keys.AssertFocusAsync("[role=tab][aria-selected=true]");
public sealed class KeyboardDriver(IPage page)
{
    private const float FocusTimeoutMs = 3000;

    // Focus is read from document.activeElement, as AssertFocusAsync and TabToAsync read it. Playwright's Firefox can leave
    // an element that lost focus without a blur and still matching :focus, so :focus may match two elements (#197).
    private const string ActiveEngine = "fl-active";
    private ILocator Focused => page.Locator($"{ActiveEngine}=element");

    // The fixture registers the engine once, before it launches a browser. It runs in Playwright's isolated world: an engine of
    // the page's own world takes an expect there too, and with JavaScript off Firefox never settles a promise in that world,
    // so the expect's first check, which Playwright gives no timeout, never returns (#241).
    internal static Task RegisterAsync(IPlaywright playwright) => playwright.Selectors.RegisterAsync(ActiveEngine, new()
    {
        ContentScript = true,
        Script = """
            {
              query(root) { return this.queryAll(root)[0] ?? null; },
              queryAll(root) {
                const doc = root.ownerDocument ?? root;
                const el = doc.activeElement;
                return el && el !== doc.body && el !== doc.documentElement && root.contains(el) ? [el] : [];
              }
            }
            """,
    });

    // Puts focus and the point where the next Tab starts at the top of the document. A page may
    // move focus when it loads (the gallery puts it on the heading), and browsers then differ
    // in where the first Tab goes.
    public async Task StartAtTopAsync() => await page.EvaluateAsync("""
        () => {
          const start = document.createElement('span');
          start.tabIndex = -1;
          document.body.prepend(start);
          start.focus();
          start.remove();
          scrollTo(0, 0);
        }
        """);

    public async Task PressAsync(string key) => await page.Keyboard.PressAsync(key);

    public async Task TabAsync() => await PressAsync("Tab");

    public async Task ShiftTabAsync() => await PressAsync("Shift+Tab");

    public async Task TypeAsync(string text) => await page.Keyboard.TypeAsync(text);

    // The text, the keys and the click on the element with the given id go out in one task, so all of them reach the
    // focused input before .NET can answer the text.
    public async Task TypeBeforeTheAnswerAsync(string text, string[] keys, string click = "") => await page.EvaluateAsync("""
        ([text, keys, click]) => {
          const input = document.activeElement;
          input.value = text;
          input.dispatchEvent(new Event('input', { bubbles: true }));
          for (const key of keys) input.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
          document.getElementById(click)?.click();
        }
        """, new object[] { text, keys, click });

    // The element that has focus; fails when focus is on no element, which is on the page itself.
    public async Task<FocusInfo> FocusAsync() =>
        await ReadFocusAsync() ?? throw Fail("Focus is on no element.");

    public Task AssertFocusNameAsync(string name) =>
        Assertions.Expect(Focused).ToHaveAccessibleNameAsync(name, new() { Timeout = FocusTimeoutMs });

    // Presses Tab until focus is on an element that matches, and fails with the stops it passed.
    // One round trip for the key and one for the check; the page keeps the stops, and only a failure describes them.
    public async Task TabToAsync(string selector, int maxPresses = 100)
    {
        for (int press = 0; press < maxPresses; press++)
        {
            await TabAsync();
            if (await page.EvaluateAsync<bool>(RecordStop, new { selector, first = press == 0 }))
            {
                return;
            }
        }

        List<string> stops = await DescribeStopsAsync();
        Assert.Fail($"Tab did not reach '{selector}' in {maxPresses} presses. Focus went through:{Environment.NewLine}  {string.Join($"{Environment.NewLine}  ", stops)}");
    }

    private const string RecordStop = """
        ({selector, first}) => {
          const el = document.activeElement;
          if (first || !window.flTabStops) window.flTabStops = [];
          window.flTabStops.push(el && el !== document.body && el !== document.documentElement ? el : null);
          return !!el?.matches(selector);
        }
        """;

    // Marks each element that took focus, so a locator can describe it as ReadFocusAsync describes focus.
    private async Task<List<string>> DescribeStopsAsync()
    {
        int[] marks = await page.EvaluateAsync<int[]>("""
            () => (window.flTabStops ?? []).map(el => {
              if (!el) return -1;
              if (!el.isConnected) return -2;
              if (!el.hasAttribute('data-fl-tab-stop')) el.setAttribute('data-fl-tab-stop', document.querySelectorAll('[data-fl-tab-stop]').length);
              return Number(el.getAttribute('data-fl-tab-stop'));
            })
            """);
        List<string> stops = [];
        foreach (int mark in marks)
        {
            stops.Add(mark switch
            {
                -1 => "(nothing)",
                -2 => "(an element since removed)",
                _ => (await DescribeAsync(page.Locator($"[data-fl-tab-stop='{mark}']")))?.ToString() ?? "(nothing)",
            });
        }

        return stops;
    }

    // Sample a known part of the focus treatment, not the whole control (a caret or text may change).
    // The point is halfway down the indicator's left edge; a negative offset samples an outer ring.
    public async Task TabToAndAssertPaintChangeAsync(string selector, int xFromLeft, ILocator? indicator = null)
    {
        indicator ??= page.Locator(selector);
        string before = await ReadPixelAsync(indicator, xFromLeft);
        await TabToAsync(selector);
        string after = await ReadPixelAsync(indicator, xFromLeft);
        Assert.True(before != after, $"Tab reached '{selector}', but the indicator pixel on {indicator} at x={xFromLeft} stayed {after}.");
        // A change has to be seen: RECIPE asks 3:1 of a mark that is needed, and focus is one.
        double contrast = Contrast(before, after);
        Assert.True(contrast >= 3, $"Tab reached '{selector}', but the indicator pixel on {indicator} at x={xFromLeft} went from {before} to {after}, {contrast:0.00}:1 where 3:1 is needed.");
    }

    private static double Contrast(string first, string second)
    {
        static double Luminance(string pixel)
        {
            double Channel(int start)
            {
                double value = Convert.ToInt32(pixel.Substring(start, 2), 16) / 255.0;
                return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
        }

        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    // Waits a moment for focus to settle, since a pattern may move it after the key press.
    public async Task AssertFocusAsync(string selector)
    {
        try
        {
            await page.WaitForFunctionAsync("selector => !!document.activeElement?.matches(selector)", selector, new PageWaitForFunctionOptions { Timeout = FocusTimeoutMs });
        }
        catch (TimeoutException)
        {
            Assert.Fail($"Focus should be on '{selector}' and is on {(await ReadFocusAsync())?.ToString() ?? "nothing"}.");
        }
    }

    private Task<FocusInfo?> ReadFocusAsync() => DescribeAsync(Focused);

    private static async Task<FocusInfo?> DescribeAsync(ILocator target)
    {
        string?[]? element = await target.EvaluateAllAsync<string?[]?>("([el]) => el ? [el.localName, el.id || null, el.getAttribute('role')] : null");
        if (element is null)
        {
            return null;
        }

        string snapshot = await target.AriaSnapshotAsync(new() { Depth = 1, Timeout = FocusTimeoutMs });
        return new FocusInfo(element[0]!, element[1], element[2], snapshot);
    }

    private async Task<string> ReadPixelAsync(ILocator indicator, int xFromLeft)
    {
        // Firefox scrolls to the caret of typed text after the type has returned; under load that scroll can land after
        // the one below and take the indicator out of the window again (#193).
        await Scrolling.AtRestAsync(page);
        await indicator.ScrollIntoViewIfNeededAsync();
        // The scroll that the Tab before may have started can still be moving the indicator.
        await Scrolling.AtRestAsync(page);
        var box = await indicator.BoundingBoxAsync() ?? throw Fail($"No visible box for {indicator}.");
        float x = MathF.Floor(box.X + xFromLeft), y = MathF.Floor(box.Y + box.Height / 2);
        var window = page.ViewportSize ?? throw Fail("The page has no viewport size.");
        if (x < 0 || x >= window.Width || y < 0 || y >= window.Height)
        {
            throw Fail($"The point read on {indicator} is at ({x}, {y}), outside the window of {window.Width}x{window.Height}.");
        }

        byte[] png = await page.ScreenshotAsync(new()
        {
            Clip = new() { X = x, Y = y, Width = 1, Height = 1 },
            Scale = ScreenshotScale.Css,
        });
        return await page.EvaluateAsync<string>("""
            async png => {
              const bytes = Uint8Array.from(atob(png), c => c.charCodeAt(0));
              const pixel = await createImageBitmap(new Blob([bytes], {type: 'image/png'}));
              const ctx = document.createElement('canvas').getContext('2d');
              ctx.drawImage(pixel, 0, 0);
              return '#' + Array.from(ctx.getImageData(0, 0, 1, 1).data, n => n.toString(16).padStart(2, '0')).join('');
            }
            """, Convert.ToBase64String(png));
    }

    private static Xunit.Sdk.XunitException Fail(string message) => new(message);
}
