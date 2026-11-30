using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace FluentCMS.Components;

// The one way a control moves focus to its native element. It asks only where the page is interactive and the element
// was rendered and can take focus, and answers false where it did not ask or the element has left the document, so a
// host can choose another target. It never runs by itself, so a render does not take focus from anywhere. In WebAssembly
// OnAfterRenderAsync runs in the same browser task as the render, before the script has answered it, such as by showing
// the panel of a tab that .NET selected; yielding first lets the script finish, so the element can take focus.
internal static class FlFocus
{
    internal static async ValueTask<bool> FocusAsync(bool interactive, bool focusable, ElementReference? element, bool preventScroll)
    {
        if (!interactive || !focusable || element is not { Context: not null } target)
        {
            return false;
        }
        await Task.Yield();
        try
        {
            await target.FocusAsync(preventScroll);
            return true;
        }
        catch (JSException)
        {
            return false;
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }
}
