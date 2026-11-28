using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlSelectTests : IDisposable
{
    private static readonly FlSelectOption[] Cities =
    [
        new("br", "Berlin") { Group = "Europe" },
        new("li", "Lisbon") { Group = "Europe", Disabled = true },
        new("stockholm", "Stockholm") { Group = "Europe" },
        new("other", "Other"),
        new("toronto", "Toronto") { Group = "Americas" },
    ];
    private static readonly string[] ExpectedValues = ["", "br", "li", "stockholm", "other", "toronto"];
    private static readonly string[] ExpectedGroups = ["Europe", "Americas"];

    private readonly BunitContext _context = new();
    private readonly Choice _model = new();

    public FlSelectTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    [Fact]
    public void RendersNativeOptionsInOrderWithASelectedAttributeAndAnInertChevron()
    {
        _model.City = "stockholm";
        var cut = _context.Render<FlSelect>(p => Bind(p).Add(s => s.Placeholder, "Choose a city")
            .Add(s => s.Size, FlSize.Small).AddUnmatched("aria-label", "City"));

        Assert.Equal("fl-select fl-select--s", cut.Find("span").ClassName);
        Assert.Equal(ExpectedValues, cut.FindAll("option").Select(option => option.GetAttribute("value")));
        Assert.Equal(ExpectedGroups, cut.FindAll("optgroup").Select(group => group.GetAttribute("label")));
        Assert.Equal("stockholm", Assert.Single(cut.FindAll("option[selected]")).GetAttribute("value"));
        Assert.Equal("li", Assert.Single(cut.FindAll("option[disabled]")).GetAttribute("value"));
        Assert.Equal("City", cut.Find("select").GetAttribute("aria-label"));
        Assert.Equal("_model.City", cut.Find("select").GetAttribute("name"));
        Assert.NotNull(cut.Find("span > select + svg.fl-select__chevron[aria-hidden=true][focusable=false]"));
    }

    [Fact]
    public async Task MapsTheEmptyOptionToNullAndFollowsProgrammaticValueChanges()
    {
        _model.City = "br";
        var cut = _context.Render<FlSelect>(p => Bind(p).Add(s => s.Placeholder, "Choose a city"));

        await cut.Find("select").ChangeAsync("toronto");
        Assert.Equal("toronto", _model.City);
        await cut.Find("select").ChangeAsync("");
        Assert.Null(_model.City);

        cut.Render(p => p.Add(s => s.Value, "stockholm"));
        Assert.Equal("stockholm", Assert.Single(cut.FindAll("option[selected]")).GetAttribute("value"));
        cut.Render(p => p.Add(s => s.Value, "not-in-list").Add(s => s.Placeholder, null));
        Assert.Equal("", Assert.Single(cut.FindAll("option[selected]")).GetAttribute("value"));
    }

    [Fact]
    public void ReplacingOptionsCanRemoveTheSelectedValueWithoutRewritingTheModel()
    {
        _model.City = "li";
        var cut = _context.Render<FlSelect>(p => Bind(p));
        Assert.NotNull(cut.Find("option[value=li][selected][disabled]"));

        cut.Render(p => p.Add(s => s.Options, [new("br", "Berlin")]));

        Assert.NotNull(cut.Find("option[value=''][selected]"));
        Assert.Equal("li", _model.City);
        cut.Render(p => p.Add(s => s.Value, ""));
        Assert.NotNull(cut.Find("option[value=''][selected]"));
    }

    [Fact]
    public void HostsCanNameAndLabelTheNativeControlButCannotTurnItIntoAListbox()
    {
        var host = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["NAME"] = "city_code", ["ID"] = "city-picker", ["class"] = "host-box", ["aria-labelledby"] = "city-caption",
            ["value"] = "br", ["multiple"] = true, ["size"] = 4, ["readonly"] = true,
        };
        var cut = _context.Render<FlSelect>(p => Bind(p).Add(s => s.Disabled, true).Add(s => s.AdditionalAttributes, host));

        var control = cut.Find("select");
        Assert.Equal("city_code", control.GetAttribute("name"));
        Assert.Equal("city-picker", control.Id);
        Assert.Equal("city-caption", control.GetAttribute("aria-labelledby"));
        Assert.True(control.HasAttribute("disabled"));
        Assert.False(control.HasAttribute("multiple"));
        Assert.False(control.HasAttribute("size"));
        Assert.False(control.HasAttribute("readonly"));
        Assert.Equal("fl-select host-box", cut.Find("span").ClassName);
        Assert.False(host.ContainsKey("name"));
    }

    [Fact]
    public void FieldUsesTheControlsActualIdAndKeepsOrderedDescriptionsAfterUpdates()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "City").Add(f => f.Help, "Where you work.")
            .Add(f => f.Required, true).Add(f => f.For, "initial-city").Add(f => f.Error, "Choose a city.")
            .AddChildContent<FlSelect>(s => Bind(s).AddUnmatched("aria-describedby", "policy\tpolicy")));

        Assert.Equal("initial-city", cut.Find("select").Id);
        Assert.Equal("initial-city__error initial-city__help policy", cut.Find("select").GetAttribute("aria-describedby"));
        Assert.Equal("true", cut.Find("select").GetAttribute("aria-invalid"));
        Assert.True(cut.Find("select").HasAttribute("required"));

        cut.Render(p => p.Add(f => f.Error, null).Add(f => f.For, "updated-city"));
        Assert.Equal("updated-city", cut.Find("select").Id);
        Assert.Equal("updated-city", cut.Find("label").GetAttribute("for"));
        Assert.Equal("updated-city__help policy", cut.Find("select").GetAttribute("aria-describedby"));
        Assert.Null(cut.Find("select").GetAttribute("aria-invalid"));

        cut.Render(p => p.AddChildContent<FlSelect>(s => Bind(s).AddUnmatched("ID", "host-city")));
        Assert.Equal("host-city", cut.Find("select").Id);
        Assert.Equal("host-city", cut.Find("label").GetAttribute("for"));
    }

    [Fact]
    public async Task UsesFrameworkBindingAndValidationInsideAnEditForm()
    {
        var editContext = new EditContext(_model);
        var messages = new ValidationMessageStore(editContext);
        Expression<Func<string?>> expression = () => _model.City;
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, editContext)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<FlSelect>(0);
                builder.AddComponentParameter(1, nameof(FlSelect.Options), Cities);
                builder.AddComponentParameter(2, nameof(FlSelect.Value), _model.City);
                builder.AddComponentParameter(3, nameof(FlSelect.ValueChanged), EventCallback.Factory.Create<string?>(this, v => _model.City = v));
                builder.AddComponentParameter(4, nameof(FlSelect.ValueExpression), expression);
                builder.CloseComponent();
            })));
        await cut.Find("select").ChangeAsync("toronto");
        Assert.Equal("toronto", _model.City);
        await cut.InvokeAsync(() =>
        {
            messages.Add(editContext.Field(nameof(Choice.City)), "Use the local city.");
            editContext.NotifyValidationStateChanged();
        });
        Assert.Equal("true", cut.Find("select").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void EmptyAndDuplicateValuesAreNotPermittedInTheOptionSource()
    {
        var empty = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSelect>(p => Bind(p, [new("", "Choose")])));
        Assert.Contains("empty", empty.Message, StringComparison.OrdinalIgnoreCase);
        var duplicate = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSelect>(p => Bind(p, [new("city", "One"), new("city", "Two")])));
        Assert.Contains("unique", duplicate.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MissingExpressionIsStillTheFrameworkError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSelect>(p => p.Add(s => s.Value, "br")));
        Assert.Contains("ValueExpression", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    private ComponentParameterCollectionBuilder<FlSelect> Bind(ComponentParameterCollectionBuilder<FlSelect> parameters, IReadOnlyList<FlSelectOption>? options = null) =>
        parameters.Add(s => s.Options, options ?? Cities).Add(s => s.Value, _model.City).Add(s => s.ValueExpression, () => _model.City)
            .Add(s => s.ValueChanged, v => _model.City = v);

    private sealed class Choice
    {
        public string? City { get; set; }
    }
}
