using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlCheckboxGridTests : IDisposable
{
    private readonly BunitContext _context = new();
    private static readonly FlCheckboxGridItem[] Types = [new("articles", "Articles"), new("pages", "Pages")];
    private static readonly FlCheckboxGridItem[] Actions = [new("read", "Read"), new("edit", "Edit"), new("delete", "Delete")];
    private static readonly Grants Nothing = new();
    private static readonly FlCheckboxGridCell[] Marks =
    [
        new("articles", "read") { Note = "Given by the Readers role" },
        new("pages", "delete") { Locked = "Only an owner can grant this" },
        new("pages", "edit") { Note = "  ", Locked = "" },
    ];

    [Fact]
    public void NamesEachBoxByItsRowAndColumnAndPostsItsKeys()
    {
        var cut = Render(p => p.AddUnmatched("Name", "grants").Add(c => c.Value, ["articles:read", "pages:delete"]));

        Assert.Equal("Roles", cut.Find("[role=region]").GetAttribute("aria-label"));
        Assert.Equal("Roles", cut.Find("caption").TextContent);
        Assert.Equal("Type", cut.Find("thead th:first-child").TextContent);
        Assert.Equal(2, cut.FindAll("tbody th[scope=row]").Count);
        Assert.Equal(4, cut.FindAll("thead th[scope=col]").Count);

        var box = cut.Find("input[value='articles:edit']");
        Assert.Equal("grants", box.GetAttribute("name"));
        Assert.Equal("checkbox", box.GetAttribute("type"));
        Assert.Equal("roles__r0 roles__c1", box.GetAttribute("aria-labelledby"));
        Assert.Equal("Articles", cut.Find("#roles__r0").TextContent);
        Assert.Equal("Edit", cut.Find("#roles__c1").TextContent);
        Assert.False(box.HasAttribute("checked"));
        Assert.False(box.HasAttribute("aria-describedby"));
        Assert.True(cut.Find("input[value='articles:read']").HasAttribute("checked"));
        Assert.Null(box.GetAttribute("data-fl-grid-checked"));
        Assert.Equal("", cut.Find("table").GetAttribute("data-fl-checkbox-grid"));
    }

    [Fact]
    public void MarksANoteAndALockWithTextForAScreenReader()
    {
        var cut = Render(p => p.Add(c => c.Value, ["articles:read"])
            .Add(c => c.CellAction, cell => b => b.AddMarkupContent(0, $"<button type=\"button\">Limits of {cell.Value}</button>")));

        var noted = cut.Find("input[value='articles:read']");
        Assert.Equal("Given by the Readers role", cut.Find("#" + noted.GetAttribute("aria-describedby")).TextContent);
        Assert.Single(noted.ParentElement!.ParentElement!.QuerySelectorAll(".fl-checkbox-grid__note[aria-hidden=true]"));

        var locked = cut.Find("input[value='pages:delete']");
        Assert.Equal("true", locked.GetAttribute("aria-disabled"));
        Assert.False(locked.HasAttribute("disabled"));
        Assert.Equal("Only an owner can grant this", cut.Find("#" + locked.GetAttribute("aria-describedby")).TextContent);
        var lockCell = locked.ParentElement!.ParentElement!;
        Assert.Single(lockCell.QuerySelectorAll("svg.fl-checkbox-grid__lock[aria-hidden=true]"));
        Assert.Empty(lockCell.QuerySelectorAll(".fl-checkbox-grid__action"));

        // Blank marks are no marks.
        var blank = cut.Find("input[value='pages:edit']");
        Assert.False(blank.HasAttribute("aria-describedby"));
        Assert.False(blank.HasAttribute("aria-disabled"));

        Assert.Equal(5, cut.FindAll(".fl-checkbox-grid__action").Count);
        Assert.Equal("Limits of articles:read", cut.Find("input[value='articles:read']").ParentElement!.ParentElement!.QuerySelector(".fl-checkbox-grid__action")!.TextContent);
    }

    [Fact]
    public void TheBoxesThatTickAllAreHiddenForTheScriptAndShowTheirStateWithTranslatedNames()
    {
        _context.Services.AddSingleton<IFlTextProvider, GridTexts>();
        var cut = Render(p => p.Add(c => c.Value, ["articles:read", "articles:edit", "articles:delete", "pages:read", "pages:delete"]));

        var all = cut.FindAll("input[data-fl-grid-all]");
        Assert.Equal(5, all.Count);
        Assert.All(all, input => Assert.True(input.ParentElement!.HasAttribute("hidden")));
        Assert.All(all, input => Assert.False(input.HasAttribute("name")));

        var articles = cut.Find("input[aria-label='Tout Articles']");
        Assert.Equal("row", articles.GetAttribute("data-fl-grid-all"));
        Assert.True(articles.HasAttribute("checked"));
        Assert.False(articles.HasAttribute("data-fl-indeterminate"));

        // The locked box of Pages counts for neither its row nor its column.
        var pages = cut.Find("input[aria-label='Tout Pages']");
        Assert.False(pages.HasAttribute("checked"));
        Assert.True(pages.HasAttribute("data-fl-indeterminate"));
        var delete = cut.Find("input[aria-label='Tout Delete']");
        Assert.Equal("column", delete.GetAttribute("data-fl-grid-all"));
        Assert.Equal("2", delete.GetAttribute("data-fl-grid-column"));
        Assert.True(delete.HasAttribute("checked"));
        Assert.False(delete.HasAttribute("data-fl-indeterminate"));
        Assert.False(cut.Find("input[aria-label='Tout Edit']").HasAttribute("checked"));
        Assert.True(cut.Find("input[aria-label='Tout Edit']").HasAttribute("data-fl-indeterminate"));
    }

    [Fact]
    public void AColumnOfLockedBoxesCannotBeTickedAll()
    {
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, [Types[1]]).Add(c => c.Columns, Actions).Add(c => c.Cells, [Marks[1]]));

        Assert.True(cut.Find("input[aria-label='All in Delete']").HasAttribute("disabled"));
        Assert.False(cut.Find("input[aria-label='All in Read']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task ItProposesBoxesRowsAndColumnsWithoutChangingTheCallersList()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        IReadOnlyList<string> start = ["pages:delete", "articles:read", "elsewhere:read"];
        var cut = Render(p => p.Add(c => c.Value, start).Add(c => c.ValueChanged, proposals.Add));
        string version = cut.Find("table").GetAttribute("data-fl-checkbox-grid")!;
        Assert.Equal("true", cut.Find("input[value='articles:read']").GetAttribute("data-fl-grid-checked"));
        Assert.Equal("false", cut.Find("input[value='articles:edit']").GetAttribute("data-fl-grid-checked"));

        await cut.Find("input[value='articles:edit']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["articles:edit", "articles:read", "elsewhere:read", "pages:delete"], proposals[0].Order(StringComparer.Ordinal));
        Assert.Same(start, cut.Instance.Value);
        Assert.NotEqual(version, cut.Find("table").GetAttribute("data-fl-checkbox-grid"));

        await cut.Find("input[aria-label='All in Pages']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["articles:read", "elsewhere:read", "pages:delete", "pages:edit", "pages:read"], proposals[1].Order(StringComparer.Ordinal));

        await cut.Find("input[aria-label='All in Delete']").ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Equal(["articles:read", "elsewhere:read", "pages:delete"], proposals[2].Order(StringComparer.Ordinal));

        await cut.Find("input[aria-label='All in Read']").ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Equal(["elsewhere:read", "pages:delete"], proposals[3].Order(StringComparer.Ordinal));

        // A locked box has no handler, so it cannot propose itself.
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("input[value='pages:delete']").Change(new ChangeEventArgs { Value = false }));
        Assert.Equal(4, proposals.Count);
    }

    [Fact]
    public void DisabledDisablesEveryBoxAndProposesNothing()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        IReadOnlyList<string> start = ["articles:read"];
        var cut = Render(p => p.Add(c => c.Value, start).Add(c => c.ValueChanged, proposals.Add)
            .Add(c => c.Disabled, true));

        Assert.All(cut.FindAll("input"), input => Assert.True(input.HasAttribute("disabled")));
        Assert.False(cut.Find("input[value='pages:delete']").HasAttribute("aria-disabled"));
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("input[value='articles:edit']").Change(new ChangeEventArgs { Value = true }));
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("input[aria-label='All in Pages']").Change(new ChangeEventArgs { Value = true }));
        Assert.Empty(proposals);
    }

    [Fact]
    public async Task ItTakesPartInTheValidationOfItsForm()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var model = new Grants();
        var edit = new EditContext(model);
        var messages = new ValidationMessageStore(edit);
        var field = FieldIdentifier.Create(() => model.Granted);
        var changed = new List<FieldIdentifier>();
        edit.OnFieldChanged += (_, args) => changed.Add(args.FieldIdentifier);
        var cut = _context.Render<CascadingValue<EditContext>>(p => p.Add(c => c.Value, edit).AddChildContent<FlCheckboxGrid>(grid => grid
            .Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.Rows, Types).Add(c => c.Columns, Actions)
            .Add(c => c.Value, model.Granted).Add(c => c.ValueChanged, value => model.Granted = value).Add(c => c.ValueExpression, () => model.Granted)));

        await cut.Find("input[value='pages:read']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["pages:read"], model.Granted);
        Assert.Equal([field], changed);

        messages.Add(field, "Grant at least one edit.");
        await cut.InvokeAsync(edit.NotifyValidationStateChanged);
        Assert.Equal("true", cut.Find("input[value='articles:edit']").GetAttribute("aria-invalid"));
        Assert.Contains("invalid", cut.Find("table").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowAColumnAndTheCornerCanHoldAValueOfTheirOwn()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, [new("articles", "Articles") { Value = "articles:*" }, Types[1]])
            .Add(c => c.Columns, [new("read", "Read") { Value = "*:read" }, Actions[1]])
            .Add(c => c.CornerValue, "*:*").AddUnmatched("name", "grants")
            .Add(c => c.Value, ["articles:*"]).Add(c => c.ValueChanged, proposals.Add));

        var row = cut.Find("input[value='articles:*']");
        Assert.True(row.HasAttribute("checked"));
        Assert.Equal("grants", row.GetAttribute("name"));
        Assert.Equal("All in Articles", row.GetAttribute("aria-label"));
        Assert.True(row.HasAttribute("data-fl-grid-box"));
        Assert.False(row.HasAttribute("data-fl-grid-column"));
        Assert.False(row.ParentElement!.HasAttribute("hidden"));
        Assert.False(cut.Find("input[value='articles:read']").HasAttribute("checked"));
        Assert.Equal("All in Read", cut.Find("input[value='*:read']").GetAttribute("aria-label"));
        Assert.Equal("All in Roles", cut.Find("thead th:first-child input[value='*:*']").GetAttribute("aria-label"));
        Assert.Equal("Type", cut.Find("thead th:first-child").TextContent.Trim());

        // The other row and column keep the boxes that tick all.
        Assert.Equal(2, cut.FindAll("input[data-fl-grid-all]").Count);

        await row.ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Empty(proposals[0]);
        await cut.Find("input[value='*:*']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["*:*", "articles:*"], proposals[1].Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ACellCanShowTextInPlaceOfItsBoxAndALockCanStayTickable()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        var cut = Render(p => p.Add(c => c.Value, ["pages:read"]).Add(c => c.ValueChanged, proposals.Add)
            .Add(c => c.CellAction, cell => b => b.AddMarkupContent(0, $"<button type=\"button\">Limits of {cell.Value}</button>")),
            [new("articles", "read") { Text = "2 grants" }, new("pages", "read") { Locked = "You do not hold this permission", Tickable = true }]);

        Assert.Empty(cut.FindAll("input[value='articles:read']"));
        var text = cut.Find(".fl-checkbox-grid__text");
        Assert.Equal("2 grants", text.TextContent);
        Assert.Equal("Limits of articles:read", text.ParentElement!.QuerySelector(".fl-checkbox-grid__action")!.TextContent);

        var locked = cut.Find("input[value='pages:read']");
        Assert.False(locked.HasAttribute("aria-disabled"));
        Assert.Equal("You do not hold this permission", cut.Find("#" + locked.GetAttribute("aria-describedby")).TextContent);
        Assert.Single(locked.ParentElement!.ParentElement!.QuerySelectorAll("svg.fl-checkbox-grid__lock"));
        Assert.Single(locked.ParentElement!.ParentElement!.QuerySelectorAll(".fl-checkbox-grid__action"));

        // The text cell counts for neither its row nor its column; the tickable lock counts like any box.
        Assert.True(cut.Find("input[aria-label='All in Read']").HasAttribute("checked"));
        await locked.ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Empty(proposals[0]);
        await cut.Find("input[aria-label='All in Articles']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["articles:delete", "articles:edit", "pages:read"], proposals[1].Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ACellMarkedInvalidHasAriaInvalidAndItsReason()
    {
        var cut = Render(_ => { }, [new("articles", "edit") { Note = "Given by a pattern", Invalid = "The server refused this grant" }]);

        var box = cut.Find("input[value='articles:edit']");
        Assert.Equal("true", box.GetAttribute("aria-invalid"));
        var ids = box.GetAttribute("aria-describedby")!.Split(' ');
        Assert.Equal(["Given by a pattern", "The server refused this grant"], ids.Select(id => cut.Find("#" + id).TextContent));
        Assert.Single(box.ParentElement!.ParentElement!.QuerySelectorAll("svg.fl-checkbox-grid__invalid[aria-hidden=true]"));
        Assert.Null(cut.Find("input[value='articles:read']").GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task AHeadBoxWithAValueOfItsOwnCarriesTheMarksOfACell()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, [new("articles", "Articles") { Value = "articles:*" }, new("pages", "Pages") { Value = "pages:*" }])
            .Add(c => c.Columns, [new("read", "Read") { Value = "*:read" }, Actions[1]])
            .Add(c => c.CornerValue, "*:*").AddUnmatched("id", "roles")
            .Add(c => c.Value, ["articles:*", "pages:*"]).Add(c => c.ValueChanged, proposals.Add)
            .Add(c => c.CellAction, cell => b => b.AddMarkupContent(0, $"<button type=\"button\">Limits of {cell.Value}</button>"))
            .Add(c => c.Cells,
            [
                new("articles", "") { Note = "Given by *", Locked = "You do not hold this permission", Tickable = true },
                new("pages", "") { Locked = "Only an owner can grant this" },
                new("", "read") { Text = "2 grants", Locked = "You do not hold this permission", Tickable = true, Invalid = "The server refused this grant" },
                new("", "") { Invalid = "The server refused this grant" },
            ]));

        var row = cut.Find("input[value='articles:*']");
        Assert.Equal("All in Articles", row.GetAttribute("aria-label"));
        Assert.False(row.HasAttribute("aria-disabled"));
        Assert.Equal(["Given by *", "You do not hold this permission"], row.GetAttribute("aria-describedby")!.Split(' ').Select(id => cut.Find("#" + id).TextContent));
        Assert.Equal("Limits of articles:*", row.ParentElement!.ParentElement!.QuerySelector(".fl-checkbox-grid__action")!.TextContent);
        Assert.Equal("Articles", cut.Find("#roles__r0").TextContent);

        var locked = cut.Find("input[value='pages:*']");
        Assert.Equal("true", locked.GetAttribute("aria-disabled"));
        Assert.Empty(locked.ParentElement!.ParentElement!.QuerySelectorAll(".fl-checkbox-grid__action"));

        // A head box with text has no box, and keeps its marks and its action beside the text.
        Assert.Empty(cut.FindAll("input[value='*:read']"));
        var text = cut.Find("thead .fl-checkbox-grid__text").ParentElement!;
        Assert.Equal("2 grants", text.QuerySelector(".fl-checkbox-grid__text")!.TextContent);
        Assert.Single(text.QuerySelectorAll("svg.fl-checkbox-grid__lock"));
        Assert.Single(text.QuerySelectorAll("svg.fl-checkbox-grid__invalid"));
        Assert.Equal("Limits of *:read", text.QuerySelector(".fl-checkbox-grid__action")!.TextContent);
        Assert.Contains("The server refused this grant", text.TextContent, StringComparison.Ordinal);

        var corner = cut.Find("input[value='*:*']");
        Assert.Equal("true", corner.GetAttribute("aria-invalid"));
        Assert.Equal("The server refused this grant", cut.Find("#" + corner.GetAttribute("aria-describedby")).TextContent);

        await row.ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Equal(["pages:*"], proposals[0]);
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => locked.ChangeAsync(new ChangeEventArgs { Value = false }));
    }

    [Fact]
    public void AHostLeavesTheActionOutOfAHeadBoxByRenderingNothingForIt()
    {
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, [new("articles", "Articles") { Value = "articles:*" }]).Add(c => c.Columns, Actions).Add(c => c.Value, ["articles:*", "articles:read"])
            .Add(c => c.CellAction, cell => b =>
            {
                if (cell.Column.Length > 0)
                {
                    b.AddMarkupContent(0, $"<button type=\"button\">Limits of {cell.Value}</button>");
                }
            }));

        Assert.Empty(cut.Find("input[value='articles:*']").ParentElement!.ParentElement!.QuerySelector(".fl-checkbox-grid__action")!.ChildNodes);
        Assert.Equal("Limits of articles:read", cut.Find("input[value='articles:read']").ParentElement!.ParentElement!.QuerySelector(".fl-checkbox-grid__action")!.TextContent);
    }

    [Fact]
    public void ACellWithTextShowsItsNoteLockAndInvalidMark()
    {
        var cut = Render(_ => { }, [new("articles", "read") { Text = "2 grants", Note = "Given by *", Locked = "You do not hold this permission", Invalid = "The server refused this grant" }]);

        var cell = cut.Find(".fl-checkbox-grid__text").ParentElement!;
        Assert.Single(cell.QuerySelectorAll(".fl-checkbox-grid__note[aria-hidden=true]"));
        Assert.Single(cell.QuerySelectorAll("svg.fl-checkbox-grid__lock"));
        Assert.Single(cell.QuerySelectorAll("svg.fl-checkbox-grid__invalid"));
        Assert.Equal(["Given by *", "You do not hold this permission", "The server refused this grant"],
            cell.QuerySelectorAll(".fl-visually-hidden").Select(hidden => hidden.TextContent));
    }

    [Fact]
    public async Task ABoxTickedAloneIsLeftOutOfTheTickAllOfItsRowAndColumn()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        var cut = Render(p => p.Add(c => c.Value, ["articles:read", "articles:edit"]).Add(c => c.ValueChanged, proposals.Add),
            [new("articles", "delete") { Alone = true }, new("pages", "read") { Locked = "You do not hold this permission", Tickable = true, Alone = true }]);

        var alone = cut.Find("input[value='articles:delete']");
        Assert.True(alone.HasAttribute("data-fl-grid-alone"));
        Assert.False(cut.Find("input[value='articles:edit']").HasAttribute("data-fl-grid-alone"));

        // The row is full without the box ticked alone, so its box can clear it again.
        var all = cut.Find("input[aria-label='All in Articles']");
        Assert.True(all.HasAttribute("checked"));
        Assert.False(all.HasAttribute("data-fl-indeterminate"));
        Assert.True(cut.Find("input[aria-label='All in Read']").HasAttribute("checked"));
        Assert.True(cut.Find("input[aria-label='All in Delete']").HasAttribute("disabled") is false);

        await all.ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Empty(proposals[0]);
        await cut.Find("input[aria-label='All in Pages']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["articles:edit", "articles:read", "pages:delete", "pages:edit"], proposals[1].Order(StringComparer.Ordinal));
        await alone.ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Contains("articles:delete", proposals[2]);
    }

    [Fact]
    public async Task AHeadBoxWithNothingToTickCanSayWhyAndKeepItsFocus()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var proposals = new List<IReadOnlyList<string>>();
        var ticks = new List<FlCheckboxGridTickAll>();
        const string Reason = "You hold none of these permissions";
        FlCheckboxGridItem[] rows = [new("articles", "Articles") { Locked = Reason }, new("pages", "Pages") { Locked = Reason }, new("media", "Media") { Locked = " " }];
        FlCheckboxGridItem[] columns = [new("read", "Read") { Locked = Reason }, new("edit", "Edit") { Value = "*:edit", Locked = Reason }];
        FlCheckboxGridCell[] cells =
        [
            new("pages", "read") { Alone = true }, new("pages", "edit") { Alone = true },
            new("media", "read") { Locked = "Only an owner can grant this" }, new("media", "edit") { Text = "2 grants" },
        ];
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, rows).Add(c => c.Columns, columns).Add(c => c.Cells, cells).AddUnmatched("id", "roles")
            .Add(c => c.ValueChanged, proposals.Add).Add(c => c.OnTickAll, ticks.Add));

        var pages = cut.Find("input[aria-label='All in Pages']");
        Assert.Equal("true", pages.GetAttribute("aria-disabled"));
        Assert.False(pages.HasAttribute("disabled"));
        Assert.False(pages.HasAttribute("checked"));
        Assert.Equal(Reason, cut.Find("#" + pages.GetAttribute("aria-describedby")).TextContent);
        Assert.Single(pages.ParentElement!.ParentElement!.QuerySelectorAll("svg.fl-checkbox-grid__lock[aria-hidden=true]"));
        Assert.Equal("Pages", cut.Find("#roles__r1").TextContent);
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => pages.ChangeAsync(new ChangeEventArgs { Value = true }));
        Assert.Empty(proposals);
        Assert.Empty(ticks);

        // Ignored while there is a box to tick, beside a value of its own, and when it is blank.
        foreach (string name in new[] { "Articles", "Read", "Edit" })
        {
            var open = cut.Find($"input[aria-label='All in {name}']");
            Assert.False(open.HasAttribute("aria-disabled"));
            Assert.False(open.HasAttribute("disabled"));
            Assert.False(open.HasAttribute("aria-describedby"));
            Assert.Empty(open.ParentElement!.ParentElement!.QuerySelectorAll("svg"));
        }
        var media = cut.Find("input[aria-label='All in Media']");
        Assert.True(media.HasAttribute("disabled"));
        Assert.False(media.HasAttribute("aria-disabled"));
        Assert.False(media.HasAttribute("aria-describedby"));

        // In a disabled grid it is disabled like every box, and still says why.
        cut.Render(p => p.Add(c => c.Disabled, true));
        pages = cut.Find("input[aria-label='All in Pages']");
        Assert.True(pages.HasAttribute("disabled"));
        Assert.False(pages.HasAttribute("aria-disabled"));
        Assert.Equal(Reason, cut.Find("#" + pages.GetAttribute("aria-describedby")).TextContent);

        // Once a box can be ticked with the others, the reason goes.
        cut.Render(p => p.Add(c => c.Disabled, false).Add(c => c.Cells, []));
        pages = cut.Find("input[aria-label='All in Pages']");
        Assert.False(pages.HasAttribute("aria-disabled"));
        await pages.ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["pages:edit", "pages:read"], proposals.Single().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ItNamesTheRowOrColumnThatWasTickedAllAndNotABoxOfItsOwn()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var heard = new List<string>();
        IReadOnlyList<string> value = [];
        IRenderedComponent<FlCheckboxGrid>? cut = null;
        cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, [Types[0], new("pages", "Pages") { Value = "pages:*" }]).Add(c => c.Columns, Actions).Add(c => c.CornerValue, "*:*")
            .Add(c => c.Cells, [new("articles", "edit") { Alone = true }, new("articles", "delete") { Alone = true }])
            .Add(c => c.ValueChanged, next =>
            {
                value = next;
                heard.Add("value");
                cut!.Render(q => q.Add(c => c.Value, value));
            })
            .Add(c => c.OnTickAll, all => heard.Add($"{all.Row}|{all.Column}|{all.Ticked}|{value.Count}")));

        // The tick-all of Articles changes one box, as the click on that box does.
        await cut.Find("input[aria-label='All in Articles']").ChangeAsync(new ChangeEventArgs { Value = true });
        await cut.Find("input[value='articles:read']").ChangeAsync(new ChangeEventArgs { Value = false });
        await cut.Find("input[aria-label='All in Read']").ChangeAsync(new ChangeEventArgs { Value = true });
        await cut.Find("input[aria-label='All in Read']").ChangeAsync(new ChangeEventArgs { Value = false });
        await cut.Find("input[value='pages:*']").ChangeAsync(new ChangeEventArgs { Value = true });
        await cut.Find("input[value='*:*']").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal(["value", "articles||True|1", "value", "value", "|read|True|2", "value", "|read|False|0", "value", "value"], heard);
    }

    [Fact]
    public async Task ATickAllIsToldAfterTheAnswerToItsProposalAndBeforeTheNextOne()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var edit = new EditContext(Nothing);
        var heard = new List<string>();
        edit.OnFieldChanged += (_, _) => heard.Add("field");
        var answer = new TaskCompletionSource();
        var told = new TaskCompletionSource();
        var cut = _context.Render<CascadingValue<EditContext>>(p => p.Add(c => c.Value, edit).AddChildContent<FlCheckboxGrid>(grid => grid
            .Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.Rows, Types).Add(c => c.Columns, Actions).Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.ValueChanged, async _ =>
            {
                heard.Add("value");
                await answer.Task;
            })
            .Add(c => c.OnTickAll, async all =>
            {
                heard.Add(all.Row + all.Column);
                await told.Task;
            })));

        Task first = cut.Find("input[aria-label='All in Articles']").ChangeAsync(new ChangeEventArgs { Value = true });
        Task second = cut.Find("input[aria-label='All in Edit']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["value"], heard);
        await cut.InvokeAsync(answer.SetResult);
        cut.WaitForAssertion(() => Assert.Equal(["value", "field", "articles"], heard));
        await cut.InvokeAsync(told.SetResult);
        await Task.WhenAll(first, second);

        // The host kept neither proposal, and heard of both.
        Assert.Equal(["value", "field", "articles", "value", "field", "edit"], heard);
    }

    [Fact]
    public async Task ATickAllWhoseProposalFailedIsNotToldAndTheNextOneIs()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var ticks = new List<string>();
        bool fail = true;
        var cut = Render(p => p.Add(c => c.ValueChanged, _ => fail ? throw new TimeoutException() : Task.CompletedTask).Add(c => c.OnTickAll, all => ticks.Add(all.Row)));

        await Assert.ThrowsAsync<TimeoutException>(() => cut.Find("input[aria-label='All in Articles']").ChangeAsync(new ChangeEventArgs { Value = true }));
        Assert.Empty(ticks);
        fail = false;
        await cut.Find("input[aria-label='All in Pages']").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal(["pages"], ticks);
    }

    [Fact]
    public void AnIdFromTheHostIsTheStemOfItsParts()
    {
        var cut = _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, Types).Add(c => c.Columns, Actions).AddUnmatched("class", "mine").AddUnmatched("data-test", "x"));
        string id = cut.Find("table").Id!;
        Assert.StartsWith("fl-checkbox-grid-roles_", id, StringComparison.Ordinal);
        Assert.Equal($"{id}__r1 {id}__c2", cut.Find("input[value='pages:delete']").GetAttribute("aria-labelledby"));
        Assert.Equal("fl-table fl-checkbox-grid mine", cut.Find("table").ClassName);
        Assert.Equal("x", cut.Find("table").GetAttribute("data-test"));
    }

    [Theory]
    [InlineData("", "Type", "a", "b")]
    [InlineData("Roles", " ", "a", "b")]
    [InlineData("Roles", "Type", "a:b", "c")]
    [InlineData("Roles", "Type", "a", "a")]
    [InlineData("Roles", "Type", " ", "b")]
    public void RejectsAGridItCannotName(string label, string rowTitle, string firstRow, string secondRow)
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, label).Add(c => c.RowTitle, rowTitle)
            .Add(c => c.Rows, [new(firstRow, "One"), new(secondRow, "Two")]).Add(c => c.Columns, Actions)));
    }

    [Fact]
    public void RejectsACellOutsideTheGridAndAGridWithNoColumns()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, Types).Add(c => c.Columns, Actions).Add(c => c.Cells, [new("media", "read") { Note = "?" }])));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, Types).Add(c => c.Columns, Actions).Add(c => c.Cells, [new("articles", "") { Note = "?" }])));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, Types).Add(c => c.Columns, Actions).Add(c => c.Cells, [new("", "") { Note = "?" }])));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCheckboxGrid>(p => p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted)
            .Add(c => c.Rows, Types)));
    }

    [Fact]
    public void AHostFormReachesEveryBoxThatPostsAValue()
    {
        var cut = Render(p => p.AddUnmatched("name", "grants").AddUnmatched("form", "elsewhere"));

        Assert.NotEmpty(cut.FindAll("input[name=grants]"));
        Assert.All(cut.FindAll("input[name=grants]"), box => Assert.Equal("elsewhere", box.GetAttribute("form")));
    }

    private IRenderedComponent<FlCheckboxGrid> Render(Action<ComponentParameterCollectionBuilder<FlCheckboxGrid>> more, FlCheckboxGridCell[]? cells = null) =>
        _context.Render<FlCheckboxGrid>(p =>
        {
            p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted).Add(c => c.Rows, Types).Add(c => c.Columns, Actions)
                .Add(c => c.Cells, cells ?? Marks).AddUnmatched("id", "roles");
            more(p);
        });

    public void Dispose() => _context.Dispose();

    private sealed class Grants
    {
        public IReadOnlyList<string> Granted { get; set; } = [];
    }

    private sealed class GridTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.CheckboxGridAll ? "Tout {0}" : null;
    }
}
