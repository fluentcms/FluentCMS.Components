using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlNumberInputTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Plan _model = new();

    [Fact]
    public void RendersTheNativeSpinButtonTheUnitAndTheTwoStepButtons()
    {
        var cut = _context.Render<FlNumberInput<int>>(p => Bind(p, () => _model.Seats).Add(n => n.Min, 1).Add(n => n.Max, 50)
            .Add(n => n.Suffix, "seats").AddUnmatched("aria-label", "Seats"));

        var box = cut.Find("span");
        Assert.Equal("fl-input fl-number-input", box.ClassName);
        Assert.Collection(box.Children,
            input =>
            {
                Assert.Equal("INPUT", input.TagName);
                Assert.Equal("fl-input__control fl-number-input__control", input.ClassName);
                Assert.Equal("number", input.GetAttribute("type"));
                Assert.Equal("1", input.GetAttribute("min"));
                Assert.Equal("50", input.GetAttribute("max"));
                Assert.False(input.HasAttribute("step"));
                Assert.Equal("5", input.GetAttribute("value"));
                Assert.Equal("5", input.GetAttribute("data-fl-value"));
                Assert.Equal("_model.Seats", input.GetAttribute("name"));
                Assert.False(input.HasAttribute("data-fl-live"));
            },
            unit => Assert.Equal("fl-input__affix", unit.ClassName),
            decrease => Step(decrease, "Decrease"),
            increase => Step(increase, "Increase"));
        Assert.Equal([FlIcons.Minus.Content, FlIcons.Plus.Content], cut.FindComponents<FlIcon>().Select(icon => icon.Instance.Icon.Content));
    }

    [Fact]
    public void ModifiersAndPrefixFollowTheDesign()
    {
        var cut = _context.Render<FlNumberInput<decimal>>(p => Bind(p, () => _model.Price).Add(n => n.Step, 0.01m).Add(n => n.Min, 0m)
            .Add(n => n.Prefix, "USD").Add(n => n.AlignEnd, true).Add(n => n.Size, FlSize.Large).AddUnmatched("class", "host")
            .AddUnmatched("aria-label", "Price"));

        Assert.Equal("fl-input fl-input--l fl-number-input fl-number-input--end host", cut.Find("span").ClassName);
        Assert.Equal("fl-input__affix", cut.Find("span > span:first-child").ClassName);
        Assert.Equal("0.01", cut.Find("input").GetAttribute("step"));

        cut.Render(p => p.Add(n => n.ShowSteps, false));
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void AFractionalTypeWithoutAStepAcceptsAnyValueAndLeavesTheStepsOut()
    {
        var cut = _context.Render<FlNumberInput<double>>(p => Bind(p, () => _model.Weight).AddUnmatched("aria-label", "Weight"));
        Assert.Equal("any", cut.Find("input").GetAttribute("step"));
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void TheWireValueIsInvariantWhateverTheCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            _model.Weight = 12.5;
            var cut = _context.Render<FlNumberInput<double>>(p => Bind(p, () => _model.Weight).Add(n => n.Step, 0.5m).Add(n => n.Min, 0.5m)
                .AddUnmatched("aria-label", "Weight"));
            var input = cut.Find("input");
            Assert.Equal("12.5", input.GetAttribute("value"));
            Assert.Equal("0.5", input.GetAttribute("step"));
            Assert.Equal("0.5", input.GetAttribute("min"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task BlankIsNullForANullableTypeAndZeroIsZero()
    {
        _model.Limit = 7;
        int? received = -1;
        var cut = _context.Render<FlNumberInput<int?>>(p => p.Add(n => n.Value, _model.Limit).Add(n => n.ValueChanged, v => received = v)
            .Add(n => n.ValueExpression, () => _model.Limit).AddUnmatched("aria-label", "Limit"));

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "" });
        Assert.Null(received);
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "0" });
        Assert.Equal(0, received);
    }

    [Fact]
    public async Task MalformedTextIsAParsingErrorNamedAfterTheFieldLabel()
    {
        var edit = new EditContext(_model);
        int changes = 0;
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit).Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
        {
            builder.OpenComponent<FlField>(0);
            builder.AddComponentParameter(1, nameof(FlField.Label), "Seats");
            builder.AddComponentParameter(2, nameof(FlField.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<FlNumberInput<int>>(0);
                inner.AddComponentParameter(1, nameof(FlNumberInput<int>.Value), _model.Seats);
                inner.AddComponentParameter(2, nameof(FlNumberInput<int>.ValueChanged), EventCallback.Factory.Create<int>(this, _ => changes++));
                inner.AddComponentParameter(3, nameof(FlNumberInput<int>.ValueExpression), (Expression<Func<int>>)(() => _model.Seats));
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        })));

        foreach (string text in new[] { "abc", "" })
        {
            await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = text });
            var input = cut.Find("input");
            Assert.Equal("true", input.GetAttribute("aria-invalid"));
            Assert.Equal("Enter a number for Seats.", cut.Find(".fl-field__error").TextContent);
            Assert.StartsWith($"{input.Id}__error", input.GetAttribute("aria-describedby"), StringComparison.Ordinal);
        }
        Assert.Equal(0, changes);
        Assert.Equal(5, _model.Seats);

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "8" });
        Assert.Equal(1, changes);
        Assert.Empty(cut.FindAll(".fl-field__error"));
    }

    [Fact]
    public async Task UpdateOnInputCommitsAParsableTextAndKeepsItAsTyped()
    {
        var heard = new List<double>();
        var cut = _context.Render<FlNumberInput<double>>(p => p.Add(n => n.Value, _model.Weight).Add(n => n.ValueChanged, heard.Add)
            .Add(n => n.ValueExpression, () => _model.Weight).Add(n => n.UpdateOnInput, true).AddUnmatched("aria-label", "Weight"));
        Assert.True(cut.Find("input").HasAttribute("data-fl-live"));

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "1.5" });
        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "1.50" });
        Assert.Equal([1.5], heard);
        Assert.Equal("1.50", cut.Find("input").GetAttribute("value"));
        Assert.Equal("1.5", cut.Find("input").GetAttribute("data-fl-value"));

        // Change sends nothing new and shows the value as the component writes it.
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "1.50" });
        Assert.Equal([1.5], heard);
        Assert.Equal("1.5", cut.Find("input").GetAttribute("value"));

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "2.0" });
        cut.Render(p => p.Add(n => n.Value, 3d));
        Assert.Equal("3", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task UpdateOnInputCommitsNothingForAPartialTextAndShowsTheErrorOnChange()
    {
        var edit = new EditContext(_model);
        int changes = 0;
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit).Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
        {
            builder.OpenComponent<FlField>(0);
            builder.AddComponentParameter(1, nameof(FlField.Label), "Seats");
            builder.AddComponentParameter(2, nameof(FlField.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<FlNumberInput<int>>(0);
                inner.AddComponentParameter(1, nameof(FlNumberInput<int>.Value), _model.Seats);
                inner.AddComponentParameter(2, nameof(FlNumberInput<int>.ValueChanged), EventCallback.Factory.Create<int>(this, _ => changes++));
                inner.AddComponentParameter(3, nameof(FlNumberInput<int>.ValueExpression), (Expression<Func<int>>)(() => _model.Seats));
                inner.AddComponentParameter(4, nameof(FlNumberInput<int>.UpdateOnInput), true);
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        })));

        foreach (string text in new[] { "-", "" })
        {
            await cut.Find("input").InputAsync(new ChangeEventArgs { Value = text });
            Assert.Equal(text, cut.Find("input").GetAttribute("value"));
            Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));
            Assert.Empty(cut.FindAll(".fl-field__error"));
        }
        Assert.Equal(0, changes);
        Assert.Equal(5, _model.Seats);

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "" });
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
        Assert.Equal("Enter a number for Seats.", cut.Find(".fl-field__error").TextContent);

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "8" });
        Assert.Equal(1, changes);
        Assert.Empty(cut.FindAll(".fl-field__error"));
    }

    [Fact]
    public async Task UpdateOnInputCommitsAClearedNullableValue()
    {
        _model.Limit = 7;
        var heard = new List<int?>();
        var cut = _context.Render<FlNumberInput<int?>>(p => p.Add(n => n.Value, _model.Limit).Add(n => n.ValueChanged, heard.Add)
            .Add(n => n.ValueExpression, () => _model.Limit).Add(n => n.UpdateOnInput, true).AddUnmatched("aria-label", "Limit"));

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "" });
        Assert.Equal([null], heard);
        Assert.Equal("", cut.Find("input").GetAttribute("value"));
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "" });
        Assert.Equal([null], heard);
    }

    [Fact]
    public async Task TheParsingErrorIsLocalizedAndAHostMessageStillWins()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new StepTexts());
        var edit = new EditContext(_model);
        Expression<Func<int>> expression = () => _model.Seats;
        var field = FieldIdentifier.Create(expression);
        string? parsingErrorMessage = null;
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit).Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
        {
            builder.OpenComponent<FlNumberInput<int>>(0);
            builder.AddComponentParameter(1, nameof(FlNumberInput<int>.Value), _model.Seats);
            builder.AddComponentParameter(2, nameof(FlNumberInput<int>.ValueExpression), expression);
            builder.AddAttribute(3, "aria-label", "Places");
            if (parsingErrorMessage is not null)
            {
                builder.AddComponentParameter(4, nameof(FlNumberInput<int>.ParsingErrorMessage), parsingErrorMessage);
            }
            builder.CloseComponent();
        })));

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "abc" });
        Assert.Equal("Nombre pour Seats", Assert.Single(edit.GetValidationMessages(field)));

        parsingErrorMessage = "{0} takes digits only.";
        cut.Render();
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "x" });
        Assert.Equal("Seats takes digits only.", Assert.Single(edit.GetValidationMessages(field)));
    }

    [Fact]
    public void UnsupportedTypesAreTheFrameworkError()
    {
        var error = Assert.ThrowsAny<Exception>(() => _context.Render<FlNumberInput<string?>>(p => p.Add(n => n.Value, "1")
            .Add(n => n.ValueExpression, () => _model.Code).AddUnmatched("aria-label", "Code")));
        Assert.Contains("not a supported numeric type", (error.InnerException ?? error).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadOnlyAndDisabledTurnTheStepsOff()
    {
        var cut = _context.Render<FlNumberInput<int>>(p => Bind(p, () => _model.Seats).Add(n => n.ReadOnly, true).AddUnmatched("aria-label", "Seats"));
        Assert.True(cut.Find("input").HasAttribute("readonly"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));

        cut.Render(p => p.Add(n => n.ReadOnly, false).Add(n => n.Disabled, true));
        Assert.True(cut.Find("input").HasAttribute("disabled"));
        Assert.False(cut.Find("input").HasAttribute("readonly"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));

        cut.Render(p => p.Add(n => n.Disabled, false));
        Assert.All(cut.FindAll("button"), button => Assert.False(button.HasAttribute("disabled")));
    }

    [Fact]
    public void InAFieldTheUnitDescribesTheValueAfterTheFieldsParts()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Timeout").Add(f => f.Required, true).Add(f => f.Help, "From 5 to 600.")
            .AddChildContent<FlNumberInput<int>>(n => Bind(n, () => _model.Seats).Add(x => x.Suffix, "seconds").Add(x => x.Min, 5).Add(x => x.Max, 600)
                .Add(x => x.Step, 5).AddUnmatched("aria-describedby", "policy")));

        var input = cut.Find("input");
        string id = input.Id!;
        Assert.Matches("^fl-seats_[0-9a-z]{7}$", id);
        Assert.True(input.HasAttribute("required"));
        Assert.Equal($"{id}__help {id}__suffix policy", input.GetAttribute("aria-describedby"));
        Assert.Equal("seconds", cut.Find($"#{id}__suffix").TextContent);
        Assert.Equal(id, cut.Find("label").GetAttribute("for"));
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void AHostNameInAnyCaseWinsAndTheComponentOwnsItsStateAttributes()
    {
        var host = new Dictionary<string, object>
        {
            ["Name"] = "seats", ["aria-label"] = "Seats", ["TYPE"] = "text", ["step"] = "3", ["min"] = "-9", ["disabled"] = true, ["inputmode"] = "numeric",
        };
        var cut = _context.Render<FlNumberInput<int>>(p => Bind(p, () => _model.Seats).Add(n => n.AdditionalAttributes, host));
        var input = cut.Find("input");
        Assert.Equal("seats", input.GetAttribute("name"));
        Assert.Equal("number", input.GetAttribute("type"));
        foreach (string name in new[] { "step", "min", "disabled" })
        {
            Assert.False(input.HasAttribute(name), name);
        }
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
    }

    [Fact]
    public void StepNamesAreLocalized()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new StepTexts());
        var cut = _context.Render<FlNumberInput<int>>(p => Bind(p, () => _model.Seats).AddUnmatched("aria-label", "Seats"));
        Assert.Equal(["Diminuer", "Augmenter"], cut.FindAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    public void Dispose() => _context.Dispose();

    private static void Step(AngleSharp.Dom.IElement button, string name)
    {
        Assert.Equal("BUTTON", button.TagName);
        Assert.Equal("fl-number-input__step", button.ClassName);
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("-1", button.GetAttribute("tabindex"));
        Assert.Equal(name, button.GetAttribute("aria-label"));
        Assert.NotNull(button.QuerySelector("svg.fl-icon[aria-hidden='true']"));
    }

    private static ComponentParameterCollectionBuilder<FlNumberInput<T>> Bind<T>(ComponentParameterCollectionBuilder<FlNumberInput<T>> p, Expression<Func<T>> expression) =>
        p.Add(n => n.Value, expression.Compile()()).Add(n => n.ValueChanged, _ => { }).Add(n => n.ValueExpression, expression);

    internal sealed class Plan
    {
        public int Seats { get; set; } = 5;
        public int? Limit { get; set; }
        public double Weight { get; set; } = 12.5;
        public decimal Price { get; set; } = 240.00m;
        public string? Code { get; set; }
    }

    private sealed class StepTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.NumberInputDecrease => "Diminuer",
            FlText.NumberInputIncrease => "Augmenter",
            FlText.NumberInputInvalid => "Nombre pour {0}",
            _ => null,
        };
    }
}
