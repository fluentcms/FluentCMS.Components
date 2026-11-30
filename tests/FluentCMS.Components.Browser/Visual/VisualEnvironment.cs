using System.Text.Json;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Visual;

// What decides how the same page is drawn: the system, the build of the browser, and the fonts the
// browser found for the two font stacks of the library. It is stored beside the baselines.
public sealed record VisualEnvironment(string Platform, string Browser, string TextFont, string CodeFont)
{
    public const string FileName = "environment.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static async Task<VisualEnvironment> ReadAsync(GalleryFixture gallery)
    {
        VisualRoute tokens = VisualInventory.Route("tokens");
        await using GalleryPage sample = await VisualPage.OpenAsync(gallery, tokens, RenderMode.Static, Appearance.Light);
        // The font stacks name fonts by preference, so the font in use is only known to the browser.
        ICDPSession session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);
        await session.SendAsync("DOM.enable");
        await session.SendAsync("CSS.enable");
        int root = (await session.SendAsync("DOM.getDocument"))!.Value.GetProperty("root").GetProperty("nodeId").GetInt32();

        async Task<string> FontOfAsync(string selector)
        {
            int node = (await session.SendAsync("DOM.querySelector", new Dictionary<string, object> { ["nodeId"] = root, ["selector"] = selector }))!
                .Value.GetProperty("nodeId").GetInt32();
            Assert.True(node != 0, $"{sample.Page.Url} has no {selector} to read the font from.");
            JsonElement fonts = (await session.SendAsync("CSS.getPlatformFontsForNode", new Dictionary<string, object> { ["nodeId"] = node }))!
                .Value.GetProperty("fonts");
            return string.Join(", ", fonts.EnumerateArray().Select(font => font.GetProperty("familyName").GetString()).Order(StringComparer.Ordinal));
        }

        string platform = OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "other";
        return new VisualEnvironment(platform, $"{gallery.Browser.BrowserType.Name} {gallery.Browser.Version}", await FontOfAsync("main h1"), await FontOfAsync("main p code"));
    }

    public static VisualEnvironment? Load(string folder)
    {
        string path = Path.Combine(folder, FileName);
        return File.Exists(path) ? JsonSerializer.Deserialize<VisualEnvironment>(File.ReadAllText(path), Json) : null;
    }

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, FileName), JsonSerializer.Serialize(this, Json) + "\n");
    }
}
