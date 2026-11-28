using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Data;

internal static class TabStart
{
    // Puts focus, and so the point where the next Tab starts, just before an element of the page. The page has dozens of
    // stops before the examples, and each one Tab passes costs a read of the focus; a test that is about one example
    // starts beside it instead.
    internal static Task BeforeAsync(IPage page, string selector) => page.EvaluateAsync("""
        selector => {
          const start = document.createElement('span');
          start.tabIndex = -1;
          document.querySelector(selector).before(start);
          start.focus();
          start.remove();
        }
        """, selector);
}
