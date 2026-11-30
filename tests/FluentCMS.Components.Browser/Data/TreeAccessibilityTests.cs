using System.Text.Json;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Data;

public sealed class TreeAccessibilityTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, "tree");

    // What the browser hands to assistive technology, read from its own tree: the name of an item is its row, without
    // the items inside it, and each item has its level and its states.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NamesLevelsAndStatesReachTheAccessibilityTree(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree");
        IPage page = sample.Page;
        ILocator files = page.Locator("#tree-files");
        await Expect(files).ToHaveRoleAsync(AriaRole.Tree);
        await Expect(files).ToHaveAccessibleNameAsync("Files");
        await Expect(page.Locator("#tree-shares [data-fl-tree-item='reports-answer']")).ToBeVisibleAsync();

        // In the page: every item says where it is and what it is.
        string[] items = await files.Locator("[role='treeitem']").EvaluateAllAsync<string[]>("""
            els => els.map(el => [el.dataset.flTreeItem, el.getAttribute('aria-level'), el.getAttribute('aria-expanded'), el.getAttribute('aria-selected'),
              el.getAttribute('aria-disabled')].join(' '))
            """);
        Assert.Equal(
        [
            "projects 1 true false ", "website 2 true false ", "brief 3  true ", "wireframes 3 false false ", "budget 3  false ",
            "billing 2 false false ", "archive 2 false false ", "invoices 1 false false ", "members 1  false ", "restricted 1  false true",
        ], items);
        await Expect(files.Locator("[data-fl-tree-item='projects']")).ToHaveAccessibleNameAsync("Projects 3 items");
        await Expect(files.Locator("[data-fl-tree-item='brief']")).ToHaveAccessibleNameAsync("Brief.pdf");
        await Expect(files.Locator(".fl-tree__toggle:not([aria-hidden='true'])")).ToHaveCountAsync(0);

        if (!AxTree.Available)
        {
            return;
        }

        IReadOnlyList<TreeNode> nodes = await TreeItemsAsync(page);
        TreeNode projects = Assert.Single(nodes, node => node.Name == "Projects 3 items");
        Assert.Equal((1, true, false), (projects.Level, projects.Expanded, projects.Selected));
        TreeNode website = Assert.Single(nodes, node => node.Name == "Website redesign 14 items");
        Assert.Equal((2, true, false), (website.Level, website.Expanded, website.Selected));
        // The first of that name: the matrix of states holds more.
        TreeNode brief = nodes.First(node => node.Name == "Brief.pdf");
        Assert.Equal((3, null, true), (brief.Level, brief.Expanded, brief.Selected));
        TreeNode wireframes = Assert.Single(nodes, node => node.Name == "Wireframes 12 items");
        Assert.Equal((3, false, false), (wireframes.Level, wireframes.Expanded, wireframes.Selected));
        TreeNode restricted = Assert.Single(nodes, node => node.Name == "Restricted");
        Assert.True(restricted.Disabled);
        Assert.Equal(1, restricted.Level);
        // A link is an item of the tree with the name of its row. Chromium reports every item of a tree as not selected,
        // with or without aria-selected, so that state is checked in the page, where the link has no such attribute.
        TreeNode current = Assert.Single(nodes, node => node.Name == "Tree");
        Assert.Equal((2, null), (current.Level, current.Expanded));
        await Expect(page.Locator("#tree-pages [data-fl-tree-item='tree']")).ToHaveAttributeAsync("aria-current", "page");
        await Expect(page.Locator("#tree-pages [aria-selected]")).ToHaveCountAsync(0);
        Assert.Equal(1, await AxTree.CountAsync(page, "tree", "Files"));
        Assert.Equal(1, await AxTree.CountAsync(page, "tree", "Gallery pages"));
    }

    [Theory]
    [ModeData]
    public async Task ReflowsAt320AndKeepsItsTargetsInBothDensities(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, "tree", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Theme = "dark", Direction = "rtl",
            });
            IPage page = sample.Page;
            await Expect(page.Locator("#tree-files .fl-tree__label").First).ToBeVisibleAsync();
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await Wcag.AssertTargetSizesAsync(page);

            // The rows and the toggles are what the pointer presses; a toggle is not an element the target check knows.
            string[] small = await page.Locator("main ul.fl-tree :is(.fl-tree__row, .fl-tree__toggle)").EvaluateAllAsync<string[]>("""
                els => els.filter(el => el.checkVisibility()).map(el => el.getBoundingClientRect())
                  .filter(box => box.width < 24 || box.height < 24).map(box => `${box.width} by ${box.height}`)
                """);
            Assert.Empty(small);
            // A long name is cut inside its row; the row does not push the tree wider.
            Assert.True(await page.Locator("#tree-files").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task OpeningABranchIsStillUnderReducedMotionAndStatesShowInForcedColours(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "tree", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        KeyboardDriver keys = page.Keys();
        ILocator brief = page.Locator("#tree-files [data-fl-tree-item='brief']");
        ILocator wireframes = page.Locator("#tree-files [data-fl-tree-item='wireframes']");
        // The branch that loads when the page starts has its items, so the page is at rest before it is watched.
        await Expect(page.Locator("#tree-shares [data-fl-tree-item='reports-answer']")).ToBeVisibleAsync();
        await TabStart.BeforeAsync(page, "#tree-files");
        await keys.TabAsync();
        await Expect(brief).ToBeFocusedAsync();

        // Focus is the ring on the row, also on the selected row, whose own outline is thinner and stays when focus has left it.
        await Expect(brief.Locator("> .fl-tree__row")).ToHaveCSSAsync("outline-style", "solid");
        await Expect(brief.Locator("> .fl-tree__row")).ToHaveCSSAsync("outline-width", "2px");
        // Focus goes to the branch first: the browser may scroll it into view, at once, and that is not the branch moving.
        await keys.PressAsync("ArrowDown");
        await Expect(wireframes).ToBeFocusedAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("ArrowRight");
            await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "true");
            await Expect(page.Locator("#tree-files [data-fl-tree-item='home']")).ToBeVisibleAsync();
        });
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await keys.PressAsync("ArrowLeft");
            await Expect(wireframes).ToHaveAttributeAsync("aria-expanded", "false");
        });
        await Expect(wireframes).ToBeFocusedAsync();
        await Expect(wireframes.Locator("> .fl-tree__row")).ToHaveCSSAsync("outline-width", "2px");
        await Expect(brief.Locator("> .fl-tree__row")).ToHaveCSSAsync("outline-style", "solid");
        await Expect(brief.Locator("> .fl-tree__row")).ToHaveCSSAsync("outline-width", "1px");
        await Expect(page.Locator("#tree-files [data-fl-tree-item='budget'] > .fl-tree__row")).ToHaveCSSAsync("outline-style", "none");
        // The spinner of a branch that loads stands still.
        Assert.Equal("none", await page.Locator("#tree-states .fl-tree__toggle > .fl-icon--spin").EvaluateAsync<string>("el => getComputedStyle(el).animationName"));
    }

    private sealed record TreeNode(string Name, int? Level, bool? Expanded, bool? Selected, bool Disabled);

    private static async Task<IReadOnlyList<TreeNode>> TreeItemsAsync(IPage page)
    {
        ICDPSession session = await page.Context.NewCDPSessionAsync(page);
        try
        {
            await session.SendAsync("Accessibility.enable");
            JsonElement? result = await session.SendAsync("Accessibility.getFullAXTree");
            List<TreeNode> nodes = [];
            foreach (JsonElement node in result!.Value.GetProperty("nodes").EnumerateArray())
            {
                if ((node.TryGetProperty("ignored", out JsonElement ignored) && ignored.GetBoolean())
                    || !node.TryGetProperty("role", out JsonElement role) || role.GetProperty("value").GetString() != "treeitem")
                {
                    continue;
                }

                Dictionary<string, JsonElement> properties = node.TryGetProperty("properties", out JsonElement list)
                    ? list.EnumerateArray().ToDictionary(property => property.GetProperty("name").GetString()!, property => property.GetProperty("value").GetProperty("value"))
                    : [];
                bool? Flag(string name) => properties.TryGetValue(name, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
                nodes.Add(new(
                    node.GetProperty("name").GetProperty("value").GetString() ?? "",
                    properties.TryGetValue("level", out JsonElement level) ? level.GetInt32() : null,
                    Flag("expanded"), Flag("selected"), Flag("disabled") == true));
            }

            return nodes;
        }
        finally
        {
            await session.DetachAsync();
        }
    }
}
