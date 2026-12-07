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
            .Add(c => c.Rows, Types)));
    }

    private IRenderedComponent<FlCheckboxGrid> Render(Action<ComponentParameterCollectionBuilder<FlCheckboxGrid>> more) =>
        _context.Render<FlCheckboxGrid>(p =>
        {
            p.Add(c => c.Label, "Roles").Add(c => c.RowTitle, "Type").Add(c => c.ValueExpression, () => Nothing.Granted).Add(c => c.Rows, Types).Add(c => c.Columns, Actions)
                .Add(c => c.Cells, Marks).AddUnmatched("id", "roles");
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
