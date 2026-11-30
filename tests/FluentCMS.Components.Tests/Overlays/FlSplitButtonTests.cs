using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlSplitButtonTests : IDisposable
{
    private readonly BunitContext _context = new();

    private static readonly RenderFragment Items = builder =>
    {
        builder.OpenComponent<FlMenuItem>(0);
        builder.AddComponentParameter(1, nameof(FlMenuItem.ChildContent), (RenderFragment)(content => content.AddContent(0, "Save as a copy")));
        builder.CloseComponent();
    };

    private IRenderedComponent<FlSplitButton> Render(Action<ComponentParameterCollectionBuilder<FlSplitButton>>? more = null, string? id = "save",
        string toggleLabel = "More ways to save", RenderFragment? menu = null) =>
        _context.Render<FlSplitButton>(p =>
        {
            p.Add(c => c.ToggleLabel, toggleLabel).Add(c => c.Menu, menu ?? Items).AddChildContent("Save");
            if (id is not null)
            {
                p.AddUnmatched("id", id);
            }
            more?.Invoke(p);
        });

    [Fact]
    public void TwoButtonsWithTwoNamesStandBeforeTheMenuAndOnlyTheToggleNamesIt()
    {
        var cut = Render(p => p.Add(c => c.Icon, FlIcons.Save).AddUnmatched("class", "extra").AddUnmatched("data-x", "1").AddUnmatched("ROLE", "toolbar"));

        var group = cut.Find("div#save[data-x='1']");
        Assert.Equal("fl-split-button extra", group.ClassName);
        Assert.Equal(("group", "save__action"), (group.GetAttribute("role"), group.GetAttribute("aria-labelledby")));
        Assert.Equal(["button", "button"], group.Children.Select(child => child.LocalName));

        var action = cut.Find("button#save__action");
        Assert.Equal("fl-button fl-split-button__action", action.ClassName);
        Assert.Equal("Save", action.TextContent.Trim());
        Assert.Equal("button", action.GetAttribute("type"));
        Assert.Empty(cut.FindAll("#save__action[popovertarget], #save__action[aria-haspopup], #save__action[aria-expanded]"));

        var toggle = cut.Find("button#save__toggle");
        Assert.Equal("fl-button fl-button--icon fl-split-button__toggle", toggle.ClassName);
        Assert.Equal(("button", "More ways to save", "save__menu", "menu"),
            (toggle.GetAttribute("type"), toggle.GetAttribute("aria-label"), toggle.GetAttribute("popovertarget"), toggle.GetAttribute("aria-haspopup")));
        Assert.Empty(toggle.TextContent.Trim());
        // The script keeps the state of the toggle, so no render can leave a stale one.
        Assert.False(toggle.HasAttribute("aria-expanded"));

        var menu = cut.Find("div#save__menu");
        Assert.Equal("save__menu", group.NextElementSibling!.Id);
        Assert.Equal("fl-menu fl-menu--end", menu.ClassName);
        Assert.Equal(("", "menu", "More ways to save"), (menu.GetAttribute("popover"), menu.GetAttribute("role"), menu.GetAttribute("aria-label")));
        Assert.Equal("Save as a copy", menu.QuerySelector("button.fl-menu__item[role='menuitem']")!.TextContent.Trim());
    }

    [Fact]
    public async Task TheActionRunsTheCallbackAndTheToggleHasNone()
    {
        int saves = 0;
        var cut = Render(p => p.Add(c => c.OnClick, () => saves++));

        await cut.Find("#save__action").ClickAsync(new MouseEventArgs());
        Assert.Equal(1, saves);
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => cut.Find("#save__toggle").ClickAsync(new MouseEventArgs()));
        Assert.Equal(1, saves);
    }

    [Fact]
    public void TheVariantAndTheSizeGoToBothHalves()
    {
        var cut = Render(p => p.Add(c => c.Variant, FlButtonVariant.Primary).Add(c => c.Size, FlSize.Small));

        Assert.Equal("fl-split-button fl-split-button--primary", cut.Find("#save").ClassName);
        Assert.Equal("fl-button fl-button--primary fl-button--s fl-split-button__action", cut.Find("#save__action").ClassName);
        Assert.Equal("fl-button fl-button--primary fl-button--s fl-button--icon fl-split-button__toggle", cut.Find("#save__toggle").ClassName);
    }

    [Fact]
    public void TheActionMayBeALinkOrASubmitButtonAndCannotBeMadeAnInvokerOfTheMenu()
    {
        var attributes = new Dictionary<string, object>
        {
            ["name"] = "do", ["value"] = "save", ["class"] = "mine", ["ID"] = "other", ["popovertarget"] = "save__menu", ["PopoverTargetAction"] = "show",
        };
        var submit = Render(p => p.Add(c => c.Type, FlButtonType.Submit).Add(c => c.ActionAttributes, attributes)).Find("#save__action");
        Assert.Equal(("submit", "do", "save"), (submit.GetAttribute("type"), submit.GetAttribute("name"), submit.GetAttribute("value")));
        Assert.Equal("fl-button fl-split-button__action mine", submit.ClassName);
        Assert.False(submit.HasAttribute("popovertarget"));
        Assert.False(submit.HasAttribute("popovertargetaction"));
        Assert.Equal(6, attributes.Count);

        // A command for a dialog is the business of the action; a command aimed at the menu is not.
        var confirm = new Dictionary<string, object> { ["command"] = "show-modal", ["commandfor"] = "confirm" };
        var toMenu = new Dictionary<string, object> { ["command"] = "toggle-popover", ["CommandFor"] = "sly__menu" };
        Assert.Equal("confirm", Render(p => p.Add(c => c.ActionAttributes, confirm), id: "ask").Find("#ask__action").GetAttribute("commandfor"));
        Assert.False(Render(p => p.Add(c => c.ActionAttributes, toMenu), id: "sly").Find("#sly__action").HasAttribute("commandfor"));

        var link = Render(p => p.Add(c => c.Href, "entries/new"), id: "new");
        Assert.Equal("entries/new", link.Find("a#new__action.fl-split-button__action").GetAttribute("href"));
        Assert.Equal("button", link.Find("#new__toggle").LocalName);
    }

    [Fact]
    public void DisabledDisablesBothHalvesAndBusyLeavesTheActionInFocusWithTheToggleDisabled()
    {
        var disabled = Render(p => p.Add(c => c.Disabled, true));
        Assert.True(disabled.Find("#save__action").HasAttribute("disabled"));
        var toggle = disabled.Find("#save__toggle");
        Assert.True(toggle.HasAttribute("disabled"));
        Assert.False(toggle.HasAttribute("popovertarget"));

        var busy = Render(p => p.Add(c => c.Busy, true), id: "publish");
        var action = busy.Find("#publish__action");
        Assert.Equal(("true", "true"), (action.GetAttribute("aria-busy"), action.GetAttribute("aria-disabled")));
        Assert.False(action.HasAttribute("disabled"));
        Assert.NotNull(action.QuerySelector(".fl-button__spinner"));
        Assert.True(busy.Find("#publish__toggle").HasAttribute("disabled"));
    }

    [Fact]
    public void WithoutAnIdTheNameOfTheToggleGivesOneAndTwoOfAKindStayApart()
    {
        var first = Render(id: null);
        var second = Render(id: null);

        string firstId = first.Find(".fl-split-button").Id!;
        string secondId = second.Find(".fl-split-button").Id!;
        Assert.StartsWith("fl-split-button-more-ways-to-save_", firstId, StringComparison.Ordinal);
        Assert.Equal(firstId + "_2", secondId);
        Assert.Equal(secondId + "__menu", second.Find(".fl-split-button__toggle").GetAttribute("popovertarget"));
        Assert.NotNull(second.Find($"div.fl-menu[id='{secondId}__menu']"));
    }

    [Fact]
    public void TheHostMayNameTheGroupAndContradictoryParametersAreRefused()
    {
        var named = Render(p => p.AddUnmatched("aria-label", "Save the entry")).Find("#save");
        Assert.Equal("Save the entry", named.GetAttribute("aria-label"));
        Assert.False(named.HasAttribute("aria-labelledby"));
        var referenced = Render(p => p.AddUnmatched("aria-labelledby", "heading"), id: "other").Find("#other");
        Assert.Equal("heading", referenced.GetAttribute("aria-labelledby"));

        Assert.Contains("ToggleLabel", Assert.Throws<InvalidOperationException>(() => Render(toggleLabel: " ")).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Render(p => p.Add(c => c.Variant, FlButtonVariant.Subtle)));
        Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlSplitButton>(p => p.Add(c => c.ToggleLabel, "More").Add(c => c.Menu, Items)));
        Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlSplitButton>(p => p.Add(c => c.ToggleLabel, "More").AddChildContent("Save")));
    }

    public void Dispose() => _context.Dispose();
}
