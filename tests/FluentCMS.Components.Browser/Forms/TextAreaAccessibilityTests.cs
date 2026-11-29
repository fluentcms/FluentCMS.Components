using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Forms;

public sealed class TextAreaAccessibilityTests(GalleryFixture gallery)
{
    private const string Path = "text-area";

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public Task BothDensitiesReflowAndKeepEveryControlAtLeast24By24(RenderMode mode) =>
        FormsAccessibility.AssertDensitiesAsync(gallery, mode, Path);
}
