using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// What a test of a dialog, a drawer, a menu or a popover asks of the page.
public static class Overlay
{
    public static Task<bool> IsOpenAsync(ILocator overlay) =>
        overlay.EvaluateAsync<bool>("el => el.localName === 'dialog' ? el.open : el.matches(':popover-open')");

    // A modal dialog; a popover, and a dialog that lost its place in the top layer, are not.
    public static Task<bool> IsModalAsync(ILocator overlay) => overlay.EvaluateAsync<bool>("el => el.matches(':modal')");

    // A control in a modal dialog that another modal dialog covers is inert as well. The WebKit build lets a script
    // focus such a control, although neither Tab nor a pointer reaches it (an engine fault, kept on the list of #142), so
    // there the control is judged by a pointer instead: a press at its middle lands on something else.
    public static async Task<bool> IsInertUnderAnotherModalAsync(ILocator control) => RunSettings.Browser == "webkit"
        ? await control.EvaluateAsync<bool>("""
            el => {
              const box = el.getBoundingClientRect();
              const x = box.left + box.width / 2, y = box.top + box.height / 2;
              if (x < 0 || y < 0 || x >= innerWidth || y >= innerHeight) throw new Error('The control is outside the window.');
              return !el.contains(document.elementFromPoint(x, y));
            }
            """)
        : await IsInertAsync(control);

    // Behind a modal dialog the page is inert, so a control in it cannot take focus. Focus is put back where it was,
    // which is the page itself after a press that gave a button no focus (WebKit).
    public static Task<bool> IsInertAsync(ILocator control) => control.EvaluateAsync<bool>("""
        el => {
          const before = document.activeElement;
          el.focus();
          const inert = document.activeElement !== el;
          if (!inert) el.blur();
          if (before && before !== document.body) before.focus();
          return inert;
        }
        """);

    // Tab never leaves a modal overlay for the page. Past its last control it may go to the browser's own interface,
    // which leaves nothing focused in the page.
    public static async Task AssertTabStaysInsideAsync(IPage page, string overlay, int presses = 12)
    {
        for (int press = 0; press < presses; press++)
        {
            await page.Keyboard.PressAsync("Tab");
            Assert.True(
                await page.EvaluateAsync<bool>("selector => document.activeElement === document.body || !!document.activeElement.closest(selector)", overlay),
                $"Tab reached the page behind '{overlay}'.");
        }
    }

    // The script moves focus when the toggle event of a close is delivered, a task after the close. This waits past
    // that event, so that an assertion of where focus stayed is not made before the script could have moved it.
    public static Task SettledAsync(IPage page) =>
        page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => setTimeout(done, 50)))");
}
