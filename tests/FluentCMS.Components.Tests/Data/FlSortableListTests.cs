using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlSortableListTests : IDisposable
{
    private sealed record Column(string Key, string Title);

    private static readonly Column[] Columns = [new("project", "Project"), new("status", "Status"), new("owner", "Owner"), new("budget", "Budget")];

    private readonly BunitContext _context = new();
    private readonly List<FlSortableMove> _moves = [];
    private readonly List<string> _orders = [];

    private void Interactive() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private IRenderedComponent<FlSortableList<Column>> Render(Action<ComponentParameterCollectionBuilder<FlSortableList<Column>>>? more = null) =>
        _context.Render<FlSortableList<Column>>(p =>
        {
            p.Add(c => c.Label, "Order of the columns").Add(c => c.Items, Columns).Add(c => c.ItemId, column => column.Key)
                .Add(c => c.ItemLabel, column => column.Title).Add(c => c.OnReorder, move => _moves.Add(move))
                .Add(c => c.ItemsChanged, items => _orders.Add(string.Join(',', items.Select(item => item.Key)))).AddUnmatched("id", "columns");
            more?.Invoke(p);
        });

    private static Task RequestAsync(IRenderedComponent<FlSortableList<Column>> cut, string request) =>
        cut.Find("ol").TriggerEventAsync("onflsortablerequest", new ChangeEventArgs { Value = JsonSerializer.SerializeToElement(request) });

    private static string Order(IRenderedComponent<FlSortableList<Column>> cut) =>
        string.Join(',', cut.FindAll("ol > li").Select(item => item.GetAttribute("data-fl-sortable-item") ?? "(place)"));

    private static IElement Handle(IRenderedComponent<FlSortableList<Column>> cut, string id) =>
        cut.Find($"li[data-fl-sortable-item={id}] > button.fl-sortable-list__handle");

    private static IElement Button(IRenderedComponent<FlSortableList<Column>> cut, string id, bool up) =>
        cut.FindAll($"li[data-fl-sortable-item={id}] > .fl-sortable-list__actions > button")[up ? 0 : 1];

    private static string Status(IRenderedComponent<FlSortableList<Column>> cut) => cut.Find("p[role=status]").TextContent;

    private string Heard => string.Join(' ', _moves.Select(move => $"{move.ItemId}:{move.OldIndex}>{move.NewIndex}"));

    [Fact]
    public void RendersANamedListWithAHandleAndTwoNamedButtonsForEachItem()
    {
        Interactive();
        var cut = Render(p => p.AddUnmatched("class", "host").AddUnmatched("data-test", "1").AddUnmatched("role", "list"));

        IElement list = cut.Find("ol");
        Assert.Equal("fl-sortable-list host", list.ClassName);
        Assert.Equal("columns", list.Id);
        Assert.Equal("Order of the columns", list.GetAttribute("aria-label"));
        Assert.Equal("1", list.GetAttribute("data-test"));
        Assert.True(list.HasAttribute("data-fl-sortable"));
        Assert.False(list.HasAttribute("role"));
        Assert.Equal("project,status,owner,budget", Order(cut));

        IElement item = cut.Find("ol > li.fl-sortable-list__item[data-fl-sortable-item=status]");
        Assert.Equal(["button", "div", "span"], item.Children.Select(child => child.LocalName));
        IElement handle = Handle(cut, "status");
        Assert.Equal("button", handle.GetAttribute("type"));
        Assert.Equal("false", handle.GetAttribute("aria-pressed"));
        Assert.Equal("Reorder Status", handle.GetAttribute("aria-label"));
        Assert.Equal("columns-help", handle.GetAttribute("aria-describedby"));
        Assert.Equal("Status", item.QuerySelector(".fl-sortable-list__content")!.TextContent);
        Assert.Equal(["Move Status up", "Move Status down"], item.QuerySelectorAll(".fl-sortable-list__actions > button").Select(button => button.GetAttribute("aria-label")));
        Assert.All(item.QuerySelectorAll(".fl-sortable-list__actions > button"), button =>
        {
            Assert.Equal("button", button.GetAttribute("type"));
            Assert.Equal("fl-button fl-button--subtle fl-button--s fl-button--icon", button.ClassName);
            Assert.False(button.HasAttribute("name"));
        });

        // The ends of the list: the first item cannot move up, the last cannot move down.
        Assert.True(Button(cut, "project", up: true).HasAttribute("disabled"));
        Assert.False(Button(cut, "project", up: false).HasAttribute("disabled"));
        Assert.False(Button(cut, "budget", up: true).HasAttribute("disabled"));
        Assert.True(Button(cut, "budget", up: false).HasAttribute("disabled"));

        Assert.Equal("Press Space to lift, the arrow keys to move, Space to drop, Escape to put it back.", cut.Find("p.fl-visually-hidden#columns-help").TextContent);
        IElement status = cut.Find("p.fl-visually-hidden[role=status]#columns-status");
        Assert.Equal("", status.TextContent);
    }

    [Fact]
    public async Task AButtonMovesItsItemByOnePlaceAndTheHostHearsOfItOnce()
    {
        Interactive();
        var cut = Render();

        await Button(cut, "status", up: false).ClickAsync(new());
        Assert.Equal("project,owner,status,budget", Order(cut));
        Assert.Equal("status:1>2", Heard);
        Assert.Equal(["project,owner,status,budget"], _orders);
        Assert.Equal("Status, place 3 of 4", Status(cut));

        await Button(cut, "status", up: false).ClickAsync(new());
        Assert.Equal("project,owner,budget,status", Order(cut));
        Assert.True(Button(cut, "status", up: false).HasAttribute("disabled"));
        Assert.Equal("status:1>2 status:2>3", Heard);

        await Button(cut, "project", up: false).ClickAsync(new());
        await Button(cut, "project", up: true).ClickAsync(new());
        Assert.Equal("project,owner,budget,status", Order(cut));
        Assert.Equal(4, _moves.Count);
        Assert.Equal("Project, place 1 of 4", Status(cut));
    }

    [Fact]
    public async Task ALiftIsProvisionalAndADropIsOneMoveFromThePlaceTheItemHadToTheOneItHas()
    {
        Interactive();
        var cut = Render();

        await Handle(cut, "project").ClickAsync(new());
        Assert.Equal("true", Handle(cut, "project").GetAttribute("aria-pressed"));
        Assert.Equal("Project lifted, place 1 of 4", Status(cut));
        Assert.Single(cut.FindAll("button[aria-pressed=true]"));

        await RequestAsync(cut, "down:project");
        Assert.Equal("status,project,owner,budget", Order(cut));
        Assert.Equal("Project, place 2 of 4", Status(cut));
        await RequestAsync(cut, "down:project");
        await RequestAsync(cut, "down:project");
        Assert.Equal("status,owner,budget,project", Order(cut));
        // At the end of the list the item stays, and nothing new is said.
        await RequestAsync(cut, "down:project");
        Assert.Equal("Project, place 4 of 4", Status(cut));
        await RequestAsync(cut, "up:project");
        Assert.Equal("status,owner,project,budget", Order(cut));
        Assert.Empty(_moves);
        Assert.Empty(_orders);

        await Handle(cut, "project").ClickAsync(new());
        Assert.Equal("false", Handle(cut, "project").GetAttribute("aria-pressed"));
        Assert.Equal("Project dropped, place 3 of 4", Status(cut));
        Assert.Equal("project:0>2", Heard);
        Assert.Equal(["status,owner,project,budget"], _orders);
        Assert.Equal("status,owner,project,budget", Order(cut));
    }

    [Fact]
    public async Task EscapePutsTheItemBackAndADropWhereItWasTellsTheHostNothing()
    {
        Interactive();
        var cut = Render();

        await Handle(cut, "owner").ClickAsync(new());
        await RequestAsync(cut, "up:owner");
        await RequestAsync(cut, "up:owner");
        Assert.Equal("owner,project,status,budget", Order(cut));
        await RequestAsync(cut, "cancel:owner");
        Assert.Equal("project,status,owner,budget", Order(cut));
        Assert.Equal("false", Handle(cut, "owner").GetAttribute("aria-pressed"));
        Assert.Equal("Owner put back, place 3 of 4", Status(cut));

        await Handle(cut, "owner").ClickAsync(new());
        await RequestAsync(cut, "up:owner");
        await RequestAsync(cut, "down:owner");
        await RequestAsync(cut, "drop:owner");
        Assert.Equal("Owner dropped, place 3 of 4", Status(cut));
        Assert.Empty(_moves);
        Assert.Empty(_orders);

        // A request for an item that is not lifted, as after a drop that .NET made first, changes nothing.
        await RequestAsync(cut, "down:owner");
        await RequestAsync(cut, "cancel:owner");
        await RequestAsync(cut, "drop:status");
        await RequestAsync(cut, "to:0:owner");
        await RequestAsync(cut, "nonsense");
        Assert.Equal("project,status,owner,budget", Order(cut));
        Assert.Equal("Owner dropped, place 3 of 4", Status(cut));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task ADraggedItemStaysWhereItWasAndAnEmptyPlaceShowsWhereItWouldDrop()
    {
        Interactive();
        var cut = Render();

        await RequestAsync(cut, "grab:owner");
        Assert.Equal("true", Handle(cut, "owner").GetAttribute("aria-pressed"));
        Assert.Equal("project,status,owner,budget", Order(cut));

        await RequestAsync(cut, "to:0:owner");
        Assert.Equal("(place),project,status,owner,budget", Order(cut));
        IElement place = cut.Find("ol > li.fl-sortable-list__place");
        Assert.Equal("true", place.GetAttribute("aria-hidden"));
        Assert.Empty(place.Children);
        Assert.Equal("Owner, place 1 of 4", Status(cut));

        await RequestAsync(cut, "to:3:owner");
        Assert.Equal("project,status,owner,budget,(place)", Order(cut));
        await RequestAsync(cut, "to:1:owner");
        Assert.Equal("project,(place),status,owner,budget", Order(cut));
        // Back over its own place there is nothing to show; a place past the end is the end.
        await RequestAsync(cut, "to:2:owner");
        Assert.Equal("project,status,owner,budget", Order(cut));
        await RequestAsync(cut, "to:9:owner");
        Assert.Equal("project,status,owner,budget,(place)", Order(cut));
        Assert.Empty(_moves);

        await RequestAsync(cut, "drop:owner");
        Assert.Equal("project,status,budget,owner", Order(cut));
        Assert.Equal("owner:2>3", Heard);
        Assert.Empty(cut.FindAll("li.fl-sortable-list__place"));

        await RequestAsync(cut, "grab:project");
        await RequestAsync(cut, "to:2:project");
        await RequestAsync(cut, "cancel:project");
        Assert.Equal("project,status,budget,owner", Order(cut));
        Assert.Single(_moves);
    }

    [Fact]
    public async Task AnItemThatIsStillLiftedIsPutDownBeforeAnotherMoves()
    {
        Interactive();
        var cut = Render();

        await Handle(cut, "project").ClickAsync(new());
        await RequestAsync(cut, "down:project");
        await Handle(cut, "budget").ClickAsync(new());
        Assert.Equal("project:0>1", Heard);
        Assert.Equal("true", Handle(cut, "budget").GetAttribute("aria-pressed"));
        Assert.Equal("false", Handle(cut, "project").GetAttribute("aria-pressed"));

        await RequestAsync(cut, "up:budget");
        await Button(cut, "status", up: false).ClickAsync(new());
        Assert.Equal("project:0>1 budget:3>2 status:0>1", Heard);
        Assert.Equal("project,status,budget,owner", Order(cut));
        Assert.Empty(cut.FindAll("button[aria-pressed=true]"));
    }

    [Fact]
    public async Task WithoutABindingTheListKeepsTheOrderItsUserMadeUntilTheHostPassesAnother()
    {
        Interactive();
        var cut = _context.Render<FlSortableList<Column>>(p => p.Add(c => c.Label, "Columns").Add(c => c.Items, Columns)
            .Add(c => c.ItemId, column => column.Key).Add(c => c.ItemLabel, column => column.Title).AddUnmatched("id", "columns"));

        await Button(cut, "project", up: false).ClickAsync(new());
        Assert.Equal("status,project,owner,budget", Order(cut));
        // The same items again, as any render of the host passes them: the order stays, and a new label is taken.
        cut.Render(p => p.Add(c => c.Items, [new("project", "Project"), new("status", "State"), new("owner", "Owner"), new("budget", "Budget")]));
        Assert.Equal("status,project,owner,budget", Order(cut));
        Assert.Equal("Reorder State", Handle(cut, "status").GetAttribute("aria-label"));

        cut.Render(p => p.Add(c => c.Items, [Columns[3], Columns[0]]));
        Assert.Equal("budget,project", Order(cut));
    }

    [Fact]
    public async Task ABoundListShowsTheOrderItsHostHoldsSoAHostThatKeepsItsListRefusesAMove()
    {
        Interactive();
        var cut = Render();

        await Button(cut, "project", up: false).ClickAsync(new());
        Assert.Equal("status,project,owner,budget", Order(cut));
        // The host passes the list it kept.
        cut.Render(p => p.Add(c => c.Items, Columns));
        Assert.Equal("project,status,owner,budget", Order(cut));

        // A list that the host changes under a lifted item ends the lift, and tells the host nothing.
        await Handle(cut, "status").ClickAsync(new());
        await RequestAsync(cut, "down:status");
        cut.Render(p => p.Add(c => c.Items, [Columns[1], Columns[0]]));
        Assert.Equal("status,project", Order(cut));
        Assert.Empty(cut.FindAll("button[aria-pressed=true]"));
        Assert.Single(_moves);
    }

    [Fact]
    public async Task AMoveMadeWhileTheHostSavesAnotherWaitsForItsAnswerAndIsTakenFromTheOrderItAccepted()
    {
        Interactive();
        var cut = _context.Render<SavingHost>();
        SavingHost host = cut.Instance;
        var list = cut.FindComponent<FlSortableList<Column>>();
        List<string> shown = [];
        cut.OnMarkupUpdated += (_, _) => shown.Add(Order(list));

        Task first = Button(list, "project", up: false).ClickAsync(new());
        Assert.Equal("status,project,owner,budget", Order(list));
        Task second = Button(list, "owner", up: true).ClickAsync(new());
        Assert.Equal(1, host.Started);
        Assert.Equal("status,project,owner,budget", Order(list));
        Assert.Empty(host.Moves);

        host.Gate.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal("status,owner,project,budget", string.Join(',', host.Items.Select(item => item.Key)));
        Assert.Equal("status,owner,project,budget", Order(list));
        Assert.Equal(["project:0>1", "owner:2>1"], host.Moves);
        Assert.Equal(2, host.Started);
        Assert.DoesNotContain("project,status,owner,budget", shown);
        Assert.Equal("Owner, place 2 of 4", Status(list));
    }

    [Fact]
    public async Task AHostThatKeepsItsListRefusesAMoveWhenItAnswersAndNotBefore()
    {
        Interactive();
        var cut = _context.Render<SavingHost>(p => p.Add(c => c.Keeps, true));
        SavingHost host = cut.Instance;
        var list = cut.FindComponent<FlSortableList<Column>>();

        Task move = Button(list, "project", up: false).ClickAsync(new());
        cut.Render();
        Assert.Equal("status,project,owner,budget", Order(list));

        host.Gate.SetResult();
        await move;
        Assert.Equal("project,status,owner,budget", Order(list));
        Assert.Equal(["project:0>1"], host.Moves);
    }

    [Fact]
    public async Task ButtonsAloneHaveNoHandleAndADisabledListMovesNothing()
    {
        Interactive();
        var cut = Render(p => p.Add(c => c.Draggable, false));
        Assert.Empty(cut.FindAll(".fl-sortable-list__handle, #columns-help"));
        Assert.Equal(8, cut.FindAll(".fl-sortable-list__actions > button").Count);
        await RequestAsync(cut, "grab:status");
        Assert.Empty(cut.FindAll("[aria-pressed=true]"));

        cut.Render(p => p.Add(c => c.Draggable, true).Add(c => c.Disabled, true));
        Assert.All(cut.FindAll("ol button"), button => Assert.True(button.HasAttribute("disabled")));
        await RequestAsync(cut, "grab:status");
        Assert.Empty(cut.FindAll("[aria-pressed=true]"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task ARequestThatArrivesAfterTheHostEmptiedTheListChangesNothing()
    {
        Interactive();
        var cut = Render();
        await Handle(cut, "status").ClickAsync(new());

        cut.Render(p => p.Add(c => c.Items, []));
        await RequestAsync(cut, "down:status");
        await RequestAsync(cut, "to:2:status");
        await RequestAsync(cut, "drop:status");
        await RequestAsync(cut, "cancel:status");
        await RequestAsync(cut, "grab:status");
        Assert.Empty(cut.FindAll("ol > li"));
        Assert.Empty(_moves);
    }

    [Fact]
    public void ATemplateIsTheContentOfAnItemAndTheLabelStillNamesItsButtons()
    {
        Interactive();
        var cut = Render(p => p.Add(c => c.ItemTemplate, column => $"<strong>{column.Title}</strong> <span class=\"fl-badge\">{column.Key}</span>"));

        IElement content = cut.Find("li[data-fl-sortable-item=owner] > div.fl-sortable-list__content");
        Assert.Equal("Owner", content.QuerySelector("strong")!.TextContent);
        Assert.Equal("owner", content.QuerySelector(".fl-badge")!.TextContent);
        Assert.Equal("Reorder Owner", Handle(cut, "owner").GetAttribute("aria-label"));
    }

    // The stylesheet keeps the handle and the buttons on the row of the summary of a disclosure that is the content of
    // an item, in every mode, so the disclosure must be the direct child of the content and the controls its siblings.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnItemThatOpensHoldsADisclosureBesideTheHandleAndTheButtons(bool interactive)
    {
        if (interactive)
        {
            Interactive();
        }
        else
        {
            Static();
        }
        var cut = Render(p => p.Add(c => c.Name, "move").Add<FlDisclosure, Column>(c => c.ItemTemplate, column => d => d
            .Add(x => x.Summary, column.Title).Add(x => x.Open, column.Key == "owner").AddChildContent($"<p>The {column.Key} block</p>")));

        IElement item = cut.FindAll("ol > li")[2];
        Assert.Equal(interactive ? ["fl-sortable-list__handle", "fl-sortable-list__content", "fl-sortable-list__actions"] : ["fl-sortable-list__content", "fl-sortable-list__actions"],
            item.Children.Select(child => child.ClassName));
        IElement disclosure = item.QuerySelector(":scope > .fl-sortable-list__content > details.fl-disclosure:only-child")!;
        Assert.True(disclosure.HasAttribute("open"));
        Assert.Equal("Owner", disclosure.QuerySelector("summary")!.TextContent.Trim());
        Assert.Equal("The owner block", disclosure.QuerySelector(".fl-disclosure__content")!.TextContent);
    }

    [Fact]
    public void WithoutAnInteractiveModeEachMoveIsANamedSubmitButtonAndThereIsNoHandle()
    {
        Static();
        var cut = Render(p => p.Add(c => c.Name, "move"));

        IElement list = cut.Find("ol.fl-sortable-list#columns");
        Assert.Equal("Order of the columns", list.GetAttribute("aria-label"));
        Assert.False(list.HasAttribute("data-fl-sortable"));
        Assert.Empty(cut.FindAll(".fl-sortable-list__handle, [role=status], #columns-help, [data-fl-sortable-item]"));
        Assert.Equal(["Project", "Status", "Owner", "Budget"], cut.FindAll("ol > li > .fl-sortable-list__content").Select(content => content.TextContent));

        IElement[] buttons = [.. cut.FindAll("ol > li > .fl-sortable-list__actions > button")];
        Assert.Equal(8, buttons.Length);
        Assert.All(buttons, button => Assert.Equal("submit", button.GetAttribute("type")));
        Assert.Equal(["Move Project up", "Move Project down", "Move Status up", "Move Status down"], buttons.Take(4).Select(button => button.GetAttribute("aria-label")));
        // A button at an end of the list is disabled and sends nothing.
        Assert.Equal([null, "0:1:project", "1:0:status", "1:2:status", "2:1:owner", "2:3:owner", "3:2:budget", null], buttons.Select(button => button.GetAttribute("value")));
        Assert.True(buttons[0].HasAttribute("disabled"));
        Assert.True(buttons[7].HasAttribute("disabled"));
        Assert.All(buttons[1..7], button => Assert.Equal("move", button.GetAttribute("name")));
    }

    [Fact]
    public void WithoutAnInteractiveModeAndWithoutANameItIsAPlainListWithNoDeadControl()
    {
        Static();
        var cut = Render();

        Assert.Equal(4, cut.FindAll("ol > li").Count);
        Assert.Empty(cut.FindAll("button"));
    }

    // The host's actions of an item come after the two move buttons, in the same group, in every mode; the script tells
    // the move buttons apart by their mark. A static list with no name has no move buttons, and the group holds the
    // host's actions alone.
    [Theory]
    [InlineData(true, "move")]
    [InlineData(false, "move")]
    [InlineData(false, null)]
    public void TheActionsOfAnItemFollowItsMoveButtons(bool interactive, string? name)
    {
        if (interactive)
        {
            Interactive();
        }
        else
        {
            Static();
        }
        var cut = Render(p => p.Add(c => c.Name, name).Add(c => c.ItemActions, column => $"<button type=\"button\" class=\"remove\">Remove {column.Title}</button>"));

        Assert.All(cut.FindAll("ol > li"), item => Assert.Equal("fl-sortable-list__actions", item.Children[^1].ClassName));
        IElement[] group = [.. cut.FindAll("ol > li:nth-child(2) > .fl-sortable-list__actions > *")];
        string[] expected = name is null ? ["Remove Status"] : ["Move Status up", "Move Status down", "Remove Status"];
        Assert.Equal(expected, group.Select(button => button.GetAttribute("aria-label") ?? button.TextContent));
        string?[] marks = interactive ? ["up", "down", null] : name is null ? [null] : [null, null, null];
        Assert.Equal(marks, group.Select(button => button.GetAttribute("data-fl-sortable-move")));
    }

    // The narrow layout is the stylesheet's alone: with the wrap class the buttons keep their names and stay after the
    // content, which is the order of Tab when they go under it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWrappingListRendersTheSameItemsWithTheButtonsAfterTheContent(bool interactive)
    {
        if (interactive)
        {
            Interactive();
        }
        else
        {
            Static();
        }
        var cut = Render(p => p.Add(c => c.Name, "move").AddUnmatched("class", "fl-sortable-list--wrap"));

        Assert.Equal("fl-sortable-list fl-sortable-list--wrap", cut.Find("ol").ClassName);
        string[] parts = interactive ? ["fl-sortable-list__handle", "fl-sortable-list__content", "fl-sortable-list__actions"] : ["fl-sortable-list__content", "fl-sortable-list__actions"];
        Assert.All(cut.FindAll("ol > li"), item => Assert.Equal(parts, item.Children.Select(child => child.ClassName)));
        Assert.Equal(["Move Status up", "Move Status down"], cut.FindAll("ol > li:nth-child(2) > .fl-sortable-list__actions > button").Select(button => button.GetAttribute("aria-label")));
    }

    // A read-only list shows the items in their order, drawn as before, with the host's actions and nothing that moves
    // them: no handle, no move buttons, no help and no status. It needs no id, and a request to move changes nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AReadOnlyListShowsTheOrderWithNothingThatMovesIt(bool interactive)
    {
        if (interactive)
        {
            Interactive();
        }
        else
        {
            Static();
        }
        var cut = _context.Render<FlSortableList<Column>>(p => p.Add(c => c.Label, "Columns").Add(c => c.Items, Columns)
            .Add(c => c.ItemId, column => column.Key).Add(c => c.ItemLabel, column => column.Title).Add(c => c.ReadOnly, true).Add(c => c.Name, "move")
            .Add(c => c.ItemsChanged, items => _orders.Add(string.Join(',', items.Select(item => item.Key)))).Add(c => c.OnReorder, move => _moves.Add(move)));

        Assert.Equal("Columns", cut.Find("ol.fl-sortable-list").GetAttribute("aria-label"));
        Assert.Equal(["Project", "Status", "Owner", "Budget"], cut.FindAll("ol > li.fl-sortable-list__item > .fl-sortable-list__content").Select(content => content.TextContent));
        Assert.Empty(cut.FindAll("button, .fl-sortable-list__actions, p"));

        if (interactive)
        {
            await RequestAsync(cut, "grab:status");
            await RequestAsync(cut, "down:status");
            await RequestAsync(cut, "drop:status");
            Assert.Empty(cut.FindAll("[aria-pressed], .fl-sortable-list__place"));
        }
        cut.Render(p => p.Add(c => c.ItemActions, column => $"<button type=\"button\">Remove {column.Title}</button>"));
        Assert.Equal(["Remove Project", "Remove Status", "Remove Owner", "Remove Budget"],
            cut.FindAll("ol > li > .fl-sortable-list__actions > button").Select(button => button.TextContent));
        Assert.Empty(_moves);
        Assert.Empty(_orders);
    }

    [Fact]
    public void APostedMoveIsReadAndAppliedOnlyToTheListItWasMadeIn()
    {
        Assert.True(FlSortableMove.TryParse("1:2:status", out FlSortableMove? move));
        Assert.Equal(("status", 1, 2), (move.ItemId, move.OldIndex, move.NewIndex));
        Assert.True(move.TryApply(Columns, column => column.Key, out IReadOnlyList<Column>? moved));
        Assert.Equal(["project", "owner", "status", "budget"], moved.Select(column => column.Key));
        Assert.Equal(["project", "status", "owner", "budget"], Columns.Select(column => column.Key));

        // An id may hold the separator.
        Assert.True(FlSortableMove.TryParse("0:3:a:b", out FlSortableMove? odd));
        Assert.Equal("a:b", odd.ItemId);

        // The page that posted was older than the list: the item is elsewhere now, or the list is shorter.
        Assert.False(new FlSortableMove("status", 0, 1).TryApply(Columns, column => column.Key, out _));
        Assert.False(new FlSortableMove("budget", 3, 4).TryApply(Columns, column => column.Key, out _));
        Assert.False(new FlSortableMove("project", 0, -1).TryApply(Columns, column => column.Key, out _));

        foreach (string? bad in new[] { null, "", "status", "1:status", "a:b:status", "1:-1:status", " 1:2:status", "1:2:" })
        {
            Assert.False(FlSortableMove.TryParse(bad, out _));
        }
    }

    [Fact]
    public async Task TheTextsComeFromTheProvider()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new French());
        Interactive();
        var cut = Render();

        Assert.Equal("Réordonner Status", Handle(cut, "status").GetAttribute("aria-label"));
        Assert.Equal("Monter Status", Button(cut, "status", up: true).GetAttribute("aria-label"));
        Assert.Equal("Descendre Status", Button(cut, "status", up: false).GetAttribute("aria-label"));
        await Button(cut, "status", up: false).ClickAsync(new());
        Assert.Equal("Status, position 3 sur 4", Status(cut));
    }

    [Fact]
    public void RefusesAListItCannotNameOrTellApart()
    {
        Interactive();
        IRenderedComponent<FlSortableList<Column>> With(string? id, string label, Func<Column, string>? itemId, Func<Column, string>? itemLabel) =>
            _context.Render<FlSortableList<Column>>(p =>
            {
                p.Add(c => c.Label, label).Add(c => c.Items, Columns).Add(c => c.ItemId, itemId).Add(c => c.ItemLabel, itemLabel);
                if (id is not null)
                {
                    p.AddUnmatched("id", id);
                }
            });

        Assert.NotNull(With("columns", "Columns", column => column.Key, column => column.Title));
        Assert.Throws<InvalidOperationException>(() => With(null, "Columns", column => column.Key, column => column.Title));
        Assert.Throws<InvalidOperationException>(() => With("columns", " ", column => column.Key, column => column.Title));
        Assert.Throws<InvalidOperationException>(() => With("columns", "Columns", null, column => column.Title));
        Assert.Throws<InvalidOperationException>(() => With("columns", "Columns", _ => "same", column => column.Title));
        Assert.Throws<InvalidOperationException>(() => With("columns", "Columns", column => column.Key, _ => " "));
        Assert.NotNull(_context.Render<FlSortableList<Column>>(p => p.Add(c => c.Label, "Columns").Add(c => c.Items, Columns)
            .Add(c => c.ItemId, column => column.Key).Add(c => c.ItemLabel, column => column.Title).Add(c => c.ReadOnly, true)));
    }

    public void Dispose() => _context.Dispose();

    // A host that saves an order before it takes it, and renders the list while it waits, as any component does.
    private sealed class SavingHost : ComponentBase
    {
        [Parameter] public bool Keeps { get; set; }

        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<Column> Items { get; private set; } = Columns;
        public List<string> Moves { get; } = [];
        public int Started { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlSortableList<Column>>(0);
            builder.AddComponentParameter(1, nameof(FlSortableList<Column>.Label), "Order of the columns");
            builder.AddComponentParameter(2, nameof(FlSortableList<Column>.Items), Items);
            builder.AddComponentParameter(3, nameof(FlSortableList<Column>.ItemId), (Func<Column, string>)(column => column.Key));
            builder.AddComponentParameter(4, nameof(FlSortableList<Column>.ItemLabel), (Func<Column, string>)(column => column.Title));
            builder.AddComponentParameter(5, nameof(FlSortableList<Column>.ItemsChanged), EventCallback.Factory.Create<IReadOnlyList<Column>>(this, SaveAsync));
            builder.AddComponentParameter(6, nameof(FlSortableList<Column>.OnReorder),
                EventCallback.Factory.Create<FlSortableMove>(this, move => Moves.Add($"{move.ItemId}:{move.OldIndex}>{move.NewIndex}")));
            builder.AddAttribute(7, "id", "columns");
            builder.CloseComponent();
        }

        private async Task SaveAsync(IReadOnlyList<Column> items)
        {
            Started++;
            await Gate.Task;
            if (!Keeps)
            {
                Items = items;
            }
        }
    }

    private sealed class French : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.SortableReorder => "Réordonner {0}",
            FlText.SortableMoveUp => "Monter {0}",
            FlText.SortableMoveDown => "Descendre {0}",
            FlText.SortableMoved => "{0}, position {1} sur {2}",
            _ => null,
        };
    }
}
