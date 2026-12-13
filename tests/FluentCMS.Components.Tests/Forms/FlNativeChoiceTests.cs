using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlNativeChoiceTests : IDisposable
{
    private static readonly FlRadioOption[] Choices =
    [
        new("invited", "Invited people only") { Description = "An administrator sends each invitation." },
        new("public", "Anyone") { Disabled = true },
        new("domain", "Verified domain") { Description = "Members verify their work address." },
    ];

    private readonly BunitContext _context = new();
    private readonly Settings _settings = new();

    [Fact]
    public async Task CheckboxSendsBooleanChangesAndMixedDoesNotChangeTheWireValue()
    {
        var cut = _context.Render<FlCheckbox>(p => p.Add(c => c.Value, _settings.Mail).Add(c => c.ValueExpression, () => _settings.Mail)
            .Add(c => c.ValueChanged, v => _settings.Mail = v).Add(c => c.Indeterminate, true)
            .Add(c => c.Label, "Weekly summary").Add(c => c.Description, "One email on Monday.").AddUnmatched("NAME", "weekly_mail"));

        var input = cut.Find("input[type=checkbox]");
        Assert.Equal("true", input.GetAttribute("value"));
        Assert.Equal("weekly_mail", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("data-fl-indeterminate"));
        Assert.False(input.HasAttribute("checked"));
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal(cut.Find(".fl-checkbox__description").Id, input.GetAttribute("aria-describedby"));
        await input.ChangeAsync(true);
        Assert.True(_settings.Mail);
        cut.Render(p => p.Add(c => c.Indeterminate, false));
        Assert.False(cut.Find("input").HasAttribute("data-fl-indeterminate"));
        Assert.True(cut.Find("input").HasAttribute("checked"));
    }

    [Fact]
    public async Task SwitchKeepsOneNameAndUsesTheNativeCheckboxState()
    {
        var cut = _context.Render<FlSwitch>(p => p.Add(s => s.Value, _settings.Schedule).Add(s => s.ValueExpression, () => _settings.Schedule)
            .Add(s => s.ValueChanged, v => _settings.Schedule = v).Add(s => s.Label, "Scheduled publishing").Add(s => s.LabelStart, true)
            .AddUnmatched("ID", "schedule"));

        Assert.Equal("switch", cut.Find("input").GetAttribute("role"));
        Assert.NotNull(cut.Find(".fl-switch--label-start"));
        Assert.Equal("schedule", cut.Find("input").Id);
        Assert.Equal("Scheduled publishing", cut.Find("label[for=schedule]").TextContent);
        await cut.Find("input").ChangeAsync(true);
        Assert.True(_settings.Schedule);
        Assert.True(cut.Find("input").HasAttribute("checked"));
        Assert.Equal("Scheduled publishing", cut.Find("label[for=schedule]").TextContent);
    }

    // Outside a field, a host that names the control's own description orders it; otherwise it follows the description (#371).
    [Theory]
    [InlineData(null, "notify__description")]
    [InlineData("err notify__description", "err notify__description")]
    [InlineData("err\tnotify__description notify__description", "err notify__description")]
    [InlineData("err", "notify__description err")]
    public void SwitchKeepsTheHostsOrderForItsOwnDescription(string? host, string expected)
    {
        var cut = _context.Render<FlSwitch>(p =>
        {
            p.Add(s => s.Value, _settings.Schedule).Add(s => s.ValueExpression, () => _settings.Schedule)
                .Add(s => s.Label, "Notify").Add(s => s.Description, "Send an email.").AddUnmatched("id", "notify");
            if (host is not null)
            {
                p.AddUnmatched("aria-describedby", host);
            }
        });

        Assert.Equal(expected, cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(null, "notify__description")]
    [InlineData("err notify__description", "err notify__description")]
    [InlineData("err\tnotify__description notify__description", "err notify__description")]
    [InlineData("err", "notify__description err")]
    public void CheckboxKeepsTheHostsOrderForItsOwnDescription(string? host, string expected)
    {
        var cut = _context.Render<FlCheckbox>(p =>
        {
            p.Add(c => c.Value, _settings.Mail).Add(c => c.ValueExpression, () => _settings.Mail)
                .Add(c => c.Label, "Notify").Add(c => c.Description, "Send an email.").AddUnmatched("id", "notify");
            if (host is not null)
            {
                p.AddUnmatched("aria-describedby", host);
            }
        });

        Assert.Equal(expected, cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void InAFieldTheSwitchKeepsItsDescriptionBeforeTheHosts()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Notify").Add(f => f.For, "notify").Add(f => f.Help, "Off by default.")
            .AddChildContent<FlSwitch>(s => s.Add(x => x.Value, _settings.Schedule).Add(x => x.ValueExpression, () => _settings.Schedule)
                .Add(x => x.Description, "Send an email.").AddUnmatched("aria-describedby", "err notify__description")));

        Assert.Equal("notify__help notify__description err", cut.Find("input").GetAttribute("aria-describedby"));
    }

    // A switch of a form of settings draws the required mark and a mark in its own label, as a field does (#256).
    [Fact]
    public void ARequiredSwitchWithAMarkDrawsBothAfterItsLabelAndIsNotRequiredToBeOn()
    {
        var cut = _context.Render<FlSwitch>(p => p.Add(s => s.Value, _settings.Schedule).Add(s => s.ValueExpression, () => _settings.Schedule)
            .Add(s => s.Label, "Online").Add(s => s.Required, true).Add(s => s.Mark, FlIcons.Globe).Add(s => s.MarkText, "(a value per locale)"));

        var label = cut.Find("label.fl-switch__label");
        Assert.Equal(["fl-switch__required", "fl-icon fl-icon--s fl-switch__mark", "fl-visually-hidden"], label.Children.Select(child => child.ClassName));
        Assert.Equal("true", label.Children[0].GetAttribute("aria-hidden"));
        Assert.Equal("true", label.Children[1].GetAttribute("aria-hidden"));
        Assert.Equal("Online * (a value per locale)", label.TextContent);
        var input = cut.Find("input[role=switch]");
        Assert.Equal("true", input.GetAttribute("aria-required"));
        // Off is a value of a switch, so the browser must not refuse a form with the switch off.
        Assert.False(input.HasAttribute("required"));
    }

    [Fact]
    public void ASwitchThatIsNotRequiredHasNoMarkAndNoAriaRequired()
    {
        var cut = _context.Render<FlSwitch>(p => p.Add(s => s.Value, _settings.Schedule).Add(s => s.ValueExpression, () => _settings.Schedule)
            .Add(s => s.Label, "Online"));

        Assert.Empty(cut.Find("label.fl-switch__label").Children);
        Assert.False(cut.Find("input").HasAttribute("aria-required"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AMarkOfASwitchNeedsItsText(string? text)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSwitch>(p => p.Add(s => s.Value, _settings.Schedule)
            .Add(s => s.ValueExpression, () => _settings.Schedule).Add(s => s.Label, "Online").Add(s => s.Mark, FlIcons.Globe).Add(s => s.MarkText, text)));
        Assert.Contains("MarkText", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiredAndAMarkNeedTheLabelOfTheSwitch()
    {
        var bare = Assert.Throws<InvalidOperationException>(() => _context.Render<FlSwitch>(p => p.Add(s => s.Value, _settings.Schedule)
            .Add(s => s.ValueExpression, () => _settings.Schedule).Add(s => s.Required, true).AddUnmatched("aria-label", "Online")));
        Assert.Contains("Label", bare.Message, StringComparison.Ordinal);

        var inField = Assert.Throws<InvalidOperationException>(() => _context.Render<FlField>(p => p.Add(f => f.Label, "Online")
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<FlSwitch>(0);
                builder.AddComponentParameter(1, nameof(FlSwitch.Value), _settings.Schedule);
                builder.AddComponentParameter(2, nameof(FlSwitch.ValueExpression), (Expression<Func<bool>>)(() => _settings.Schedule));
                builder.AddComponentParameter(3, nameof(FlSwitch.Mark), FlIcons.Globe);
                builder.AddComponentParameter(4, nameof(FlSwitch.MarkText), "(a value per locale)");
                builder.CloseComponent();
            }))));
        Assert.Contains("FlField", inField.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldSuppliesTheSingleCheckboxLabelAndKeepsOrderedDescriptions()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Weekly summary").Add(f => f.For, "weekly")
            .Add(f => f.Error, "Confirm your choice.").Add(f => f.Help, "One email on Monday.")
            .AddChildContent<FlCheckbox>(c => c.Add(x => x.Value, _settings.Mail).Add(x => x.ValueExpression, () => _settings.Mail)
                .Add(x => x.Label, "Do not repeat this label").Add(x => x.Description, "Preferences can change.")
                .AddUnmatched("aria-describedby", "policy\tpolicy")));

        Assert.Equal("weekly", cut.Find("input").Id);
        Assert.Equal("Weekly summary", Assert.Single(cut.FindAll("label")).TextContent);
        Assert.Equal("weekly__error weekly__help weekly__description policy", cut.Find("input").GetAttribute("aria-describedby"));
        cut.Render(p => p.Add(f => f.For, "weekly-next").Add(f => f.Error, null));
        Assert.Equal("weekly-next", cut.Find("input").Id);
        Assert.Equal("weekly-next__help weekly-next__description policy", cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void ARequiredFieldOfSeveralCheckboxesAndSwitchesDoesNotRequireEachOne()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Notifications").Add(f => f.Required, true)
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                Binary<FlCheckbox>(builder, 0, () => _settings.Mail, "Weekly summary");
                Binary<FlCheckbox>(builder, 10, () => _settings.Schedule, "Scheduled publishing");
                Binary<FlSwitch>(builder, 20, () => _settings.Digest, "Daily digest");
            })));

        Assert.NotNull(cut.Find("[role=group] .fl-field__required"));
        Assert.Equal(3, cut.FindAll("input[type=checkbox]").Count);
        Assert.Empty(cut.FindAll("input[required]"));

        var single = _context.Render<FlField>(p => p.Add(f => f.Label, "Accept the terms").Add(f => f.Required, true)
            .Add(f => f.ChildContent, (RenderFragment)(builder => Binary<FlCheckbox>(builder, 0, () => _settings.Mail, null))));
        Assert.True(single.Find("input[type=checkbox]").HasAttribute("required"));
    }

    [Fact]
    public void AHostFormReachesEveryRadio()
    {
        var cut = _context.Render<FlRadioGroup>(p => Bind(p).AddUnmatched("name", "signup_mode").AddUnmatched("aria-label", "Who can sign up")
            .AddUnmatched("form", "elsewhere"));

        Assert.NotEmpty(cut.FindAll("input[type=radio]"));
        Assert.All(cut.FindAll("input[type=radio]"), radio => Assert.Equal("elsewhere", radio.GetAttribute("form")));
    }

    [Fact]
    public async Task RadiosHaveOneNativeNameAndKeepIdsByValueWhenTheHostReorders()
    {
        _settings.Signup = "invited";
        var cut = _context.Render<FlRadioGroup>(p => Bind(p).AddUnmatched("ID", "signup").AddUnmatched("NAME", "signup_mode")
            .AddUnmatched("aria-label", "Who can sign up"));

        var radios = cut.FindAll("input[type=radio]");
        Assert.Equal(3, radios.Count);
        Assert.All(radios, input => Assert.Equal("signup_mode", input.GetAttribute("name")));
        Assert.Equal("invited", Assert.Single(cut.FindAll("input[checked]")).GetAttribute("value"));
        Assert.Equal("public", Assert.Single(cut.FindAll("input[disabled]")).GetAttribute("value"));
        var ids = radios.ToDictionary(input => input.GetAttribute("value")!, input => input.Id);
        Assert.Equal(3, ids.Values.Distinct().Count());
        Assert.Equal("Who can sign up", cut.Find("[role=radiogroup]").GetAttribute("aria-label"));

        await cut.Find("input[value=domain]").ChangeAsync("domain");
        Assert.Equal("domain", _settings.Signup);
        cut.Render(p => p.Add(g => g.Options, [Choices[2], Choices[1], Choices[0]]).Add(g => g.Disabled, true));
        Assert.Equal(ids["domain"], cut.Find("input[value=domain]").Id);
        Assert.Equal(ids["invited"], cut.Find("input[value=invited]").Id);
        Assert.All(cut.FindAll("input"), input => Assert.True(input.HasAttribute("disabled")));
        Assert.Equal("domain", Assert.Single(cut.FindAll("input[checked]")).GetAttribute("value"));
    }

    [Fact]
    public void RadioFieldHasOneGroupLabelDescriptionAndValidationOwner()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Who can sign up").Add(f => f.Required, true)
            .Add(f => f.Help, "This applies to new accounts.").Add(f => f.Error, "Choose who can sign up.")
            .AddUnmatched("aria-describedby", "policy\tpolicy").AddChildContent<FlRadioGroup>(g => Bind(g)
                .AddUnmatched("id", "signup").AddUnmatched("aria-describedby", "policy\textra-policy extra-policy")));

        var group = Assert.Single(cut.FindAll("[role=radiogroup]"));
        Assert.Equal("signup__label", group.GetAttribute("aria-labelledby"));
        Assert.Equal("signup__error signup__help policy extra-policy", group.GetAttribute("aria-describedby"));
        Assert.Equal("true", group.GetAttribute("aria-required"));
        Assert.Equal("true", group.GetAttribute("aria-invalid"));
        Assert.Empty(cut.FindAll("fieldset, legend, input[aria-invalid]"));
        Assert.Single(cut.FindAll("input[required]"));
        var invited = cut.Find("input[value=invited]");
        Assert.Equal(cut.Find(".fl-radio-group__description").Id, invited.GetAttribute("aria-describedby"));
        Assert.DoesNotContain("policy", cut.Find(".fl-radio-group").GetAttribute("aria-describedby") ?? "", StringComparison.Ordinal);
        Assert.Equal(3, cut.FindAll("label[for]").Count);
        cut.Render(p => p.Add(f => f.Error, null));
        Assert.Equal("signup__help policy extra-policy", cut.Find("[role=radiogroup]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void AChildHostCanUpdateTheGroupDescriptionWithoutRebindingTheField()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Who can sign up").Add(f => f.Help, "Choose one.")
            .AddUnmatched("aria-describedby", "policy").AddChildContent<NestedRadioHost>());
        Assert.Equal("signup__help policy first-policy", cut.Find("[role=radiogroup]").GetAttribute("aria-describedby"));

        cut.Find("button").Click();

        Assert.Equal("signup__help policy new-policy", cut.Find("[role=radiogroup]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void StandaloneRadioGroupRequiresANameWithoutResolvingHostIdRefs()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlRadioGroup>(p => Bind(p)
            .AddUnmatched("aria-label", " \t ").AddUnmatched("aria-labelledby", " ")));
        Assert.Contains("aria-labelledby", error.Message, StringComparison.Ordinal);

        var named = _context.Render<FlRadioGroup>(p => Bind(p).AddUnmatched("aria-labelledby", "caption-from-host"));
        Assert.Equal("caption-from-host", named.Find("[role=radiogroup]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void FieldAndNativeRequiredFollowTheGroupAndSuppressRequiredWhileDisabled()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Who can sign up")
            .AddChildContent<FlRadioGroup>(g => Bind(g).AddUnmatched("id", "signup").AddUnmatched("REQUIRED", true)));

        Assert.Equal("true", cut.Find("[role=radiogroup]").GetAttribute("aria-required"));
        Assert.Single(cut.FindAll("[role=radiogroup] .fl-field__required"));
        Assert.Equal("invited", Assert.Single(cut.FindAll("input[required]")).GetAttribute("value"));

        cut.Render(p => p.Add(f => f.Required, true).AddChildContent<FlRadioGroup>(g => Bind(g)
            .AddUnmatched("id", "signup").AddUnmatched("required", true).Add(g => g.Disabled, true)));

        Assert.Null(cut.Find("[role=radiogroup]").GetAttribute("aria-required"));
        Assert.Empty(cut.FindAll("input[required], .fl-field__required"));
        Assert.Equal(3, cut.FindAll("input[disabled]").Count);
    }

    [Fact]
    public void RadioRejectsDuplicateWireValues()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlRadioGroup>(p => Bind(p,
            [new("one", "First"), new("one", "Second")]).AddUnmatched("aria-label", "Options")));
        Assert.Contains("unique", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose() => _context.Dispose();

    private ComponentParameterCollectionBuilder<FlRadioGroup> Bind(ComponentParameterCollectionBuilder<FlRadioGroup> parameters, IReadOnlyList<FlRadioOption>? options = null)
    {
        Expression<Func<string?>> expression = () => _settings.Signup;
        return parameters.Add(c => c.Options, options ?? Choices).Add(c => c.Value, _settings.Signup)
            .Add(c => c.ValueExpression, expression).Add(c => c.ValueChanged, v => _settings.Signup = v);
    }

    private static void Binary<TControl>(RenderTreeBuilder builder, int sequence, Expression<Func<bool>> expression, string? label)
        where TControl : InputBase<bool>
    {
        builder.OpenComponent<TControl>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(InputBase<bool>.Value), expression.Compile()());
        builder.AddComponentParameter(sequence + 2, nameof(InputBase<bool>.ValueExpression), expression);
        builder.AddComponentParameter(sequence + 3, nameof(FlCheckbox.Label), label);
        builder.CloseComponent();
    }

    private sealed class Settings
    {
        public bool Mail { get; set; }
        public bool Schedule { get; set; }
        public bool Digest { get; set; }
        public string? Signup { get; set; }
    }

    private sealed class NestedRadioHost : ComponentBase
    {
        private string _description = "first-policy";
        private string? Signup { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlRadioGroup>(0);
            builder.AddComponentParameter(1, nameof(FlRadioGroup.Options), Choices);
            builder.AddComponentParameter(2, nameof(FlRadioGroup.Value), Signup);
            builder.AddComponentParameter(3, nameof(FlRadioGroup.ValueExpression), (Expression<Func<string?>>)(() => Signup));
            builder.AddComponentParameter(4, nameof(FlRadioGroup.AdditionalAttributes),
                new Dictionary<string, object> { ["id"] = "signup", ["aria-describedby"] = _description });
            builder.CloseComponent();
            builder.OpenElement(5, "button");
            builder.AddAttribute(6, "onclick", EventCallback.Factory.Create(this, () => _description = "new-policy\tnew-policy"));
            builder.AddContent(7, "Change description");
            builder.CloseElement();
        }
    }
}
