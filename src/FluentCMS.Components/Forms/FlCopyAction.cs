using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components;

// Copy and Secret of a text input and a text area. The script copies and shows; an interactive component announces
// the result through the toast region (record 0012), and a static page hears the button's new name instead.
internal static class FlCopyAction
{
    // As many dots for every value, so that the mask does not tell the length of the secret.
    internal const string Mask = "••••••••••••";

    // A component that will be interactive says so while it is prerendered too, so that both renders match.
    internal static string Mode(bool interactive) => interactive ? "announce" : "";

    internal static void Announce(IServiceProvider services, ChangeEventArgs args)
    {
        FlText? text = args.Value?.ToString() switch
        {
            "copied" => FlText.Copied,
            "refused" => FlText.CopyRefused,
            _ => null,
        };
        if (text is { } result)
        {
            services.GetService<IFlToastService>()?.Announce(services.GetText(result));
        }
    }
}
