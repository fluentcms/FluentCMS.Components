using Bunit;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlTooltipTests : IDisposable
{
    private readonly BunitContext _context = new();

    // The control of the host: an icon-only button that takes the attributes of the tooltip.
    private static RenderFragment<FlTooltipTrigger> IconButton(string label) => trigger => builder =>
    {
        builder.OpenComponent<FlButton>(0);
        builder.AddComponentParameter(1, nameof(FlButton.IconOnly), true);
        builder.AddComponentParameter(2, nameof(FlButton.Icon), FlIcons.Link);
        builder.AddComponentParameter(3, nameof(FlButton.Label), label);
        builder.AddMultipleAttributes(4, trigger.Attributes);
        builder.CloseComponent();
    };

    [Fact]
    public void TheControlKeepsItsNameAndListsTheTooltipAsItsDescription()
    {
        var cut = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Copy a link that every member can open")
            .Add(c => c.ChildContent, IconButton("Copy link")));

        var button = cut.Find("button.fl-button");
        var tooltip = cut.Find("div.fl-tooltip");
        Assert.Equal("Copy link", button.GetAttribute("aria-label"));
        Assert.False(button.HasAttribute("aria-labelledby"));
        Assert.Equal(tooltip.Id, button.GetAttribute("interestfor"));
        Assert.Equal(tooltip.Id, button.GetAttribute("aria-describedby"));
        Assert.StartsWith("fl-tooltip-", tooltip.Id, StringComparison.Ordinal);
        Assert.Equal("fl-tooltip", tooltip.ClassName);
        Assert.Equal("tooltip", tooltip.GetAttribute("role"));
        Assert.Equal("hint", tooltip.GetAttribute("popover"));
        Assert.Equal("Copy a link that every member can open", tooltip.TextContent);
        // The tooltip follows its control, and nothing wraps the two.
        Assert.Equal(tooltip.Id, button.NextElementSibling?.Id);
        Assert.Equal(["button", "div"], cut.Nodes.OfType<AngleSharp.Dom.IElement>().Select(node => node.LocalName));
        Assert.Empty(tooltip.Children);
    }

    [Fact]
    public void ATooltipThatRepeatsTheNameIsNotADescription()
    {
        var cut = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Bold").Add(c => c.Shortcut, "Ctrl+B").Add(c => c.RepeatsName, true)
            .Add(c => c.ChildContent, IconButton("Bold")));

        var button = cut.Find("button.fl-button");
        Assert.Equal("Bold", button.GetAttribute("aria-label"));
        Assert.Equal(cut.Find("div.fl-tooltip").Id, button.GetAttribute("interestfor"));
        Assert.False(button.HasAttribute("aria-describedby"));
        Assert.Equal("Ctrl+B", cut.Find("div.fl-tooltip > kbd.fl-tooltip__shortcut").TextContent);
        Assert.Equal("Bold", cut.Find("div.fl-tooltip").ChildNodes[0].TextContent);

        cut.Render(p => p.Add(c => c.RepeatsName, false).Add(c => c.Shortcut, " "));
        Assert.Equal(cut.Find("div.fl-tooltip").Id, cut.Find("button.fl-button").GetAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll("kbd"));
    }

    [Theory]
    [InlineData(FlTooltipPlacement.Above, "fl-tooltip")]
    [InlineData(FlTooltipPlacement.Below, "fl-tooltip fl-tooltip--below")]
    [InlineData(FlTooltipPlacement.Start, "fl-tooltip fl-tooltip--start")]
    [InlineData(FlTooltipPlacement.End, "fl-tooltip fl-tooltip--end")]
    public void PlacementIsAClassOfTheStylesheet(FlTooltipPlacement placement, string classes)
    {
        var cut = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit").Add(c => c.Placement, placement).Add(c => c.ChildContent, IconButton("Edit")));
        Assert.Equal(classes, cut.Find("div.fl-tooltip").ClassName);
    }

    [Fact]
    public void TheHostsIdWinsAndItsOtherAttributesStayWhileOwnedOnesAreKept()
    {
        var host = new Dictionary<string, object> { ["ID"] = "tip-edit", ["class"] = "extra", ["data-x"] = "1", ["ROLE"] = "status", ["popover"] = "auto" };
        var cut = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit").Add(c => c.AdditionalAttributes, host).Add(c => c.ChildContent, IconButton("Edit")));

        var tooltip = cut.Find("div.fl-tooltip[data-x='1']");
        Assert.Equal("tip-edit", tooltip.Id);
        Assert.Equal("fl-tooltip extra", tooltip.ClassName);
        Assert.Equal("tooltip", tooltip.GetAttribute("role"));
        Assert.Equal("hint", tooltip.GetAttribute("popover"));
        Assert.Equal("tip-edit", cut.Find("button").GetAttribute("interestfor"));
        Assert.Equal(5, host.Count);
    }

    [Fact]
    public void GeneratedIdsAreStableForATextAndNumberedWhenATextIsUsedAgain()
    {
        var first = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit").Add(c => c.ChildContent, IconButton("Edit")));
        var second = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit").Add(c => c.ChildContent, IconButton("Edit")));
        string firstId = first.Find("div.fl-tooltip").Id!;
        string secondId = second.Find("div.fl-tooltip").Id!;

        Assert.Equal(firstId + "_2", secondId);
        Assert.Equal(secondId, second.Find("button").GetAttribute("interestfor"));

        // A new text is a new id, and the control follows it in the same render.
        first.Render(p => p.Add(c => c.Text, "Rename"));
        string renamed = first.Find("div.fl-tooltip").Id!;
        Assert.NotEqual(firstId, renamed);
        Assert.Equal(renamed, first.Find("button").GetAttribute("interestfor"));
        Assert.Equal(renamed, first.Find("button").GetAttribute("aria-describedby"));

        // The id that was given up is free again.
        var third = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit").Add(c => c.ChildContent, IconButton("Edit")));
        Assert.Equal(firstId, third.Find("div.fl-tooltip").Id);
    }

    [Fact]
    public void AnUnavailableButtonShowsNoTooltipAndKeepsItsDescription()
    {
        RenderFragment<FlTooltipTrigger> disabled = trigger => builder =>
        {
            builder.OpenComponent<FlButton>(0);
            builder.AddComponentParameter(1, nameof(FlButton.Disabled), true);
            builder.AddComponentParameter(2, nameof(FlButton.ChildContent), (RenderFragment)(content => content.AddContent(0, "Undo")));
            builder.AddMultipleAttributes(3, trigger.Attributes);
            builder.CloseComponent();
        };
        var cut = _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Nothing to undo").Add(c => c.ChildContent, disabled));

        var button = cut.Find("button");
        Assert.False(button.HasAttribute("interestfor"));
        Assert.Equal(cut.Find("div.fl-tooltip").Id, button.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void RequiresATextAndAControl()
    {
        Assert.Contains("Text", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlTooltip>(p => p.Add(c => c.Text, " ").Add(c => c.ChildContent, IconButton("Edit")))).Message, StringComparison.Ordinal);
        Assert.Contains("ChildContent", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlTooltip>(p => p.Add(c => c.Text, "Edit"))).Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();
}
