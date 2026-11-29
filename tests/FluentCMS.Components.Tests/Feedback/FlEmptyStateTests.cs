using Bunit;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.Tests.Feedback;

public sealed class FlEmptyStateTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void ThePageFormHasAnIconATitleAHeadingTheHostChoseTextAndActions()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No projects yet").Add(e => e.HeadingLevel, 3)
            .Add(e => e.Icon, FlIcons.FolderOpen).Add(e => e.Text, "Create the first one to start.")
            .Add(e => e.Actions, (RenderFragment)(b => b.AddMarkupContent(0, "<a class=\"fl-button\" href=\"/new\">New project</a>"))));

        var root = cut.Find("div.fl-empty-state");
        Assert.Equal(["fl-empty-state__icon", "fl-empty-state__title", "fl-empty-state__text", "fl-empty-state__actions"], root.Children.Select(c => c.ClassName).ToArray());
        Assert.Equal("H3", cut.Find(".fl-empty-state__title").TagName);
        Assert.Equal("No projects yet", cut.Find("h3").TextContent);
        var icon = cut.Find(".fl-empty-state__icon svg");
        Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        Assert.Contains("fl-icon--l", icon.ClassName);
        Assert.False(root.HasAttribute("role"));
    }

    [Fact]
    public void WithNoHeadingLevelTheTitleIsAParagraphSoATableCellKeepsItsStructure()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No members").Add(e => e.Size, FlSize.Small).Add(e => e.Text, "Invite people."));

        Assert.Equal("P", cut.Find(".fl-empty-state__title").TagName);
        Assert.Empty(cut.FindAll("h1, h2, h3, h4, h5, h6"));
        Assert.Equal("fl-empty-state fl-empty-state--s", cut.Find(".fl-empty-state").ClassName);
    }

    [Fact]
    public void TheSmallFormUsesTheMediumIconAndOptionalPartsLeaveNoEmptyElements()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "You are up to date").Add(e => e.Size, FlSize.Small).Add(e => e.Icon, FlIcons.Bell));

        Assert.DoesNotContain("fl-icon--l", cut.Find("svg").ClassName);
        Assert.Empty(cut.FindAll(".fl-empty-state__text, .fl-empty-state__actions"));
        Assert.Equal(["fl-empty-state__icon", "fl-empty-state__title"], cut.Find(".fl-empty-state").Children.Select(c => c.ClassName).ToArray());
    }

    [Fact]
    public void AnnouncingAddsOneStatusRoleAndNothingNestedInsideIt()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No results").Add(e => e.Announce, true)
            .Add(e => e.Text, "No member matches weber."));

        Assert.Equal("status", cut.Find(".fl-empty-state").GetAttribute("role"));
        Assert.Single(cut.FindAll("[role]"));
    }

    [Fact]
    public void TextAndChildContentShareOneParagraph()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No results").Add(e => e.Text, "No member matches ").AddChildContent("<em>weber</em>."));

        Assert.Equal("No member matches weber.", cut.Find(".fl-empty-state__text").TextContent);
    }

    [Fact]
    public void HostClassAndAttributesAreKeptAndTheRoleIsNotTheHostsToSet()
    {
        var host = new Dictionary<string, object> { ["class"] = "extra", ["id"] = "empty-list", ["role"] = "alert" };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "None").Add(e => e.AdditionalAttributes, host));

        var root = cut.Find("#empty-list");
        Assert.Equal("fl-empty-state extra", root.ClassName);
        Assert.False(root.HasAttribute("role"));
    }

    [Fact]
    public void RerenderingFromEmptyToTextKeepsOneRoot()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No results"));
        cut.Render(p => p.Add(e => e.Title, "No results").Add(e => e.Text, "Try again.").Add(e => e.Icon, FlIcons.Search));

        Assert.Single(cut.FindAll(".fl-empty-state"));
        Assert.Equal("Try again.", cut.Find(".fl-empty-state__text").TextContent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ATitleWithoutTextIsRejected(string title) =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlEmptyState>(p => p.Add(e => e.Title, title)));

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(0)]
    public void HeadingLevelsOutsideTwoToSixAreRejected(int level) =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "x").Add(e => e.HeadingLevel, level)));

    [Fact]
    public void ALargeEmptyStateIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "x").Add(e => e.Size, FlSize.Large)));

    [Fact]
    public void InsideATableCellTheCellKeepsItsColumnSpanAndTheTableOneRow()
    {
        var cut = _context.Render<FlTable<string>>(p => p.Add(t => t.Rows, []).Add(t => t.RowId, row => row)
            .Add(t => t.Label, "Members").Add(t => t.Columns, [new FlColumn<string>("name", "Name", row => (RenderFragment)(b => b.AddContent(0, row)))])
            .Add(t => t.EmptyContent, (RenderFragment)(b =>
            {
                b.OpenComponent<FlEmptyState>(0);
                b.AddComponentParameter(1, nameof(FlEmptyState.Title), "No members");
                b.AddComponentParameter(2, nameof(FlEmptyState.Size), FlSize.Small);
                b.CloseComponent();
            })));

        var row = Assert.Single(cut.FindAll("tbody tr"));
        Assert.Equal("1", row.QuerySelector("td")!.GetAttribute("colspan"));
        Assert.Equal("P", row.QuerySelector("td .fl-empty-state__title")!.TagName);
        Assert.Empty(row.QuerySelectorAll("h1,h2,h3,h4,h5,h6"));
    }

    public void Dispose() => _context.Dispose();
}