using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlTextAreaTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Note _model = new() { Body = "Figures and notes for the first quarter, with the plan for the next one." };

    [Fact]
    public async Task BindsMultipleLinesWithoutAnEditFormAndPostsUnderTheExpressionName()
    {
        string? received = null;
        var cut = _context.Render<FlTextArea>(p => Bind(p, () => _model.Body, value => received = _model.Body = value)
            .AddUnmatched("aria-label", "Description"));

        var area = cut.Find("textarea");
        Assert.Equal("fl-textarea", area.ClassName);
        Assert.Equal("3", area.GetAttribute("rows"));
        Assert.Equal("_model.Body", area.GetAttribute("name"));
        Assert.Equal("Description", area.GetAttribute("aria-label"));
        await area.ChangeAsync(new ChangeEventArgs { Value = "First line\nSecond line\n\nFourth line" });
        Assert.Equal("First line\nSecond line\n\nFourth line", received);
    }

    [Fact]
    public void ModifiersRowsAndStatesComeFromParameters()
    {
        var host = new Dictionary<string, object> { ["CLASS"] = "host", ["aria-label"] = "Headers", ["ROWS"] = "9", ["readonly"] = true, ["spellcheck"] = "false" };
        var cut = _context.Render<FlTextArea>(p => Bind(p, () => _model.Body, _ => { }).Add(t => t.Size, FlSize.Small).Add(t => t.Mono, true)
            .Add(t => t.AutoGrow, true).Add(t => t.Rows, 4).Add(t => t.AdditionalAttributes, host));

        var area = cut.Find("textarea");
        Assert.Equal("fl-textarea fl-textarea--s fl-textarea--mono fl-textarea--auto host", area.ClassName);
        Assert.Equal("4", area.GetAttribute("rows"));
        Assert.False(area.HasAttribute("readonly"));
        Assert.Equal("false", area.GetAttribute("spellcheck"));
        Assert.Equal("host", host["CLASS"]);

        cut.Render(p => p.Add(t => t.Size, FlSize.Large).Add(t => t.Mono, false).Add(t => t.AutoGrow, false).Add(t => t.ReadOnly, true));
        area = cut.Find("textarea");
        Assert.Equal("fl-textarea fl-textarea--l host", area.ClassName);
        Assert.True(area.HasAttribute("readonly"));
        Assert.False(area.HasAttribute("disabled"));

        cut.Render(p => p.Add(t => t.ReadOnly, false).Add(t => t.Disabled, true));
        Assert.True(cut.Find("textarea").HasAttribute("disabled"));
        Assert.False(cut.Find("textarea").HasAttribute("readonly"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RowsMustBePositive(int rows)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlTextArea>(p => Bind(p, () => _model.Body, _ => { })
            .Add(t => t.Rows, rows).AddUnmatched("aria-label", "Note")));
        Assert.Contains("Rows", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldNamesItAndCountsItsCharactersWhileTyping()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Description").Add(f => f.Help, "Shown under the name in lists.")
            .AddChildContent<FlTextArea>(t => Bind(t, () => _model.Body, _ => { }).Add(x => x.MaxLength, 500).Add(x => x.Rows, 4)));

        var area = cut.Find("textarea");
        string id = area.Id!;
        Assert.Matches("^fl-body_[0-9a-z]{7}$", id);
        Assert.Equal(id, cut.Find("label").GetAttribute("for"));
        Assert.Equal("500", area.GetAttribute("maxlength"));
        Assert.Equal($"{id}__help {id}__meta", area.GetAttribute("aria-describedby"));
        Assert.Equal("72 / 500", cut.Find(".fl-field__meta").TextContent);
        FieldAssert.Wired(cut.Find("div"));

        await area.InputAsync(new ChangeEventArgs { Value = "Two\nlines" });
        Assert.Equal("9 / 500", cut.Find(".fl-field__meta").TextContent);
    }

    [Fact]
    public void EditContextMessagesMarkItInvalidAndComeFirst()
    {
        var edit = new EditContext(_model);
        var messages = new ValidationMessageStore(edit);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit).Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
        {
            builder.OpenComponent<FlField>(0);
            builder.AddComponentParameter(1, nameof(FlField.Label), "Reason");
            builder.AddComponentParameter(2, nameof(FlField.Help), "Why the change is needed.");
            builder.AddComponentParameter(3, nameof(FlField.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<FlTextArea>(0);
                inner.AddComponentParameter(1, nameof(FlTextArea.Value), _model.Body);
                inner.AddComponentParameter(2, nameof(FlTextArea.ValueExpression), (Expression<Func<string?>>)(() => _model.Body));
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        })));

        cut.InvokeAsync(() =>
        {
            messages.Add(edit.Field(nameof(Note.Body)), "Shorten the reason to 80 characters.");
            edit.NotifyValidationStateChanged();
        });
        var area = cut.Find("textarea");
        Assert.Equal("true", area.GetAttribute("aria-invalid"));
        Assert.Equal($"{area.Id}__error {area.Id}__help", area.GetAttribute("aria-describedby"));
        Assert.Equal("Shorten the reason to 80 characters.", cut.Find(".fl-field__error").TextContent);
    }

    [Fact]
    public void AHostNameInAnyCaseWinsAndTheComponentOwnsItsStateAttributes()
    {
        var host = new Dictionary<string, object>
        {
            ["NAME"] = "reason", ["aria-label"] = "Reason", ["disabled"] = true, ["maxLength"] = "3", ["aria-invalid"] = "false", ["id"] = "reason-box",
        };
        var cut = _context.Render<FlTextArea>(p => Bind(p, () => _model.Body, _ => { }).Add(t => t.AdditionalAttributes, host));
        var area = cut.Find("textarea");
        Assert.Equal("reason", area.GetAttribute("name"));
        Assert.Single(area.Attributes, attribute => attribute.Name == "name");
        Assert.Equal("reason-box", area.Id);
        foreach (string name in new[] { "disabled", "maxlength", "aria-invalid" })
        {
            Assert.False(area.HasAttribute(name), name);
        }
        Assert.Equal(["NAME", "aria-label", "disabled", "maxLength", "aria-invalid", "id"], host.Keys);
    }

    [Fact]
    public void AMissingExpressionIsTheFrameworkError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlTextArea>(p => p.Add(t => t.Value, "x")));
        Assert.Contains("ValueExpression", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    private static ComponentParameterCollectionBuilder<FlTextArea> Bind(ComponentParameterCollectionBuilder<FlTextArea> p,
        Expression<Func<string?>> expression, Action<string?> changed) =>
        p.Add(t => t.Value, expression.Compile()()).Add(t => t.ValueChanged, changed).Add(t => t.ValueExpression, expression);

    internal sealed class Note
    {
        public string? Body { get; set; }
    }
}
