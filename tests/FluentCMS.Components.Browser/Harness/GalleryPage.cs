using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// A page of the gallery open in a context of its own. Dispose it to close the context, and the browser if the page has
// one of its own.
public sealed class GalleryPage(IBrowserContext context, IPage page, RenderMode? mode, string path, IBrowser? browser = null) : IAsyncDisposable
{
    public IPage Page { get; } = page;

    public RenderMode? Mode { get; } = mode;

    public string Path { get; } = path;

    // Closing a browser of its own closes the context with it.
    public ValueTask DisposeAsync() => new(browser is null ? context.CloseAsync() : browser.CloseAsync());
}
