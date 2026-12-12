using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Forms;

// Form ownership is per control: a host's form= reaches every native control that submits a value, so the value posts
// with the form it names and not with the form around it. The combobox is static in one mode and interactive in the others.
public sealed class FormOwnerTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public async Task EachInputPostsWithTheFormItNamesAndNotWithTheFormAroundIt(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "form-owner");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);

        string[] named = await FormDataAsync(page, "#form-owner-b");
        Assert.Equal(
        [
            "text=hello", "number=7", "select=fr", "checkbox=true",
            "single=ada", "single-read-only=jonas", "multiple=ada", "multiple=priya", "multiple-read-only=jonas", "multiple-read-only=priya",
            "slider=30", "slider-read-only=40", "radio=public", "segment=two", "grid=articles:edit",
        ], named);
        Assert.Empty(await FormDataAsync(page, "#form-owner-a"));
    }

    private static Task<string[]> FormDataAsync(IPage page, string form) => page.Locator(form).EvaluateAsync<string[]>("""
        form => [...new FormData(form)].map(([name, value]) => `${name}=${value}`)
        """);
}
