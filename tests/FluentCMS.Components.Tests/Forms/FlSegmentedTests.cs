using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlSegmentedTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly View _model = new() { Period = "week" };

    private static readonly FlSegmentedOption[] Periods =
    [
        new("day", "Day"), new("week", "Week"), new("month", "Month"),
    ];

    [Fact]
    public async Task RendersNativeRadiosThatShareOneNameAndBindOneValue()
    {
        string? received = null;
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, value => received = value).Add(s => s.Options, Periods)
            .AddUnmatched("aria-label", "Period"));

        var group = cut.Find("div.fl-segmented[role='radiogroup']");
        Assert.Equal("Period", group.GetAttribute("aria-label"));
        var radios = cut.FindAll("label.fl-segmented__item > input.fl-segmented__control[type='radio']");
        Assert.Equal(["day", "week", "month"], radios.Select(r => r.GetAttribute("value")));
        Assert.All(radios, r => Assert.Equal("_model.Period", r.GetAttribute("name")));
        Assert.Equal([false, true, false], radios.Select(r => r.HasAttribute("checked")));
        Assert.Equal(["Day", "Week", "Month"], cut.FindAll(".fl-segmented__item > .fl-segmented__label").Select(l => l.TextContent));
        Assert.Equal(3, radios.Select(r => r.Id).Distinct().Count());

        await radios[2].ChangeAsync(new ChangeEventArgs { Value = "month" });
        Assert.Equal("month", received);
    }

    [Fact]
    public void IconCountSizeAndBlockFollowTheDesign()
    {
        FlSegmentedOption[] options = [new("list", "List") { Icon = FlIcons.Rows3 }, new("members", "Members") { Count = 3 }];
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, options)
            .Add(s => s.Size, FlSize.Small).Add(s => s.Block, true).AddUnmatched("class", "host").AddUnmatched("aria-label", "View"));

        Assert.Equal("fl-segmented fl-segmented--s fl-segmented--block host", cut.Find("div").ClassName);
        var items = cut.FindAll(".fl-segmented__item");
        Assert.NotNull(items[0].QuerySelector("input + svg.fl-icon[aria-hidden='true'] + .fl-segmented__label"));
        Assert.Equal("3", items[1].QuerySelector(".fl-segmented__label + .fl-segmented__count")!.TextContent);
        Assert.False(items[1].QuerySelector("input")!.HasAttribute("aria-label"));

        cut.Render(p => p.Add(s => s.Size, FlSize.Large).Add(s => s.Block, false));
        Assert.Equal("fl-segmented fl-segmented--l host", cut.Find("div").ClassName);
    }

    [Fact]
    public void IconOnlyNamesEachInputWithItsLabelAndCount()
    {
        FlSegmentedOption[] options = [new("list", "List") { Icon = FlIcons.Rows3 }, new("grid", "Grid") { Icon = FlIcons.LayoutGrid, Count = 12 }];
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, options).Add(s => s.IconOnly, true)
            .AddUnmatched("aria-label", "View"));

        Assert.Equal("fl-segmented fl-segmented--icon", cut.Find("div").ClassName);
        Assert.Equal(["List", "Grid 12"], cut.FindAll("input").Select(i => i.GetAttribute("aria-label")));
        Assert.Empty(cut.FindAll(".fl-segmented__label, .fl-segmented__count"));
    }

    // A hidden part of a label is read after the label and before the count, and shown nowhere.
    [Fact]
    public void AHiddenPartOfALabelJoinsTheNameOfItsOption()
    {
        FlSegmentedOption[] options =
        [
            new("phone", "Phone") { HiddenText = "(390 pixels)", Icon = FlIcons.Smartphone, Count = 2 },
            new("full", "Full width") { HiddenText = " ", Icon = FlIcons.Monitor },
        ];
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, options).AddUnmatched("aria-label", "Width"));

        var label = cut.Find(".fl-segmented__item .fl-segmented__label");
        Assert.Equal("Phone (390 pixels)", label.TextContent);
        Assert.Equal(" (390 pixels)", label.QuerySelector(":scope > span.fl-visually-hidden")!.TextContent);
        Assert.NotNull(cut.Find(".fl-segmented__label + .fl-segmented__count"));
        Assert.Empty(cut.FindAll(".fl-segmented__item:last-child .fl-visually-hidden"));

        cut.Render(p => p.Add(s => s.IconOnly, true));
        Assert.Equal(["Phone (390 pixels) 2", "Full width"], cut.FindAll("input").Select(i => i.GetAttribute("aria-label")));
    }

    [Fact]
    public void IconOnlyNeedsAnIconOnEveryOption()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { })
            .Add(s => s.Options, Periods).Add(s => s.IconOnly, true).AddUnmatched("aria-label", "Period")));
        Assert.Contains("Icon", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("dup")]
    [InlineData("blank")]
    public void OptionsNeedUniqueNonemptyValuesAndLabels(string fault)
    {
        FlSegmentedOption[] options = fault switch
        {
            "" => [new("", "Empty"), new("a", "A")],
            "dup" => [new("a", "A"), new("a", "Again")],
            _ => [new("a", " "), new("b", "B")],
        };
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { })
            .Add(s => s.Options, options).AddUnmatched("aria-label", "Choice")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void AStandaloneGroupNeedsANonblankName(string? name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSegmented>(p =>
        {
            Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, Periods);
            if (name is not null)
            {
                p.AddUnmatched("aria-label", name).AddUnmatched("aria-labelledby", name);
            }
        }));
        Assert.Contains("aria-label", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnselectedAndDisabledStatesAreNative()
    {
        _model.Period = null;
        FlSegmentedOption[] options = [new("day", "Day"), new("week", "Week") { Disabled = true }];
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, options).AddUnmatched("aria-label", "Period"));
        Assert.All(cut.FindAll("input"), r => Assert.False(r.HasAttribute("checked")));
        Assert.Equal([false, true], cut.FindAll("input").Select(r => r.HasAttribute("disabled")));

        cut.Render(p => p.Add(s => s.Disabled, true));
        Assert.All(cut.FindAll("input"), r => Assert.True(r.HasAttribute("disabled")));
    }

    [Fact]
    public void AHostRerenderMovesTheSelectionAndKeepsTheIdsEvenWhenTheOrderChanges()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Period").AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { })
            .Add(x => x.Options, Periods)));
        var before = cut.FindAll("input").ToDictionary(i => i.GetAttribute("value")!, i => i.Id);
        string groupId = cut.Find("div.fl-segmented").Id!;

        _model.Period = "day";
        cut.Render(p => p.AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { }).Add(x => x.Options, [.. Periods.Reverse()])));
        var after = cut.FindAll("input");
        Assert.Equal(["month", "week", "day"], after.Select(i => i.GetAttribute("value")));
        Assert.All(after, i => Assert.Equal(before[i.GetAttribute("value")!], i.Id));
        Assert.Equal(groupId, cut.Find("div.fl-segmented").Id);
        Assert.Equal([false, false, true], after.Select(i => i.HasAttribute("checked")));
        FieldAssert.Wired(cut.Find("div.fl-field"));
    }

    [Fact]
    public void InAFieldTheFieldIsTheNamedRadioGroupWithRequiredAndInvalid()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Density").Add(f => f.Required, true).Add(f => f.Help, "How close the rows are.")
            .Add(f => f.Error, "Choose a density.")
            .AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { }).Add(x => x.Options, [new("comfortable", "Comfortable"), new("compact", "Compact")])));

        var field = cut.Find("div.fl-field[role='radiogroup']");
        var segmented = cut.Find("div.fl-segmented");
        Assert.False(segmented.HasAttribute("role"));
        Assert.False(segmented.HasAttribute("aria-label"));
        Assert.Equal($"{segmented.Id}__label", field.GetAttribute("aria-labelledby"));
        Assert.Equal($"{segmented.Id}__error {segmented.Id}__help", field.GetAttribute("aria-describedby"));
        Assert.Equal("true", field.GetAttribute("aria-required"));
        Assert.Equal("true", field.GetAttribute("aria-invalid"));
        Assert.Equal([true, false], cut.FindAll("input").Select(i => i.HasAttribute("required")));
        Assert.Empty(cut.FindAll("label.fl-field__label"));
        FieldAssert.Wired(field);
    }

    [Fact]
    public void EditContextMessagesMarkTheFieldGroupInvalid()
    {
        var edit = new EditContext(_model);
        var messages = new ValidationMessageStore(edit);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit).Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
        {
            builder.OpenComponent<FlField>(0);
            builder.AddComponentParameter(1, nameof(FlField.Label), "Period");
            builder.AddComponentParameter(2, nameof(FlField.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<FlSegmented>(0);
                inner.AddComponentParameter(1, nameof(FlSegmented.Value), _model.Period);
                inner.AddComponentParameter(2, nameof(FlSegmented.ValueExpression), (Expression<Func<string?>>)(() => _model.Period));
                inner.AddComponentParameter(3, nameof(FlSegmented.Options), Periods);
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        })));

        cut.InvokeAsync(() =>
        {
            messages.Add(edit.Field(nameof(View.Period)), "Choose a period.");
            edit.NotifyValidationStateChanged();
        });
        Assert.Equal("true", cut.Find(".fl-field").GetAttribute("aria-invalid"));
        Assert.Equal("Choose a period.", cut.Find(".fl-field__error").TextContent);
    }

    [Fact]
    public void AHostNameInAnyCaseWinsForEveryRadio()
    {
        var host = new Dictionary<string, object> { ["NAME"] = "period", ["aria-label"] = "Period", ["role"] = "tablist" };
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, Periods).Add(s => s.AdditionalAttributes, host));
        Assert.All(cut.FindAll("input"), r => Assert.Equal("period", r.GetAttribute("name")));
        Assert.Equal("radiogroup", cut.Find("div").GetAttribute("role"));
        Assert.Equal(["NAME", "aria-label", "role"], host.Keys);
    }

    [Fact]
    public void InAFieldTheHostsDescriptionMovesToTheGroupAfterItsParts()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Period").Add(f => f.Help, "The chart's range.")
            .AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { }).Add(x => x.Options, Periods)
                .AddUnmatched("aria-describedby", "period-policy\tperiod-policy")));
        var field = cut.Find("div.fl-field[role='radiogroup']");
        string id = cut.Find("div.fl-segmented").Id!;
        Assert.Equal($"{id}__help period-policy", field.GetAttribute("aria-describedby"));
        Assert.False(cut.Find("div.fl-segmented").HasAttribute("aria-describedby"));
    }

    [Fact]
    public void TheGroupIsRequiredExactlyWhenARadioIs()
    {
        // Required by the host's own attribute, without FlField.Required.
        var host = _context.Render<FlField>(p => p.Add(f => f.Label, "Period")
            .AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { }).Add(x => x.Options, Periods).AddUnmatched("required", true)));
        Assert.Equal("true", host.Find(".fl-field").GetAttribute("aria-required"));
        Assert.Equal([true, false, false], host.FindAll("input").Select(i => i.HasAttribute("required")));
        Assert.NotNull(host.Find(".fl-field__required"));

        // Required by the field, but no choice can be made: neither the group nor any radio claims it.
        var disabled = _context.Render<FlField>(p => p.Add(f => f.Label, "Region").Add(f => f.Required, true)
            .AddChildContent<FlSegmented>(s => Bind(s, () => _model.Period, _ => { }).Add(x => x.Options, Periods).Add(x => x.Disabled, true)));
        Assert.False(disabled.Find(".fl-field").HasAttribute("aria-required"));
        Assert.All(disabled.FindAll("input"), i => Assert.False(i.HasAttribute("required")));
        Assert.Empty(disabled.FindAll(".fl-field__required"));
    }

    [Fact]
    public void AMissingExpressionIsTheFrameworkError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSegmented>(p => p.Add(s => s.Value, "day")
            .Add(s => s.Options, Periods).AddUnmatched("aria-label", "Period")));
        Assert.Contains("ValueExpression", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public void AHostFormReachesEveryRadio()
    {
        var cut = _context.Render<FlSegmented>(p => Bind(p, () => _model.Period, _ => { }).Add(s => s.Options, Periods)
            .AddUnmatched("aria-label", "Period").AddUnmatched("form", "elsewhere"));

        Assert.NotEmpty(cut.FindAll("input[type=radio]"));
        Assert.All(cut.FindAll("input[type=radio]"), radio => Assert.Equal("elsewhere", radio.GetAttribute("form")));
    }

    private static ComponentParameterCollectionBuilder<FlSegmented> Bind(ComponentParameterCollectionBuilder<FlSegmented> p,
        Expression<Func<string?>> expression, Action<string?> changed) =>
        p.Add(s => s.Value, expression.Compile()()).Add(s => s.ValueChanged, changed).Add(s => s.ValueExpression, expression);

    internal sealed class View
    {
        public string? Period { get; set; }
    }
}
