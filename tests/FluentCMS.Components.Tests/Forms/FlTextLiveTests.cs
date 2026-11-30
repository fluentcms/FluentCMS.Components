using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

// UpdateOnInput and AdvisoryMaxLength, which FlTextInput and FlTextArea share.
public sealed class FlTextLiveTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Draft _model = new() { Text = "news" };
    private readonly List<string?> _heard = [];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateOnInputSendsEachInputOnceAndLeavesNoChangeHandler(bool area)
    {
        var cut = _context.Render(Control(area, live: true));
        var control = cut.Find(Selector(area));
        Assert.True(control.HasAttribute("data-fl-live"));

        await control.InputAsync(new ChangeEventArgs { Value = "news-" });
        await cut.Find(Selector(area)).InputAsync(new ChangeEventArgs { Value = "news-2026" });
        Assert.Equal(["news-", "news-2026"], _heard);
        Assert.Equal("news-2026", _model.Text);

        // Leaving the field raises change; there is no handler for it, so the value is not sent again.
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => cut.Find(Selector(area)).ChangeAsync(new ChangeEventArgs { Value = "news-2026" }));
        await cut.Find(Selector(area)).InputAsync(new ChangeEventArgs { Value = "news-2026" });
        Assert.Equal(2, _heard.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheDefaultStillCommitsOnChangeOnly(bool area)
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Slug").Add(f => f.ChildContent, Control(area, live: false, max: 20)));
        var control = cut.Find(Selector(area));
        Assert.False(control.HasAttribute("data-fl-live"));

        await control.InputAsync(new ChangeEventArgs { Value = "news-2026" });
        Assert.Empty(_heard);
        Assert.Equal("9 / 20", cut.Find(".fl-field__meta").TextContent);
        await cut.Find(Selector(area)).ChangeAsync(new ChangeEventArgs { Value = "news-2026" });
        Assert.Equal(["news-2026"], _heard);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAdvisoryLimitCountsAndReportsTheExcessWithoutTruncating(bool area)
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Slug").Add(f => f.ChildContent, Control(area, live: true, advisory: 5)));
        var control = cut.Find(Selector(area));
        Assert.False(control.HasAttribute("maxlength"));
        Assert.Equal($"{control.Id}__meta", control.GetAttribute("aria-describedby"));
        Assert.Equal("4 / 5", cut.Find(".fl-field__meta").TextContent);

        await control.InputAsync(new ChangeEventArgs { Value = "abcdef" });
        Assert.Equal("abcdef", _model.Text);
        var meta = cut.Find(".fl-field__meta");
        Assert.Equal("fl-field__meta fl-field__meta--over", meta.ClassName);
        Assert.Equal("6 / 5 (1 over the limit)", meta.TextContent);
        Assert.Equal(" (1 over the limit)", meta.QuerySelector(".fl-visually-hidden")!.TextContent);
        Assert.Null(cut.Find(Selector(area)).GetAttribute("aria-invalid"));

        await cut.Find(Selector(area)).InputAsync(new ChangeEventArgs { Value = "abcde" });
        meta = cut.Find(".fl-field__meta");
        Assert.Equal("fl-field__meta", meta.ClassName);
        Assert.Equal("5 / 5", meta.TextContent);
        Assert.Null(meta.QuerySelector(".fl-visually-hidden"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithBothLimitsTheNativeOneHoldsAndTheCounterUsesTheAdvisoryOne(bool area)
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Slug").Add(f => f.ChildContent, Control(area, live: false, advisory: 5, max: 10)));
        Assert.Equal("10", cut.Find(Selector(area)).GetAttribute("maxlength"));
        Assert.Equal("4 / 5", cut.Find(".fl-field__meta").TextContent);
    }

    [Theory]
    [InlineData(false, 11, 10)]
    [InlineData(true, 11, 10)]
    [InlineData(false, -1, null)]
    [InlineData(true, -1, null)]
    public void AnAdvisoryLimitMustNotBeNegativeOrLargerThanTheNativeOne(bool area, int advisory, int? max)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render(Control(area, live: false, advisory: advisory, max: max)));
        Assert.Contains("AdvisoryMaxLength", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsideAnEditFormEachInputMarksTheFieldModified(bool area)
    {
        var edit = new EditContext(_model);
        var changed = new List<string>();
        edit.OnFieldChanged += (_, e) => changed.Add(e.FieldIdentifier.FieldName);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => Control(area, live: true))));

        await cut.Find(Selector(area)).InputAsync(new ChangeEventArgs { Value = "n" });
        await cut.Find(Selector(area)).InputAsync(new ChangeEventArgs { Value = "ne" });
        Assert.Equal([nameof(Draft.Text), nameof(Draft.Text)], changed);
        Assert.True(edit.IsModified());
        Assert.Equal("ne", _model.Text);
    }

    public void Dispose() => _context.Dispose();

    private static string Selector(bool area) => area ? "textarea" : "input";

    private RenderFragment Control(bool area, bool live, int? advisory = null, int? max = null) => builder =>
    {
        builder.OpenComponent(0, area ? typeof(FlTextArea) : typeof(FlTextInput));
        builder.AddComponentParameter(1, "Value", _model.Text);
        builder.AddComponentParameter(2, "ValueChanged", EventCallback.Factory.Create<string?>(this, value =>
        {
            _model.Text = value;
            _heard.Add(value);
        }));
        builder.AddComponentParameter(3, "ValueExpression", (Expression<Func<string?>>)(() => _model.Text));
        builder.AddComponentParameter(4, "UpdateOnInput", live);
        builder.AddComponentParameter(5, "AdvisoryMaxLength", advisory);
        builder.AddComponentParameter(6, "MaxLength", max);
        builder.AddAttribute(7, "aria-label", "Slug");
        builder.CloseComponent();
    };

    internal sealed class Draft
    {
        public string? Text { get; set; }
    }
}
