using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// Firefox and WebKit may scroll over several frames, after the call or the key that asked for it has returned. A test
// that measures a position, or judges what is in view, does so once the page has stopped scrolling.
public static class Scrolling
{
    // Waits until no scroll container of the page has moved for a number of frames. A scroll can start a frame or two
    // after the key that asked for it, so a judgement of what is in view waits for more of them.
    public static Task AtRestAsync(IPage page, int stillFrames = 3) => page.EvaluateAsync(Settled, stillFrames);

    // Brings an element into view at the given edge and waits for the page to stop.
    public static async Task IntoViewAsync(ILocator element, string block = "start")
    {
        await element.EvaluateAsync("(el, block) => el.scrollIntoView({ block })", block);
        await AtRestAsync(element.Page);
    }

    // A point that a pointer is sent to must be in the window: outside it, each engine does something else with the drag.
    public static void AssertInWindow(IPage page, double y, string what)
    {
        int height = page.ViewportSize?.Height ?? throw new InvalidOperationException("The page has no viewport size.");
        Assert.True(y > 0 && y < height, $"{what} is at {y:0} px, outside the window of {height} px.");
    }

    private const string Settled = """
        async stillFrames => {
          const offsets = () => [document.scrollingElement, ...document.querySelectorAll('*')]
            .filter(el => el && (el.scrollHeight > el.clientHeight || el.scrollWidth > el.clientWidth))
            .map(el => el.scrollTop + ',' + el.scrollLeft).join(';');
          let last = offsets();
          for (let still = 0, frames = 0; still < stillFrames && frames < 240; frames++) {
            await new Promise(resolve => requestAnimationFrame(resolve));
            const now = offsets();
            still = now === last ? still + 1 : 0;
            last = now;
          }
        }
        """;
}
