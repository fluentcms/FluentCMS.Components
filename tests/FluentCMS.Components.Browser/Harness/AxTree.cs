using System.Text.Json;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// What the browser itself exposes to assistive technology, read from the platform's accessibility tree with the DevTools
// protocol (Chromium only). A role selector of Playwright is not a substitute: it is derived from the DOM and says a
// node is there that the platform leaves out of the tree.
public static class AxTree
{
    public static bool Available => RunSettings.Browser == "chromium";

    // The nodes the tree exposes (not ignored), as role and name.
    public static async Task<IReadOnlyList<(string Role, string Name)>> NodesAsync(IPage page)
    {
        ICDPSession session = await page.Context.NewCDPSessionAsync(page);
        try
        {
            await session.SendAsync("Accessibility.enable");
            JsonElement? result = await session.SendAsync("Accessibility.getFullAXTree");
            List<(string, string)> nodes = [];
            foreach (JsonElement node in result!.Value.GetProperty("nodes").EnumerateArray())
            {
                if (node.TryGetProperty("ignored", out JsonElement ignored) && ignored.GetBoolean())
                {
                    continue;
                }

                string role = node.TryGetProperty("role", out JsonElement r) && r.TryGetProperty("value", out JsonElement rv) ? rv.GetString() ?? "" : "";
                string name = node.TryGetProperty("name", out JsonElement n) && n.TryGetProperty("value", out JsonElement nv) ? nv.GetString() ?? "" : "";
                nodes.Add((role, name));
            }

            return nodes;
        }
        finally
        {
            await session.DetachAsync();
        }
    }

    public static async Task<int> CountAsync(IPage page, string role, string? name = null) =>
        (await NodesAsync(page)).Count(node => node.Role == role && (name is null || node.Name == name));
}
