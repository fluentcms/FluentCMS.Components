using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlSliderTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Image _model = new();

    public FlSliderTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    [Fact]
    public void RendersTheNativeRangeAndItsValueBesideIt()
    {
        var cut = _context.Render<FlSlider<int>>(p => Bind(p, () => _model.FocalX).AddUnmatched("aria-label", "Across").AddUnmatched("class", "host"));

        var wrapper = cut.Find("span");
        Assert.Equal("fl-slider host", wrapper.ClassName);
        Assert.Collection(wrapper.Children,
            input =>
            {
                Assert.Equal("INPUT", input.TagName);
                Assert.Equal("fl-slider__control", input.ClassName);
                Assert.Equal("range", input.GetAttribute("type"));
                Assert.Equal(("0", "100", "1"), (input.GetAttribute("min"), input.GetAttribute("max"), input.GetAttribute("step")));
                Assert.Equal("40", input.GetAttribute("value"));
                Assert.Equal("_model.FocalX", input.GetAttribute("name"));
                Assert.Equal("Across", input.GetAttribute("aria-label"));
                Assert.False(input.HasAttribute("aria-valuetext"));
                Assert.False(input.HasAttribute("disabled"));
                Assert.True(input.HasAttribute("data-fl-static"));
            },
            shown =>
            {
                Assert.Equal("OUTPUT", shown.TagName);
                Assert.Equal("fl-slider__value", shown.ClassName);
                Assert.Equal("true", shown.GetAttribute("aria-hidden"));
                Assert.Equal("40", shown.TextContent);
            });
    }

    [Fact]
    public void LimitsStepAndValueTextAreInvariantAndOwned()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var host = new Dictionary<string, object>
            {
                ["aria-label"] = "Opacity", ["TYPE"] = "text", ["min"] = "-9", ["aria-valuetext"] = "host", ["Name"] = "opacity",
            };
            var cut = _context.Render<FlSlider<decimal>>(p => Bind(p, () => _model.Opacity).Add(s => s.Min, 0m).Add(s => s.Max, 1m)
                .Add(s => s.Step, 0.05m).Add(s => s.ValueText, "80 per cent").Add(s => s.AdditionalAttributes, host));

            var input = cut.Find("input");
            Assert.Equal("range", input.GetAttribute("type"));
            Assert.Equal(("0", "1", "0.05"), (input.GetAttribute("min"), input.GetAttribute("max"), input.GetAttribute("step")));
            Assert.Equal("0.8", input.GetAttribute("value"));
            Assert.Equal("80 per cent", input.GetAttribute("aria-valuetext"));
            Assert.Equal("opacity", input.GetAttribute("name"));
            Assert.Equal("0.8", cut.Find("output").TextContent);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task MovingTheThumbChangesTheValueAtOnce()
    {
        int? changed = null;
        var cut = _context.Render<FlSlider<int>>(p => p.Add(s => s.Value, _model.FocalX).Add(s => s.ValueChanged, value => changed = value)
            .Add(s => s.ValueExpression, () => _model.FocalX).AddUnmatched("aria-label", "Across"));

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "65" });
        Assert.Equal(65, changed);
        Assert.Equal("65", cut.Find("output").TextContent);
    }

    [Fact]
    public void OnlyStaticMarkupAsksTheScriptToKeepTheValueInStep()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = _context.Render<FlSlider<int>>(p => Bind(p, () => _model.FocalX).AddUnmatched("aria-label", "Across").AddUnmatched("data-fl-static", "x"));
        Assert.False(cut.Find("input").HasAttribute("data-fl-static"));
    }

    [Fact]
    public void ReadOnlyIsADisabledRangeWhoseValueIsStillPosted()
    {
        var cut = _context.Render<FlSlider<int>>(p => Bind(p, () => _model.Width).Add(s => s.Min, 320).Add(s => s.Max, 1920).Add(s => s.Step, 80)
            .Add(s => s.ReadOnly, true).AddUnmatched("aria-label", "Width"));

        Assert.Equal("fl-slider fl-slider--read-only", cut.Find("span").ClassName);
        var range = cut.Find("input[type=range]");
        Assert.True(range.HasAttribute("disabled"));
        Assert.False(range.HasAttribute("name"));
        var hidden = cut.Find("input[type=hidden]");
        Assert.Equal(("_model.Width", "1280"), (hidden.GetAttribute("name"), hidden.GetAttribute("value")));

        cut.Render(p => p.Add(s => s.Disabled, true));
        Assert.Empty(cut.FindAll("input[type=hidden]"));
        Assert.True(cut.Find("input").HasAttribute("disabled"));

        cut.Render(p => p.Add(s => s.ReadOnly, false).Add(s => s.Disabled, false));
        Assert.Equal("fl-slider", cut.Find("span").ClassName);
        Assert.False(cut.Find("input").HasAttribute("disabled"));
        Assert.Equal("_model.Width", cut.Find("input").GetAttribute("name"));
    }

    [Fact]
    public void AHostFormReachesTheReadOnlyValueThatIsPosted()
    {
        var cut = _context.Render<FlSlider<int>>(p => Bind(p, () => _model.Width).Add(s => s.Min, 320).Add(s => s.Max, 1920).Add(s => s.Step, 80)
            .Add(s => s.ReadOnly, true).AddUnmatched("aria-label", "Width").AddUnmatched("form", "elsewhere"));

        Assert.Equal("elsewhere", cut.Find("input[type=range]").GetAttribute("form"));
        Assert.Equal("elsewhere", cut.Find("input[type=hidden]").GetAttribute("form"));
    }

    [Fact]
    public void InAFieldTheLabelAndHelpDescribeTheRangeAndAnErrorMarksIt()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Focal point, across").Add(f => f.Help, "0 is the left edge.")
            .Add(f => f.Error, "Choose a point.")
            .AddChildContent<FlSlider<int>>(s => Bind(s, () => _model.FocalX).AddUnmatched("aria-describedby", "policy")));

        var input = cut.Find("input");
        string id = input.Id!;
        Assert.Equal(id, cut.Find("label").GetAttribute("for"));
        Assert.Equal(id, cut.Find("output").GetAttribute("for"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.StartsWith($"{id}__", input.GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.EndsWith(" policy", input.GetAttribute("aria-describedby"), StringComparison.Ordinal);
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void AnInvalidFieldOfTheEditContextGetsTheValidationClass()
    {
        var edit = new EditContext(_model);
        var messages = new ValidationMessageStore(edit);
        var field = FieldIdentifier.Create(() => _model.FocalX);
        messages.Add(field, "Out of the image.");

        var cut = _context.Render<CascadingValue<EditContext>>(p => p.Add(c => c.Value, edit)
            .AddChildContent<FlSlider<int>>(s => Bind(s, () => _model.FocalX).AddUnmatched("aria-label", "Across")));

        var input = cut.Find("input");
        Assert.Contains("invalid", input.ClassList);
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void ANullableTypeAndAnEmptyRangeThrow()
    {
        var nullable = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSlider<int?>>(p => p.Add(s => s.Value, 1)
            .Add(s => s.ValueExpression, () => _model.Optional).AddUnmatched("aria-label", "Optional")));
        Assert.Contains("cannot be null", nullable.Message, StringComparison.Ordinal);

        var empty = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSlider<int>>(p => Bind(p, () => _model.FocalX)
            .Add(s => s.Min, 10).Add(s => s.Max, 10).AddUnmatched("aria-label", "Across")));
        Assert.Contains("must be greater than its Min", empty.Message, StringComparison.Ordinal);

        var step = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSlider<int>>(p => Bind(p, () => _model.FocalX)
            .Add(s => s.Step, 0).AddUnmatched("aria-label", "Across")));
        Assert.Contains("Step of a FlSlider must be greater than zero", step.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    private static ComponentParameterCollectionBuilder<FlSlider<T>> Bind<T>(ComponentParameterCollectionBuilder<FlSlider<T>> p, Expression<Func<T>> expression) =>
        p.Add(s => s.Value, expression.Compile()()).Add(s => s.ValueChanged, _ => { }).Add(s => s.ValueExpression, expression);

    internal sealed class Image
    {
        public int FocalX { get; set; } = 40;
        public int Width { get; set; } = 1280;
        public decimal Opacity { get; set; } = 0.8m;
        public int? Optional { get; set; }
    }
}
