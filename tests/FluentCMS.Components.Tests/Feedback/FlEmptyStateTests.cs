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
    [InlineData(7)]
    [InlineData(0)]
    public void HeadingLevelsOutsideOneToSixAreRejected(int level) =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "x").Add(e => e.HeadingLevel, level)));

    [Fact]
    public void AtLevelOneTheTitleIsAnH1TheHostCanFocusButNotATabStop()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Page not found").Add(e => e.HeadingLevel, 1));

        var title = cut.Find(".fl-empty-state__title");
        Assert.Equal("H1", title.TagName);
        Assert.Equal("-1", title.GetAttribute("tabindex"));
        Assert.False(title.HasAttribute("id"));
    }

    [Fact]
    public void AtLevelOneTheTitleTakesItsIdFromTheHostId()
    {
        var host = new Dictionary<string, object> { ["id"] = "not-found" };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Page not found").Add(e => e.HeadingLevel, 1).Add(e => e.AdditionalAttributes, host));

        Assert.Equal("not-found-title", cut.Find("h1.fl-empty-state__title").GetAttribute("id"));
        Assert.Equal("not-found", cut.Find(".fl-empty-state").GetAttribute("id"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AtLevelOneAnEmptyOrBlankHostIdGivesTheTitleNoId(string id)
    {
        var host = new Dictionary<string, object> { ["id"] = id };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Page not found").Add(e => e.HeadingLevel, 1).Add(e => e.AdditionalAttributes, host));

        Assert.False(cut.Find("h1").HasAttribute("id"));
    }

    [Fact]
    public void AtLevelOneTheHostIdIsReadInAnyLetterCase()
    {
        var host = new Dictionary<string, object> { ["ID"] = "not-found" };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Page not found").Add(e => e.HeadingLevel, 1).Add(e => e.AdditionalAttributes, host));

        Assert.Equal("not-found-title", cut.Find("h1").GetAttribute("id"));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(null)]
    public void BelowLevelOneTheTitleHasNoIdAndNoTabIndex(int? level)
    {
        var host = new Dictionary<string, object> { ["id"] = "empty" };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "None").Add(e => e.HeadingLevel, level).Add(e => e.AdditionalAttributes, host));

        var title = cut.Find(".fl-empty-state__title");
        Assert.Equal(level is { } l ? "H" + l : "P", title.TagName);
        Assert.Equal(["class"], title.Attributes.Select(a => a.Name).ToArray());
    }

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

    [Fact]
    public void BusyWithNoIconDrawsOneSpinnerInTheIconFrame()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Signing you in").Add(e => e.Busy, true));

        Assert.Equal(["fl-empty-state__icon", "fl-empty-state__title"], cut.Find(".fl-empty-state").Children.Select(c => c.ClassName).ToArray());
        var spinner = Assert.Single(cut.FindAll(".fl-empty-state__icon svg"));
        Assert.Contains("fl-icon--spin", spinner.ClassList);
        Assert.Equal("true", spinner.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void BusyDrawsTheSpinnerInThePlaceOfTheIcon()
    {
        var spinner = _context.Render<FlIcon>(p => p.Add(i => i.Icon, FlIcons.LoaderCircle)).Find("svg").InnerHtml;
        var users = _context.Render<FlIcon>(p => p.Add(i => i.Icon, FlIcons.Users)).Find("svg").InnerHtml;
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Loading members").Add(e => e.Icon, FlIcons.Users).Add(e => e.Busy, true));

        var icon = Assert.Single(cut.FindAll(".fl-empty-state__icon svg"));
        Assert.Contains("fl-icon--spin", icon.ClassList);
        Assert.Equal(spinner, icon.InnerHtml);
        Assert.NotEqual(users, icon.InnerHtml);
    }

    [Theory]
    [InlineData(FlSize.Medium, "fl-icon fl-icon--l fl-icon--spin")]
    [InlineData(FlSize.Small, "fl-icon fl-icon--spin")]
    public void TheSpinnerHasTheSizeOfTheIconOfItsState(FlSize size, string classes)
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Preparing the export").Add(e => e.Size, size).Add(e => e.Busy, true));

        Assert.Equal(classes, cut.Find(".fl-empty-state__icon svg").ClassName);
    }

    [Fact]
    public void BusyAddsNoRoleAndNoBusyState()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Signing you in").Add(e => e.Busy, true));

        Assert.Empty(cut.FindAll("[role], [aria-busy], [aria-live]"));
    }

    [Fact]
    public void BusyAndAnnounceKeepOneStatusRole()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Signing you in").Add(e => e.Busy, true).Add(e => e.Announce, true));

        Assert.Equal("status", cut.Find(".fl-empty-state").GetAttribute("role"));
        Assert.Single(cut.FindAll("[role]"));
        Assert.Empty(cut.FindAll("[aria-busy]"));
    }

    [Fact]
    public void NotBusyIsTheMarkupOfAStateWithItsIcon()
    {
        var plain = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No members").Add(e => e.Icon, FlIcons.Users));
        var idle = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "No members").Add(e => e.Icon, FlIcons.Users).Add(e => e.Busy, false));

        idle.MarkupMatches(plain.Markup);
        Assert.Empty(idle.FindAll(".fl-icon--spin"));
    }

    [Fact]
    public void BusyAtLevelOneKeepsTheIdAndTabIndexOfTheTitle()
    {
        var host = new Dictionary<string, object> { ["id"] = "sign-in" };
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Signing you in").Add(e => e.HeadingLevel, 1).Add(e => e.Busy, true).Add(e => e.AdditionalAttributes, host));

        var title = cut.Find("h1.fl-empty-state__title");
        Assert.Equal("sign-in-title", title.GetAttribute("id"));
        Assert.Equal("-1", title.GetAttribute("tabindex"));
    }

    [Fact]
    public void WhenBusyEndsTheIconOfTheHostTakesTheSpinnersPlace()
    {
        var cut = _context.Render<FlEmptyState>(p => p.Add(e => e.Title, "Signed in").Add(e => e.Icon, FlIcons.Check).Add(e => e.Busy, true));
        cut.Render(p => p.Add(e => e.Title, "Signed in").Add(e => e.Icon, FlIcons.Check).Add(e => e.Busy, false));

        Assert.Equal("fl-icon fl-icon--l", Assert.Single(cut.FindAll(".fl-empty-state__icon svg")).ClassName);
    }

    public void Dispose() => _context.Dispose();
}