using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Layout;

internal static class NavigationLive
{
    // A navigation marks itself data-fl-live a tick after it becomes interactive; until then the script of the package
    // would also answer a group opened in a rail. A test that acts at once after takeover waits for the mark.
    internal static Task<IJSHandle> WaitForLiveAsync(this IPage page) => page.WaitForFunctionAsync("""
        () => document.querySelector('main[data-interactive="true"]') === null
          || [...document.querySelectorAll('main nav.fl-navigation')].every(nav => nav.hasAttribute('data-fl-live'))
        """);
}