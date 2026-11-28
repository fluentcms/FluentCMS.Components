using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace FluentCMS.Components.Tests.Forms;

// The identity contract of a field: which id the control takes, when it changes, and that generated
// ids and parts never collide. These follow the review fixture of #69 (69-review-identity).
public sealed class FlFieldIdentityTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void ARootRenderedAloneGivesItsFieldsTheIdsTheyHadBesideAnotherRoot()
    {
        var page = new Project();
        var island = new Project();
        // Prerendering renders both roots in one scope; the interactive root then renders alone in another.
        var both = _context.Render<Fields>(p => p.Add(f => f.Items, [("Dashboard project name", page), ("Interactive project name", island)]));
        using var interactive = new BunitContext();
        var alone = interactive.Render<Fields>(p => p.Add(f => f.Items, [("Interactive project name", island)]));

        string[] prerendered = [.. both.FindAll("input").Select(input => input.Id!)];
        string takeover = alone.Find("input").Id!;
        Assert.Equal(prerendered[1], takeover);
        Assert.NotEqual(prerendered[0], takeover);
        Assert.Equal(alone.Find("label").GetAttribute("for"), takeover);
        Assert.Equal($"{takeover}__help", alone.Find(".fl-field__help").Id);
    }

    [Fact]
    public void RepeatedIdenticalSiblingsInOneRootAreKeptApartInRenderOrder()
    {
        Project[] items = [new(), new(), new()];
        var cut = _context.Render<Fields>(p => p.Add(f => f.Items, [.. items.Select(item => ("Name", item))]));
        string[] ids = [.. cut.FindAll("input").Select(input => input.Id!)];
        Assert.Equal([ids[0], ids[0] + "_2", ids[0] + "_3"], ids);
        FieldAssert.Wired(cut.Find("div"));

        using var renewed = new BunitContext();
        Assert.Equal(ids, renewed.Render<Fields>(p => p.Add(f => f.Items, [.. items.Select(item => ("Name", item))])).FindAll("input").Select(input => input.Id!));
    }

    [Fact]
    public void AGeneratedControlCannotSpellAnotherFieldsPart()
    {
        var model = new Project();
        var cut = _context.Render<Probe>(p => p.Add(x => x.Content, builder =>
        {
            Field(builder, 0, "Product SKU", "Enter the product SKU here.", null, () => model.Sku, null);
            Field(builder, 20, "SKU display help text", "Help", null, () => model.Sku_Help, null);
        }));
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void AHostIdOutsideTheReservedFormCannotCollideWithAGeneratedOne()
    {
        var model = new Project();
        var cut = _context.Render<Probe>(p => p.Add(x => x.Content, builder =>
        {
            Field(builder, 0, "Inventory name", "Inventory help", null, () => model.Slug, null);
            Field(builder, 20, "Shipping slug", "Shipping help", null, () => model.Slug, "fl-slug");
        }));
        FieldAssert.Wired(cut.Find("div"));
        Assert.Equal("fl-slug", cut.FindAll("input")[1].Id);
    }

    [Fact]
    public void ChangingForMovesTheLabelThePartsAndTheInputTogether()
    {
        var model = new Project();
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Workspace name").Add(f => f.For, "workspace-initial")
            .Add(f => f.Help, "Shown in the list.").AddChildContent<FlTextInput>(i => Bind(i, () => model.Workspace)));
        Assert.Equal("workspace-initial", cut.Find("input").Id);

        cut.Render(p => p.Add(f => f.For, "workspace-next"));
        Assert.Equal("workspace-next", cut.Find("input").Id);
        Assert.Equal("workspace-next", cut.Find("label").GetAttribute("for"));
        Assert.Equal("workspace-next__help", cut.Find("input").GetAttribute("aria-describedby"));

        cut.Render(p => p.Add(f => f.For, null));
        Assert.StartsWith("fl-workspace_", cut.Find("input").Id, StringComparison.Ordinal);
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void ChangingOrRemovingTheControlsIdMovesTheLabelWithIt()
    {
        var model = new Project();
        string? id = "region-initial";
        var cut = _context.Render<Probe>(p => p.Add(x => x.Content, builder => Field(builder, 0, "Region", "Default region.", null, () => model.Region, id)));
        Assert.Equal("region-initial", cut.Find("input").Id);

        id = "region-next";
        cut.Render(p => p.Add(x => x.Content, builder => Field(builder, 0, "Region", "Default region.", null, () => model.Region, id)));
        Assert.Equal("region-next", cut.Find("label").GetAttribute("for"));
        Assert.Equal("region-next", cut.Find("input").Id);

        id = null;
        cut.Render(p => p.Add(x => x.Content, builder => Field(builder, 0, "Region", "Default region.", null, () => model.Region, id)));
        Assert.StartsWith("fl-region_", cut.Find("input").Id, StringComparison.Ordinal);
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void TheControlsIdWinsOverForAndTheLabelFollowsItOnEveryUpdate()
    {
        var model = new Project();
        string forId = "owner-email";
        string id = "owner-email";
        void Render(IRenderedComponent<Probe>? cut, out IRenderedComponent<Probe> result)
        {
            RenderFragment content = builder => Field(builder, 0, "Email", "Shown on your profile.", forId, () => model.Email, id);
            result = cut is null ? _context.Render<Probe>(p => p.Add(x => x.Content, content)) : cut;
            if (cut is not null)
            {
                cut.Render(p => p.Add(x => x.Content, content));
            }
        }
        void AssertNamed(IRenderedComponent<Probe> cut, string expected)
        {
            Assert.Equal(expected, cut.Find("input").Id);
            Assert.Equal(expected, cut.Find("label").GetAttribute("for"));
            Assert.Equal($"{expected}__help", cut.Find("input").GetAttribute("aria-describedby"));
            FieldAssert.Wired(cut.Find("div"));
        }

        Render(null, out var cut);
        AssertNamed(cut, "owner-email");

        // Only the control's id changes: it wins over For.
        id = "editor-email";
        Render(cut, out _);
        AssertNamed(cut, "editor-email");

        // Both change in one update: the field hears its new For before its control hears its new id.
        forId = "reviewer-email";
        id = "reviewer-email";
        Render(cut, out _);
        AssertNamed(cut, "reviewer-email");

        // A first render that disagrees follows the same rule.
        var first = _context.Render<Probe>(p => p.Add(x => x.Content, builder => Field(builder, 0, "Email", "Help", "chosen", () => model.Email, "own")));
        AssertNamed(first, "own");
    }

    [Fact]
    public void ForNamesOnlyTheOneControlOfAField()
    {
        var model = new Project();
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Size").Add(f => f.For, "size").Add(f => f.Help, "Width and height.")
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                Input(builder, 0, () => model.Width, "Width", null, null);
                Input(builder, 10, () => model.Height, "Height", null, null);
            })));
        string[] ids = [.. cut.FindAll("input").Select(input => input.Id!)];
        Assert.All(ids, id => Assert.StartsWith("fl-", id, StringComparison.Ordinal));
        Assert.Equal($"{ids[0]}__label", cut.Find("div.fl-field").GetAttribute("aria-labelledby"));
        FieldAssert.Wired(cut.Find("div.fl-field"));
    }
    [Fact]
    public void AGroupKeepsTheHostsDescriptionsAfterItsOwnPartsOnce()
    {
        var model = new Project();
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Dimensions").Add(f => f.Help, "Size of the preview.")
            .Add(f => f.Error, "Enter whole numbers.").AddUnmatched("aria-describedby", "size-policy\tsize-policy")
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                Input(builder, 0, () => model.Width, "Width", "width-policy\twidth-policy\nwidth-policy", null);
                Input(builder, 10, () => model.Height, "Height", null, null);
            })));

        var group = cut.Find("div.fl-field[role='group']");
        string width = cut.FindAll("input")[0].Id!;
        Assert.Equal($"{width}__error {width}__help size-policy", group.GetAttribute("aria-describedby"));
        Assert.Equal($"{width}__label", group.GetAttribute("aria-labelledby"));
        Assert.Equal("width-policy", cut.FindAll("input")[0].GetAttribute("aria-describedby"));
        Assert.False(cut.FindAll("input")[1].HasAttribute("aria-describedby"));
        FieldAssert.Wired(group);
    }

    [Fact]
    public void AroundOneControlTheHostsFieldDescriptionStaysOnTheField()
    {
        var model = new Project();
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Name").AddUnmatched("aria-describedby", "page-note")
            .AddChildContent<FlTextInput>(i => Bind(i, () => model.Workspace)));
        Assert.Equal("page-note", cut.Find("div.fl-field").GetAttribute("aria-describedby"));
        Assert.False(cut.Find("input").HasAttribute("aria-describedby"));
    }

    public void Dispose() => _context.Dispose();

    private static ComponentParameterCollectionBuilder<FlTextInput> Bind(ComponentParameterCollectionBuilder<FlTextInput> p, Expression<Func<string?>> expression) =>
        p.Add(i => i.Value, expression.Compile()()).Add(i => i.ValueChanged, _ => { }).Add(i => i.ValueExpression, expression);

    private static void Field(RenderTreeBuilder builder, int sequence, string label, string? help, string? forId, Expression<Func<string?>> expression, string? id)
    {
        builder.OpenComponent<FlField>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(FlField.Label), label);
        builder.AddComponentParameter(sequence + 2, nameof(FlField.Help), help);
        builder.AddComponentParameter(sequence + 3, nameof(FlField.For), forId);
        builder.AddComponentParameter(sequence + 4, nameof(FlField.ChildContent), (RenderFragment)(inner => Input(inner, 0, expression, null, null, id)));
        builder.CloseComponent();
    }

    private static void Input(RenderTreeBuilder builder, int sequence, Expression<Func<string?>> expression, string? ariaLabel, string? describedBy, string? id = null)
    {
        builder.OpenComponent<FlTextInput>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(FlTextInput.Value), expression.Compile()());
        builder.AddComponentParameter(sequence + 2, nameof(FlTextInput.ValueChanged), EventCallback.Factory.Create<string?>(new object(), _ => { }));
        builder.AddComponentParameter(sequence + 3, nameof(FlTextInput.ValueExpression), expression);
        if (ariaLabel is not null)
        {
            builder.AddAttribute(sequence + 4, "aria-label", ariaLabel);
        }
        if (describedBy is not null)
        {
            builder.AddAttribute(sequence + 5, "aria-describedby", describedBy);
        }
        // As Razor writes id="@value": the attribute is always passed, null when the host clears it.
        builder.AddAttribute(sequence + 6, "id", (object?)id);
        builder.CloseComponent();
    }

    internal sealed class Project
    {
        public string? Name { get; set; } = "Quarterly report";
        public string? Slug { get; set; }
        public string? Sku { get; set; }
        public string? Sku_Help { get; set; }
        public string? Workspace { get; set; }
        public string? Region { get; set; }
        public string? Email { get; set; }
        public string? Width { get; set; }
        public string? Height { get; set; }
    }

    internal sealed class Probe : ComponentBase
    {
        [Parameter] public RenderFragment? Content { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddContent(1, Content);
            builder.CloseElement();
        }
    }

    internal sealed class Fields : ComponentBase
    {
        [Parameter] public (string Label, Project Model)[] Items { get; set; } = [];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            foreach ((string label, Project model) in Items)
            {
                builder.OpenComponent<FlField>(1);
                builder.SetKey(model);
                builder.AddComponentParameter(2, nameof(FlField.Label), label);
                builder.AddComponentParameter(3, nameof(FlField.Help), label + " help");
                builder.AddComponentParameter(4, nameof(FlField.ChildContent), (RenderFragment)(inner => Input(inner, 0, () => model.Name, null, null)));
                builder.CloseComponent();
            }
            builder.CloseElement();
        }
    }
}
