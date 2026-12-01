using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlMenuTests : IDisposable
{
    private readonly BunitContext _context = new();

    private static RenderFragment Component<T>(RenderFragment? content, params (string Name, object? Value)[] parameters) where T : IComponent => builder =>
    {
        builder.OpenComponent<T>(0);
        foreach ((string name, object? value) in parameters)
        {
            builder.AddComponentParameter(1, name, value);
        }
        if (content is not null)
        {
            builder.AddComponentParameter(2, "ChildContent", content);
        }
        builder.CloseComponent();
    };

    private static RenderFragment Item(string text, params (string Name, object? Value)[] parameters) =>
        Component<FlMenuItem>(builder => builder.AddContent(0, text), parameters);

    private static RenderFragment Group(RenderFragment items, params (string Name, object? Value)[] parameters) =>
        Component<FlMenuGroup>(items, parameters);

    private static RenderFragment Join(params RenderFragment[] parts) => builder =>
    {
        for (int part = 0; part < parts.Length; part++)
        {
            builder.OpenRegion(part);
            parts[part](builder);
            builder.CloseRegion();
        }
    };

    private IRenderedComponent<FlMenu> Menu(RenderFragment content, string id = "actions", string? label = "Actions") =>
        _context.Render<FlMenu>(p => p.AddUnmatched("id", id).Add(c => c.Label, label).AddChildContent(content));

    [Fact]
    public void TheMenuIsANamedPopoverThatAButtonOpensByItsId()
    {
        var cut = _context.Render<FlMenu>(p => p.AddUnmatched("id", "actions").Add(c => c.Label, "Actions")
            .AddUnmatched("CLASS", "extra").AddUnmatched("data-x", "1").AddUnmatched("popover", "manual").AddUnmatched("ROLE", "list")
            .AddUnmatched("aria-labelledby", "other").AddChildContent(Item("Rename")));

        var menu = cut.Find("div#actions[data-x='1']");
        Assert.Equal("fl-menu extra", menu.ClassName);
        Assert.Equal("", menu.GetAttribute("popover"));
        Assert.Equal("menu", menu.GetAttribute("role"));
        Assert.Equal("Actions", menu.GetAttribute("aria-label"));
        Assert.False(menu.HasAttribute("aria-labelledby"));
        Assert.False(menu.HasAttribute("data-fl-overlay-open"));
        Assert.Single(menu.Children);

        cut.Render(p => p.Add(c => c.Align, FlMenuAlign.End));
        Assert.Equal("fl-menu fl-menu--end extra", cut.Find("div#actions").ClassName);
    }

    [Fact]
    public void TheMenuNeedsAnIdAndAName()
    {
        Assert.Contains("id", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlMenu>(p => p.Add(c => c.Label, "Actions").AddChildContent(Item("Rename")))).Message, StringComparison.Ordinal);
        Assert.Contains("Label", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlMenu>(p => p.AddUnmatched("id", "actions").Add(c => c.Label, " ").AddChildContent(Item("Rename")))).Message, StringComparison.Ordinal);

        var cut = _context.Render<FlMenu>(p => p.AddUnmatched("id", "actions").AddUnmatched("aria-labelledby", "actions-button").AddChildContent(Item("Rename")));
        var menu = cut.Find("div.fl-menu");
        Assert.Equal("actions-button", menu.GetAttribute("aria-labelledby"));
        Assert.False(menu.HasAttribute("aria-label"));
    }

    [Fact]
    public void AnItemIsAPlainButtonALinkOrASubmitButtonAndHasNoTabindexOfItsOwn()
    {
        var cut = Menu(Join(
            Item("Rename"),
            Item("Preview", ("Href", "drafts/12")),
            Item("Publish", ("Type", FlButtonType.Submit), ("name", "do"), ("value", "publish"), ("form", "draft"))));

        var items = cut.FindAll(".fl-menu__item");
        Assert.Equal(["button", "a", "button"], items.Select(item => item.LocalName));
        Assert.All(items, item => Assert.Equal("menuitem", item.GetAttribute("role")));
        Assert.Empty(cut.FindAll("[tabindex], [aria-checked], [aria-disabled], [disabled], .fl-menu__mark"));
        Assert.Equal("button", items[0].GetAttribute("type"));
        Assert.Equal("drafts/12", items[1].GetAttribute("href"));
        Assert.False(items[1].HasAttribute("type"));
        Assert.Equal("submit", items[2].GetAttribute("type"));
        Assert.Equal(("do", "publish", "draft"), (items[2].GetAttribute("name"), items[2].GetAttribute("value"), items[2].GetAttribute("form")));
        Assert.Equal("Rename", items[0].QuerySelector(".fl-menu__text")!.TextContent.Trim());
    }

    [Fact]
    public void ThePartsOfAnItemComeInTheOrderOfTheDesign()
    {
        var cut = Menu(Join(
            Item("Delete", ("Icon", FlIcons.Trash2), ("IconEnd", FlIcons.ExternalLink), ("Description", "For every member"), ("Shortcut", "Del"),
                ("Danger", true), ("aria-keyshortcuts", "Delete"), ("class", "extra")),
            Component<FlMenuSeparator>(null)));

        var item = cut.Find("button.fl-menu__item");
        Assert.Equal("fl-menu__item fl-menu__item--danger extra", item.ClassName);
        Assert.Equal("Delete", item.GetAttribute("aria-keyshortcuts"));
        Assert.Equal(["svg", "span", "kbd", "svg"], item.Children.Select(child => child.LocalName));
        Assert.All(item.QuerySelectorAll("svg"), icon => Assert.Equal("true", icon.GetAttribute("aria-hidden")));
        var text = item.QuerySelector(":scope > .fl-menu__text")!;
        Assert.StartsWith("Delete", text.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("For every member", text.QuerySelector(".fl-menu__description")!.TextContent);
        Assert.Equal("Del", item.QuerySelector("kbd.fl-menu__shortcut")!.TextContent);
        Assert.Equal("fl-menu__separator", cut.Find("div.fl-menu > hr").ClassName);
    }

    [Fact]
    public void ABadgeComesAfterTheTextAndBeforeTheShortcutAndIsPartOfTheName()
    {
        var cut = Menu(Item("Deutsch", ("Badge", "DE"), ("Shortcut", "Ctrl 3")));

        var item = cut.Find("button.fl-menu__item");
        Assert.Equal(["span", "span", "kbd"], item.Children.Select(child => child.LocalName));
        var badge = item.QuerySelector(":scope > .fl-menu__badge")!;
        Assert.Contains("fl-badge", badge.ClassList);
        Assert.Contains("fl-badge--square", badge.ClassList);
        Assert.Equal("DE", badge.TextContent);
        Assert.False(badge.HasAttribute("aria-hidden"));

        var none = Menu(Item("English", ("Badge", " ")));
        Assert.Empty(none.FindAll(".fl-menu__badge"));
    }

    [Fact]
    public async Task ADisabledItemKeepsItsPlaceAndItsFocusAndLosesEveryAction()
    {
        int clicks = 0;
        var cut = Menu(Join(
            Item("Move", ("Disabled", true), ("OnClick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++)),
                ("command", "show-modal"), ("commandfor", "confirm"), ("popovertarget", "other")),
            Item("Preview", ("Disabled", true), ("Href", "drafts/12"), ("target", "_blank")),
            Item("Publish", ("Disabled", true), ("Type", FlButtonType.Submit), ("formaction", "/publish"), ("name", "do")),
            Item("Owner", ("Disabled", true), ("Checked", true), ("CheckedChanged", EventCallback.Factory.Create<bool>(this, _ => clicks++)))));

        var items = cut.FindAll(".fl-menu__item");
        Assert.Equal(4, items.Count);
        foreach (var item in items)
        {
            // A button with aria-disabled takes focus, as the menu pattern asks; the disabled attribute would not.
            Assert.Equal("button", item.LocalName);
            Assert.Equal("button", item.GetAttribute("type"));
            Assert.Equal("true", item.GetAttribute("aria-disabled"));
            Assert.False(item.HasAttribute("disabled"));
            Assert.False(item.HasAttribute("aria-busy"));
            await Assert.ThrowsAsync<MissingEventHandlerException>(() => item.ClickAsync(new MouseEventArgs()));
        }
        Assert.Empty(cut.FindAll("[href], [command], [commandfor], [popovertarget], [formaction], [target]"));
        Assert.Equal("true", items[3].GetAttribute("aria-checked"));
        Assert.Equal(0, clicks);
    }

    [Theory]
    [InlineData("Chargement", "Chargement")]
    [InlineData(null, "Loading")]
    public async Task ABusyItemSaysThatItIsLoadingInTheWordsOfTheHostAndCannotBePressed(string? translation, string expected)
    {
        _context.Services.AddSingleton<IFlTextProvider>(new LoadingProvider(translation));
        int clicks = 0;
        var cut = Menu(Item("Sync", ("Busy", true), ("Icon", FlIcons.Copy), ("aria-description", "other"),
            ("OnClick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++))));

        var item = cut.Find("button.fl-menu__item");
        Assert.Equal(("true", "true", expected), (item.GetAttribute("aria-busy"), item.GetAttribute("aria-disabled"), item.GetAttribute("aria-description")));
        Assert.Equal("fl-icon fl-icon--spin", item.Children[^1].ClassName);
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => item.ClickAsync(new MouseEventArgs()));
        Assert.Equal(0, clicks);

        var disabled = Menu(Item("Sync", ("Busy", true), ("Disabled", true)), id: "other").Find("button.fl-menu__item");
        Assert.False(disabled.HasAttribute("aria-busy"));
        Assert.False(disabled.HasAttribute("aria-description"));
        Assert.Empty(disabled.QuerySelectorAll(".fl-icon--spin"));
    }

    [Fact]
    public async Task ACheckItemAsksTheHostAndDrawsOnlyWhatTheHostPassesBack()
    {
        List<bool> asked = [];
        int clicks = 0;
        RenderFragment Owner(bool on) => Item("Owner", ("Checked", on), ("CheckedChanged", EventCallback.Factory.Create<bool>(this, asked.Add)),
            ("OnClick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++)));
        var cut = Menu(Owner(true));

        var item = cut.Find("button.fl-menu__item");
        Assert.Equal(("menuitemcheckbox", "true", "button"), (item.GetAttribute("role"), item.GetAttribute("aria-checked"), item.GetAttribute("type")));
        Assert.Equal("fl-icon fl-menu__mark", item.Children[0].ClassName);

        // The host did not change Checked, so nothing changes: the state is the host's.
        await item.ClickAsync(new MouseEventArgs());
        Assert.Equal([false], asked);
        Assert.Equal(1, clicks);
        Assert.Equal("true", cut.Find("button.fl-menu__item").GetAttribute("aria-checked"));

        cut.Render(p => p.AddChildContent(Owner(false)));
        Assert.Equal("false", cut.Find("button.fl-menu__item").GetAttribute("aria-checked"));
        await cut.Find("button.fl-menu__item").ClickAsync(new MouseEventArgs());
        Assert.Equal([false, true], asked);

        // With no callback, as in static rendering, the item has nothing to run.
        var still = Menu(Item("Owner", ("Checked", false)), id: "other").Find("button.fl-menu__item");
        Assert.Equal("false", still.GetAttribute("aria-checked"));
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => still.ClickAsync(new MouseEventArgs()));
    }

    [Fact]
    public async Task AChoiceAsksItsGroupOnlyForAChangeAndTheGroupDrawsTheValueOfTheHost()
    {
        List<string?> asked = [];
        RenderFragment Density(string? value) => Group(
            Join(Item("Comfortable", ("Choice", "comfortable")), Item("Compact", ("Choice", "compact"), ("Href", "?rows=compact"))),
            ("Label", "Density"), ("Value", value), ("ValueChanged", EventCallback.Factory.Create<string?>(this, asked.Add)));
        var cut = Menu(Density("comfortable"), id: "view");

        var items = cut.FindAll(".fl-menu__item");
        Assert.All(items, item => Assert.Equal("menuitemradio", item.GetAttribute("role")));
        Assert.Equal(["true", "false"], items.Select(item => item.GetAttribute("aria-checked")));
        Assert.Equal("a", items[1].LocalName);
        Assert.All(items, item => Assert.NotNull(item.QuerySelector(":scope > .fl-menu__mark")));

        await items[0].ClickAsync(new MouseEventArgs());
        Assert.Empty(asked);
        await items[1].ClickAsync(new MouseEventArgs());
        Assert.Equal(["compact"], asked);
        Assert.Equal(["true", "false"], cut.FindAll(".fl-menu__item").Select(item => item.GetAttribute("aria-checked")));

        cut.Render(p => p.AddChildContent(Density("compact")));
        Assert.Equal(["false", "true"], cut.FindAll(".fl-menu__item").Select(item => item.GetAttribute("aria-checked")));
        cut.Render(p => p.AddChildContent(Density(null)));
        Assert.Equal(["false", "false"], cut.FindAll(".fl-menu__item").Select(item => item.GetAttribute("aria-checked")));
    }

    [Fact]
    public void AGroupIsNamedByItsLabelUnderAnIdThatStartsWithTheIdOfTheMenu()
    {
        var first = Menu(Join(
            Group(Item("Owner"), ("Label", "Columns"), ("class", "extra"), ("ROLE", "list")),
            Group(Item("Compact"), ("aria-label", "Density"))), id: "row-1-menu");
        var second = Menu(Group(Item("Owner"), ("Label", "Columns")), id: "row-2-menu");

        var groups = first.FindAll("div.fl-menu__group");
        Assert.Equal("fl-menu__group extra", groups[0].ClassName);
        Assert.All(groups, group => Assert.Equal("group", group.GetAttribute("role")));
        var label = groups[0].QuerySelector(":scope > .fl-menu__label")!;
        Assert.Equal("Columns", label.TextContent);
        Assert.StartsWith("row-1-menu__label-", label.Id, StringComparison.Ordinal);
        Assert.Equal(label.Id, groups[0].GetAttribute("aria-labelledby"));
        Assert.Equal(["div", "button"], groups[0].Children.Select(child => child.LocalName));

        Assert.False(groups[1].HasAttribute("aria-labelledby"));
        Assert.Equal("Density", groups[1].GetAttribute("aria-label"));
        Assert.Empty(groups[1].QuerySelectorAll(".fl-menu__label"));

        // Without a Label the reference of the host names the group; with one, the label does.
        var named = Menu(Join(
            Group(Item("Owner"), ("aria-labelledby", "elsewhere")),
            Group(Item("Compact"), ("Label", "Density"), ("aria-labelledby", "elsewhere"))), id: "third").FindAll("div.fl-menu__group");
        Assert.Equal("elsewhere", named[0].GetAttribute("aria-labelledby"));
        Assert.StartsWith("third__label-", named[1].GetAttribute("aria-labelledby"), StringComparison.Ordinal);

        Assert.StartsWith("row-2-menu__label-", second.Find(".fl-menu__label").Id, StringComparison.Ordinal);
    }

    [Fact]
    public void ContradictoryParametersAreRefused()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlMenuItem>());
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlMenuGroup>(p => p.Add(c => c.Label, "Columns")));
        Assert.Contains("FlMenuGroup", Assert.Throws<InvalidOperationException>(() => Menu(Item("Compact", ("Choice", "compact")))).Message, StringComparison.Ordinal);
        Assert.Contains("not both", Assert.Throws<InvalidOperationException>(() =>
            Menu(Group(Item("Compact", ("Choice", "compact"), ("Checked", true))))).Message, StringComparison.Ordinal);
        Assert.Contains("link", Assert.Throws<InvalidOperationException>(() =>
            Menu(Item("Publish", ("Href", "publish"), ("Type", FlButtonType.Submit)))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHostCannotTakeOverWhatTheItemOwns()
    {
        var host = new Dictionary<string, object>
        {
            ["ROLE"] = "button", ["tabindex"] = "0", ["aria-checked"] = "mixed", ["aria-disabled"] = "true", ["aria-busy"] = "true",
            ["TYPE"] = "submit", ["disabled"] = true, ["HREF"] = "elsewhere", ["data-x"] = "1", ["id"] = "rename",
        };
        var cut = Menu(Item("Rename", ("AdditionalAttributes", host)));

        var item = cut.Find("button#rename[data-x='1']");
        Assert.Equal(("menuitem", "button"), (item.GetAttribute("role"), item.GetAttribute("type")));
        Assert.Empty(cut.FindAll("[tabindex], [aria-checked], [aria-disabled], [aria-busy], [disabled], [href]"));
        Assert.Equal(10, host.Count);

        // What the item does not own passes, on a button and on a link: here a description of an item at rest.
        var described = Menu(Join(
            Item("Rename", ("aria-description", "Opens a field"), ("aria-describedby", "hint")),
            Item("Preview", ("Href", "drafts/12"), ("aria-description", "Opens a new page"))), id: "other").FindAll(".fl-menu__item");
        Assert.Equal(("Opens a field", "hint"), (described[0].GetAttribute("aria-description"), described[0].GetAttribute("aria-describedby")));
        Assert.Equal("Opens a new page", described[1].GetAttribute("aria-description"));
    }

    public void Dispose() => _context.Dispose();

    private sealed class LoadingProvider(string? translation) : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Loading ? translation : throw new InvalidOperationException();
    }
}
