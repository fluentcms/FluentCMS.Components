using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

// The look of every route of the inventory, held against the committed baselines. These rows judge
// pixels alone: what a control does, what axe finds and what a screen reader says are other tests.
// One class for each group of routes, since classes run side by side and rows of one class do not.

public sealed class FoundationsBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Foundations)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}

public sealed class FormsBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Forms)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}

public sealed class ContentBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Content)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}

public sealed class LayoutBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Layout)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}

public sealed class OverlaysBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Overlays)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}

public sealed class ScreensBaselineTests(GalleryFixture gallery)
{
    [Theory]
    [VisualData(VisualGroup.Screens)]
    public Task RouteMatchesItsBaselines(string path, RenderMode mode, string look) => RouteCapture.AssertAsync(gallery, path, mode, look);
}
