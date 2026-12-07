using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlFieldTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Project _model = new() { Name = "Quarterly report", Email = "ada@example" };

    [Fact]
    public void WiresTheLabelHelpAndCounterToTheControlInTheDesignOrder()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Project name").Add(f => f.Required, true)
            .Add(f => f.Help, "Shown in lists and in the address of the project.")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name).Add(t => t.MaxLength, 60)));

        string id = cut.Find("input").Id!;
        Assert.Matches("^fl-name_[0-9a-z]{7}$", id);
        cut.MarkupMatches($"""
            <div class="fl-field">
              <label class="fl-field__label" for="{id}">Project name <span class="fl-field__required" aria-hidden="true">*</span></label>
              <span class="fl-input"><input class="fl-input__control" type="text" id="{id}" name="_model.Name" value="Quarterly report"
                maxlength="60" required aria-describedby="{id}__help {id}__meta"></span>
              <p class="fl-field__help" id="{id}__help">Shown in lists and in the address of the project.</p>
              <span class="fl-field__meta" id="{id}__meta">16 / 60</span>
            </div>
            """);
        FieldAssert.Wired(cut.Find("div"));
    }

    [Fact]
    public void AnErrorOutsideAFormComesFirstAndKeepsHostReferencesOnce()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Email").Add(f => f.Help, "Used for sign-in.")
            .Add(f => f.Error, "Enter an address with a domain.")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Email).Add(t => t.Type, FlTextInputType.Email)
                .AddUnmatched("aria-describedby", "policy\tfl-email-help  policy")));

        var input = cut.Find("input");
        string id = input.Id!;
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal($"{id}__error {id}__help policy fl-email-help", input.GetAttribute("aria-describedby"));
        var error = cut.Find($"p.fl-field__error#{id}__error");
        Assert.Equal("Enter an address with a domain.", error.TextContent);
        Assert.NotNull(error.QuerySelector("svg.fl-icon.fl-icon--s[aria-hidden='true']:first-child"));
        Assert.Collection(cut.Find("div.fl-field").Children,
            label => Assert.Equal("LABEL", label.TagName),
            box => Assert.Equal("fl-input", box.ClassName),
            message => Assert.Equal("fl-field__error", message.ClassName),
            help => Assert.Equal("fl-field__help", help.ClassName));

        cut.Render(p => p.Add(f => f.Error, null).Add(f => f.Help, null));
        input = cut.Find("input");
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.Equal("policy fl-email-help", input.GetAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll(".fl-field__error, .fl-field__help"));
    }

    [Fact]
    public void EditContextMessagesShowAndClearAfterRerender()
    {
        var editContext = new EditContext(_model);
        var messages = new ValidationMessageStore(editContext);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, editContext)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder => Field(builder, "Email", "Used for sign-in.", () => _model.Email))));

        Assert.Empty(cut.FindAll(".fl-field__error"));
        string id = cut.Find("input").Id!;
        Assert.Equal($"{id}__help", cut.Find("input").GetAttribute("aria-describedby"));

        cut.InvokeAsync(() =>
        {
            messages.Add(editContext.Field(nameof(Project.Email)), "Enter a full email address.");
            editContext.NotifyValidationStateChanged();
        });
        Assert.Equal("Enter a full email address.", cut.Find($"#{id}__error").TextContent);
        Assert.Equal($"{id}__error {id}__help", cut.Find("input").GetAttribute("aria-describedby"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));

        cut.InvokeAsync(() =>
        {
            messages.Clear();
            editContext.NotifyValidationStateChanged();
        });
        Assert.Empty(cut.FindAll(".fl-field__error"));
        Assert.Equal($"{id}__help", cut.Find("input").GetAttribute("aria-describedby"));
        Assert.False(cut.Find("input").HasAttribute("aria-invalid"));
    }

    [Fact]
    public async Task UnchangedValidationDoesNotRenderTheFieldContentAgain()
    {
        var edit = new EditContext(_model);
        var messages = new ValidationMessageStore(edit);
        var trace = new List<string>();
        edit.OnValidationStateChanged += (_, _) => trace.Add("validation notification");
        var cut = _context.Render<CascadingValue<EditContext>>(p => p.Add(c => c.Value, edit)
            .AddChildContent<FlField>(field => field.Add(f => f.Label, "Quiet time")
                .Add(f => f.ChildContent, (RenderFragment)(builder =>
                {
                    trace.Add($"field content: {_model.QuietTime:HH:mm:ss}");
                    builder.OpenComponent<FlTimeInput<TimeOnly?>>(0);
                    builder.AddComponentParameter(1, nameof(FlTimeInput<TimeOnly?>.Value), _model.QuietTime);
                    builder.AddComponentParameter(2, nameof(FlTimeInput<TimeOnly?>.ValueExpression), (Expression<Func<TimeOnly?>>)(() => _model.QuietTime));
                    builder.CloseComponent();
                }))));
        Assert.Equal("09:15:30", cut.Find("input").GetAttribute("value"));
        trace.Clear();

        await cut.InvokeAsync(edit.NotifyValidationStateChanged);
        await cut.InvokeAsync(() =>
        {
            messages.Add(edit.Field(nameof(Project.Email)), "Enter an email.");
            edit.NotifyValidationStateChanged();
        });

        Assert.Equal(["validation notification", "validation notification"], trace);
        Assert.Empty(cut.FindAll(".fl-field__error"));
    }

    [Fact]
    public async Task AnUnchangedGroupMessageKeepsItsOwnerWhileIndividualInvalidStatesChange()
    {
        const string message = "Enter a whole number.";
        var edit = new EditContext(_model);
        var messages = new ValidationMessageStore(edit);
        int contentRenders = 0;
        var cut = _context.Render<CascadingValue<EditContext>>(p => p.Add(c => c.Value, edit)
            .AddChildContent<FlField>(field => field.Add(f => f.Label, "Size").Add(f => f.Help, "Width and height.")
                .Add(f => f.ChildContent, (RenderFragment)(builder =>
                {
                    contentRenders++;
                    Input(builder, 0, () => _model.Width, "Width");
                    Input(builder, 10, () => _model.Height, "Height");
                }))));
        string id = cut.Find("input[aria-label=Width]").Id!;

        await cut.InvokeAsync(() =>
        {
            messages.Add(edit.Field(nameof(Project.Width)), message);
            edit.NotifyValidationStateChanged();
        });
        Assert.Equal(message, cut.Find($"#{id}__error").TextContent);
        Assert.Equal("true", cut.Find("input[aria-label=Width]").GetAttribute("aria-invalid"));
        int rendersWithMessage = contentRenders;

        await cut.InvokeAsync(() =>
        {
            messages.Clear();
            messages.Add(edit.Field(nameof(Project.Height)), message);
            edit.NotifyValidationStateChanged();
        });
        Assert.Equal(rendersWithMessage, contentRenders);
        var group = cut.Find("[role=group]");
        Assert.Equal($"{id}__label", group.GetAttribute("aria-labelledby"));
        Assert.Equal($"{id}__error {id}__help", group.GetAttribute("aria-describedby"));
        Assert.Single(cut.FindAll(".fl-field__error"));
        Assert.False(cut.Find("input[aria-label=Width]").HasAttribute("aria-invalid"));
        Assert.Equal("true", cut.Find("input[aria-label=Height]").GetAttribute("aria-invalid"));
        Assert.All(cut.FindAll("input"), input => Assert.False(input.HasAttribute("aria-describedby")));

        await cut.InvokeAsync(() =>
        {
            messages.Clear();
            messages.Add(edit.Field(nameof(Project.Height)), "Enter a positive height.");
            edit.NotifyValidationStateChanged();
        });
        Assert.Equal("Enter a positive height.", cut.Find($"#{id}__error").TextContent);

        await cut.InvokeAsync(() =>
        {
            messages.Clear();
            edit.NotifyValidationStateChanged();
        });
        Assert.Empty(cut.FindAll(".fl-field__error"));
        Assert.Equal($"{id}__help", cut.Find("[role=group]").GetAttribute("aria-describedby"));
        Assert.False(cut.Find("input[aria-label=Height]").HasAttribute("aria-invalid"));
    }

    [Fact]
    public async Task ReplacingTheEditContextKeepsOnlyTheCurrentValidationSubscription()
    {
        var original = new EditContext(_model);
        var next = new EditContext(_model);
        var originalMessages = new ValidationMessageStore(original);
        var nextMessages = new ValidationMessageStore(next);
        originalMessages.Add(original.Field(nameof(Project.Email)), "Previous context error.");
        EditContext active = original;
        void Configure(ComponentParameterCollectionBuilder<CascadingValue<EditContext>> p) => p.Add(c => c.Value, active)
            .AddChildContent<FlField>(field => field.Add(f => f.Label, "Email").Add(f => f.Help, "Used for sign-in.")
                .Add(f => f.ChildContent, (RenderFragment)(builder =>
                {
                    // InputBase requires a new input instance when its EditContext changes.
                    builder.OpenComponent<CascadingValue<EditContext>>(0);
                    builder.SetKey(active);
                    builder.AddComponentParameter(1, nameof(CascadingValue<EditContext>.Value), active);
                    builder.AddComponentParameter(2, nameof(CascadingValue<EditContext>.IsFixed), true);
                    builder.AddComponentParameter(3, nameof(CascadingValue<EditContext>.ChildContent), (RenderFragment)(child => Input(child, 0, () => _model.Email, null)));
                    builder.CloseComponent();
                })));
        var cut = _context.Render<CascadingValue<EditContext>>(Configure);
        var field = cut.FindComponent<FlField>().Instance;
        Assert.Equal("Previous context error.", cut.Find(".fl-field__error").TextContent);

        active = next;
        cut.Render(Configure);
        Assert.Same(field, cut.FindComponent<FlField>().Instance);
        Assert.Empty(cut.FindAll(".fl-field__error"));
        nextMessages.Add(next.Field(nameof(Project.Email)), "Current context error.");

        await cut.InvokeAsync(original.NotifyValidationStateChanged);
        Assert.Empty(cut.FindAll(".fl-field__error"));

        await cut.InvokeAsync(next.NotifyValidationStateChanged);
        string id = cut.Find("input").Id!;
        Assert.Equal("Current context error.", cut.Find($"#{id}__error").TextContent);
        Assert.Equal($"{id}__error {id}__help", cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task TheCounterFollowsTypingAndMarksALongValue()
    {
        _model.Name = "A summary that runs past the limit of forty characters";
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Summary")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name).Add(t => t.MaxLength, 40)));

        var meta = () => cut.Find(".fl-field__meta");
        Assert.Equal($"{cut.Find("input").Id}__meta", meta().Id);
        Assert.Equal("fl-field__meta fl-field__meta--over", meta().ClassName);
        Assert.Equal("54 / 40 (14 over the limit)", meta().TextContent);

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "Short" });
        Assert.Equal("5 / 40", meta().TextContent);
        Assert.Equal("fl-field__meta", meta().ClassName);
    }

    [Fact]
    public async Task AnEditInAnUncountedInputRendersTheFieldOnce()
    {
        var cut = _context.Render<BoundHost>();
        int before = cut.Instance.ContentRenders;

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "A longer company name" });

        Assert.Equal("A longer company name", cut.Instance.Company);
        Assert.Equal(before + 1, cut.Instance.ContentRenders);
    }

    [Fact]
    public void AFieldRenderSetsTheParametersOfItsContentOnce()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Name")
            .AddChildContent<ParameterProbe>(probe => probe.Add(x => x.Token, new object())));
        var probe = cut.FindComponent<ParameterProbe>().Instance;
        Assert.NotNull(probe.Field);
        probe.Sets = 0;

        cut.Render(p => p.Add(f => f.Error, "Enter a name.").AddChildContent<ParameterProbe>(x => x.Add(y => y.Token, new object())));

        Assert.Equal(1, probe.Sets);
    }

    [Fact]
    public void InputsInsideAComponentWithoutParametersFollowTheField()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Company").AddChildContent<WrappedInput>());
        var input = cut.Find("input");
        Assert.False(input.HasAttribute("required"));
        Assert.False(input.HasAttribute("aria-invalid"));

        cut.Render(p => p.Add(f => f.Required, true).Add(f => f.Error, "Enter a company.").AddChildContent<WrappedInput>());
        input = cut.Find("input");
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal($"{input.Id}__error", input.GetAttribute("aria-describedby"));

        cut.Render(p => p.Add(f => f.Required, false).Add(f => f.Error, null).AddChildContent<WrappedInput>());
        input = cut.Find("input");
        Assert.False(input.HasAttribute("required"));
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.False(input.HasAttribute("aria-describedby"));

        var group = _context.Render<FlField>(p => p.Add(f => f.Label, "Notifications").Add(f => f.Required, true)
            .Add(f => f.Help, "Pick any.").AddChildContent<WrappedChoices>());
        Assert.NotNull(group.Find("[role=group]"));
        Assert.Equal(2, group.FindAll("input[type=checkbox]").Count);
        Assert.Empty(group.FindAll("input[required], input[aria-describedby]"));
    }

    [Fact]
    public void AHintFillsTheMetaSlotWhenThereIsNoCounter()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Company").Add(f => f.Hint, "Optional")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Company)));

        string id = cut.Find("input").Id!;
        Assert.Equal("Optional", cut.Find($"span.fl-field__meta#{id}__meta").TextContent);
        Assert.Equal($"{id}__meta", cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void AnIdFromTheHostOrForWinsOverTheGeneratedOne()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Name").Add(f => f.Help, "Help")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name).AddUnmatched("id", "project-name")));
        Assert.Equal("project-name", cut.Find("label").GetAttribute("for"));
        Assert.Equal("project-name__help", cut.Find("input#project-name").GetAttribute("aria-describedby"));

        var byFor = _context.Render<FlField>(p => p.Add(f => f.Label, "Name").Add(f => f.For, "chosen")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name)));
        Assert.Equal("chosen", byFor.Find("label").GetAttribute("for"));
        Assert.NotNull(byFor.Find("input#chosen"));

        var both = _context.Render<FlField>(p => p.Add(f => f.Label, "Name").Add(f => f.For, "chosen")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name).AddUnmatched("id", "other")));
        Assert.Equal("other", both.Find("label").GetAttribute("for"));
        Assert.NotNull(both.Find("input#other"));
    }

    [Fact]
    public void AFieldAroundSeveralControlsIsANamedGroupWithoutAFieldset()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Size").Add(f => f.Help, "Width and height of the preview.")
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                Input(builder, 0, () => _model.Width, "Width");
                Input(builder, 10, () => _model.Height, "Height");
            })));

        var field = cut.Find("div.fl-field[role='group']");
        string width = cut.FindAll("input")[0].Id!;
        Assert.Equal($"{width}__label", field.GetAttribute("aria-labelledby"));
        Assert.Equal($"{width}__help", field.GetAttribute("aria-describedby"));
        var label = cut.Find($"div.fl-field__label#{width}__label");
        Assert.Equal("Size", label.TextContent);
        Assert.Empty(cut.FindAll("label, fieldset, legend"));
        Assert.All(cut.FindAll("input"), input => Assert.False(input.HasAttribute("aria-describedby")));
        Assert.Equal(["Width", "Height"], cut.FindAll("input").Select(input => input.GetAttribute("aria-label")));
    }

    [Fact]
    public void GroupFramesControlsOfTheHostsOwnAndNamesItsPartsAfterFor()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Days").Add(f => f.Group, true).Add(f => f.For, "days")
            .Add(f => f.Required, true).Add(f => f.Help, "When the report is sent.").Add(f => f.Error, "Choose a day.")
            .AddUnmatched("id", "days").AddUnmatched("tabindex", "-1")
            .AddChildContent("<input type=\"checkbox\" name=\"day\" value=\"mon\" aria-label=\"Monday\">"));

        var field = cut.Find("div#days.fl-field[role=group][tabindex='-1']");
        Assert.Equal("days__label", field.GetAttribute("aria-labelledby"));
        Assert.Equal("days__error days__help", field.GetAttribute("aria-describedby"));
        Assert.Equal("Days *", cut.Find("div.fl-field__label#days__label").TextContent);
        Assert.NotNull(cut.Find("p.fl-field__error#days__error"));
        Assert.Empty(cut.FindAll("label, fieldset"));
    }

    [Fact]
    public void GroupMakesAGroupOfOneLibraryControl()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Size").Add(f => f.Group, true).Add(f => f.Help, "Width of the preview.")
            .Add(f => f.ChildContent, (RenderFragment)(builder => Input(builder, 0, () => _model.Width, "Width"))));

        string width = cut.Find("input").Id!;
        var field = cut.Find("div.fl-field[role=group]");
        Assert.Equal($"{width}__label", field.GetAttribute("aria-labelledby"));
        Assert.Equal($"{width}__help", field.GetAttribute("aria-describedby"));
        Assert.False(cut.Find("input").HasAttribute("aria-describedby"));
    }

    [Fact]
    public void HorizontalAndHostAttributesGoOnTheField()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Workspace name").Add(f => f.Horizontal, true)
            .AddUnmatched("class", "host").AddUnmatched("data-section", "general")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name)));
        var field = cut.Find("div[data-section='general']");
        Assert.Equal("fl-field fl-field--horizontal host", field.ClassName);
    }

    [Fact]
    public void AMarkIsAnIconAfterTheLabelAndItsAsteriskWithAHiddenText()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Title").Add(f => f.Required, true)
            .Add(f => f.Mark, FlIcons.Globe).Add(f => f.MarkText, "(a value per locale)")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name)));

        var label = cut.Find("label.fl-field__label");
        Assert.Equal(["fl-field__required", "fl-icon fl-icon--s fl-field__mark", "fl-visually-hidden"], label.Children.Select(child => child.ClassName));
        Assert.Equal("true", label.Children[1].GetAttribute("aria-hidden"));
        // The hidden text starts with a space, so the name reads "Title (a value per locale)" in every browser.
        Assert.Equal(" (a value per locale)", label.Children[2].TextContent);
        Assert.Equal("Title * (a value per locale)", label.TextContent);
    }

    [Fact]
    public void AGroupCarriesTheMarkInItsLabelToo()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Size").Add(f => f.Mark, FlIcons.Globe).Add(f => f.MarkText, "(a value per locale)")
            .Add(f => f.ChildContent, (RenderFragment)(builder =>
            {
                Input(builder, 0, () => _model.Width, "Width");
                Input(builder, 10, () => _model.Height, "Height");
            })));

        var label = cut.Find("div.fl-field__label");
        Assert.NotNull(label.QuerySelector(":scope > svg.fl-field__mark[aria-hidden='true'] + .fl-visually-hidden"));
        Assert.Equal("Size (a value per locale)", label.TextContent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AMarkNeedsItsText(string? text)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlField>(p => p.Add(f => f.Label, "Title")
            .Add(f => f.Mark, FlIcons.Globe).Add(f => f.MarkText, text)
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name))));
        Assert.Contains("MarkText", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionsComeAfterTheHelpAndBeforeTheCounterAndDescribeNothing()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Details").Add(f => f.Help, "A JSON object.").Add(f => f.Error, "The JSON does not parse.")
            .Add(f => f.Actions, "<button type=\"button\">Format</button>")
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name).Add(t => t.MaxLength, 60)));

        var field = cut.Find("div.fl-field");
        Assert.Equal(["fl-field__label", "fl-input", "fl-field__error", "fl-field__help", "fl-field__actions", "fl-field__meta"],
            field.Children.Select(child => child.ClassName));
        Assert.Equal("Format", cut.Find("div.fl-field__actions > button").TextContent);
        string id = cut.Find("input").Id!;
        Assert.Equal($"{id}__error {id}__help {id}__meta", cut.Find("input").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ALabelIsRequired(string label)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlField>(p => p.Add(f => f.Label, label)
            .AddChildContent<FlTextInput>(i => Bind(i, () => _model.Name))));
        Assert.Contains("Label", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    private static ComponentParameterCollectionBuilder<FlTextInput> Bind(ComponentParameterCollectionBuilder<FlTextInput> p,
        Expression<Func<string?>> expression)
    {
        var getter = expression.Compile();
        return p.Add(i => i.Value, getter()).Add(i => i.ValueChanged, _ => { }).Add(i => i.ValueExpression, expression);
    }

    private static void Field(RenderTreeBuilder builder, string label, string help, Expression<Func<string?>> expression)
    {
        builder.OpenComponent<FlField>(0);
        builder.AddComponentParameter(1, nameof(FlField.Label), label);
        builder.AddComponentParameter(2, nameof(FlField.Help), help);
        builder.AddComponentParameter(3, nameof(FlField.ChildContent), (RenderFragment)(inner => Input(inner, 0, expression, null)));
        builder.CloseComponent();
    }

    private static void Input(RenderTreeBuilder builder, int sequence, Expression<Func<string?>> expression, string? ariaLabel)
    {
        builder.OpenComponent<FlTextInput>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(FlTextInput.Value), expression.Compile()());
        builder.AddComponentParameter(sequence + 2, nameof(FlTextInput.ValueChanged), EventCallback.Factory.Create<string?>(new object(), _ => { }));
        builder.AddComponentParameter(sequence + 3, nameof(FlTextInput.ValueExpression), expression);
        if (ariaLabel is not null)
        {
            builder.AddAttribute(sequence + 4, "aria-label", ariaLabel);
        }
        builder.CloseComponent();
    }

    private sealed class BoundHost : ComponentBase
    {
        public string? Company { get; private set; } = "Northwind";
        public int ContentRenders { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlField>(0);
            builder.AddComponentParameter(1, nameof(FlField.Label), "Company");
            builder.AddComponentParameter(2, nameof(FlField.ChildContent), (RenderFragment)(inner =>
            {
                ContentRenders++;
                inner.OpenComponent<FlTextInput>(0);
                inner.AddComponentParameter(1, nameof(FlTextInput.Value), Company);
                inner.AddComponentParameter(2, nameof(FlTextInput.ValueChanged), EventCallback.Factory.Create<string?>(this, v => Company = v));
                inner.AddComponentParameter(3, nameof(FlTextInput.ValueExpression), (Expression<Func<string?>>)(() => Company));
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class ParameterProbe : IComponent
    {
        [Parameter] public object? Token { get; set; }
        [CascadingParameter] internal FlFieldContext? Field { get; set; }

        public int Sets { get; set; }

        public void Attach(RenderHandle renderHandle)
        {
        }

        public Task SetParametersAsync(ParameterView parameters)
        {
            Sets++;
            parameters.SetParameterProperties(this);
            return Task.CompletedTask;
        }
    }

    private sealed class WrappedInput : ComponentBase
    {
        private string? Company { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => Input(builder, 0, () => Company, null);
    }

    private sealed class WrappedChoices : ComponentBase
    {
        private bool Mail { get; set; }
        private bool Digest { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlCheckbox>(0);
            builder.AddComponentParameter(1, nameof(FlCheckbox.Value), Mail);
            builder.AddComponentParameter(2, nameof(FlCheckbox.ValueExpression), (Expression<Func<bool>>)(() => Mail));
            builder.AddComponentParameter(3, nameof(FlCheckbox.Label), "Weekly summary");
            builder.CloseComponent();
            builder.OpenComponent<FlCheckbox>(4);
            builder.AddComponentParameter(5, nameof(FlCheckbox.Value), Digest);
            builder.AddComponentParameter(6, nameof(FlCheckbox.ValueExpression), (Expression<Func<bool>>)(() => Digest));
            builder.AddComponentParameter(7, nameof(FlCheckbox.Label), "Daily digest");
            builder.CloseComponent();
        }
    }

    internal sealed class Project
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Company { get; set; }
        public string? Width { get; set; }
        public string? Height { get; set; }
        public TimeOnly? QuietTime { get; set; } = new TimeOnly(9, 15, 30);
    }
}
