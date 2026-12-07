using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlTemporalInputTests : IDisposable
{
    private readonly BunitContext _context = new();
    private DateOnly _date = new(2026, 11, 24);
    private DateTime? _local = new DateTime(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
    private TimeOnly? _time = new TimeOnly(9, 30, 15, 250);

    [Fact]
    public async Task DateOnlyUsesAnInvariantDateAndBindsWithoutEditForm()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            var cut = _context.Render<FlDateInput<DateOnly>>(p => p.Add(c => c.Value, _date).Add(c => c.ValueExpression, () => _date)
                .Add(c => c.ValueChanged, v => _date = v).Add(c => c.Min, new DateTime(2026, 11, 20, 18, 0, 0)).Add(c => c.Max, new DateTime(2026, 12, 10))
                .Add(c => c.Size, FlSize.Small).AddUnmatched("aria-label", "Start date"));
            var input = cut.Find("input");
            Assert.Equal("date", input.GetAttribute("type"));
            Assert.Equal("2026-11-24", input.GetAttribute("value"));
            Assert.Equal("2026-11-20", input.GetAttribute("min"));
            Assert.Equal("2026-12-10", input.GetAttribute("max"));
            Assert.Equal("Start date", input.GetAttribute("aria-label"));
            Assert.Equal("_date", input.GetAttribute("name"));
            Assert.Contains("fl-input--s", cut.Find("span").ClassList);
            await input.ChangeAsync("2026-12-02");
            Assert.Equal(new DateOnly(2026, 12, 2), _date);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public async Task LocalDateTimeKeepsWallClockAndSupportsNullableEmpty()
    {
        var cut = _context.Render<FlDateInput<DateTime?>>(p => p.Add(c => c.Value, _local).Add(c => c.ValueExpression, () => _local)
            .Add(c => c.ValueChanged, v => _local = v).Add(c => c.WithTime, true).Add(c => c.Min, new DateTime(2026, 11, 20, 8, 0, 0)));
        var input = cut.Find("input");
        Assert.Equal("datetime-local", input.GetAttribute("type"));
        Assert.Equal("2026-11-20T08:00", input.GetAttribute("min"));
        Assert.False(input.HasAttribute("max"));
        Assert.Equal("2026-11-24T10:00", input.GetAttribute("value"));
        await input.ChangeAsync("2026-12-02T18:35:12.250");
        Assert.Equal(new DateTime(2026, 12, 2, 18, 35, 12, 250), _local);
        Assert.Equal(DateTimeKind.Unspecified, _local!.Value.Kind);
        await input.ChangeAsync("");
        Assert.Null(_local);
    }

    [Fact]
    public async Task TimeOnlyKeepsSecondsAndBindsAnEmptyChoiceToNull()
    {
        var cut = _context.Render<FlTimeInput<TimeOnly?>>(p => p.Add(c => c.Value, _time).Add(c => c.ValueExpression, () => _time)
            .Add(c => c.ValueChanged, v => _time = v).Add(c => c.Step, 1).Add(c => c.Min, new TimeOnly(7, 0)).Add(c => c.Max, new TimeOnly(22, 0, 30)));
        var input = cut.Find("input");
        Assert.Equal("time", input.GetAttribute("type"));
        Assert.Equal("09:30:15.25", input.GetAttribute("value"));
        Assert.Equal("1", input.GetAttribute("step"));
        Assert.Equal("07:00", input.GetAttribute("min"));
        Assert.Equal("22:00:30", input.GetAttribute("max"));
        await input.ChangeAsync("20:45:08");
        Assert.Equal(new TimeOnly(20, 45, 8), _time);
        await input.ChangeAsync("");
        Assert.Null(_time);
    }

    [Fact]
    public void UnsupportedTypesOrInvalidStepAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlDateInput<DateOnly>>(p =>
            p.Add(c => c.ValueExpression, () => _date).Add(c => c.WithTime, true)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlDateInput<DateTime?>>(p =>
            p.Add(c => c.ValueExpression, () => _local)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTimeInput<DateOnly>>(p =>
            p.Add(c => c.ValueExpression, () => _date)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTimeInput<TimeOnly?>>(p =>
            p.Add(c => c.ValueExpression, () => _time).Add(c => c.Step, 0)));
    }

    [Fact]
    public void OwnsNativeConstraintsAndMaintainsTheControlsActualFieldId()
    {
        var attributes = new Dictionary<string, object> { ["NAME"] = "local_time", ["ID"] = "schedule-time", ["type"] = "text", ["class"] = "host" };
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Start time").Add(f => f.For, "field-time")
            .Add(f => f.Error, "Choose a time during support hours.").Add(f => f.Help, "Local workspace time.").Add(f => f.Required, true)
            .AddChildContent<FlTimeInput<TimeOnly?>>(c => c.Add(t => t.Value, _time).Add(t => t.ValueExpression, () => _time)
                .Add(t => t.ReadOnly, true).Add(t => t.AdditionalAttributes, attributes)));
        var input = cut.Find("input");
        Assert.Equal("schedule-time", input.Id);
        Assert.Equal("schedule-time", cut.Find("label").GetAttribute("for"));
        Assert.Equal("local_time", input.GetAttribute("name"));
        Assert.Equal("time", input.GetAttribute("type"));
        Assert.True(input.HasAttribute("readonly"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("schedule-time__error schedule-time__help", input.GetAttribute("aria-describedby"));
        Assert.Contains("host", cut.Find(".fl-time-input").ClassList);
    }

    [Fact]
    public async Task AnOffsetIsNotLocalInputAndTheFrameworkOwnsTheParseError()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new DateTexts());
        var edit = new EditContext(this);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, edit)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<FlDateInput<DateTime?>>(0);
                builder.AddComponentParameter(1, nameof(FlDateInput<DateTime?>.WithTime), true);
                builder.AddComponentParameter(2, nameof(FlDateInput<DateTime?>.Value), _local);
                builder.AddComponentParameter(3, nameof(FlDateInput<DateTime?>.ValueExpression), (Expression<Func<DateTime?>>)(() => _local));
                builder.AddComponentParameter(4, nameof(FlDateInput<DateTime?>.ValueChanged), EventCallback.Factory.Create<DateTime?>(this, v => _local = v));
                builder.AddComponentParameter(5, nameof(FlDateInput<DateTime?>.DisplayName), "Reminder");
                builder.CloseComponent();
            })));
        DateTime? initial = _local;
        await cut.Find("input").ChangeAsync("2026-12-02T18:35+01:00");
        Assert.Equal(initial, _local);
        var field = FieldIdentifier.Create(() => _local);
        Assert.Equal("Hora local: Reminder", Assert.Single(edit.GetValidationMessages(field)));
        await cut.Find("input").ChangeAsync("2026-12-02T18:35");
        Assert.Empty(edit.GetValidationMessages(field));
        Assert.Equal(new DateTime(2026, 12, 2, 18, 35, 0), _local);
    }

    public void Dispose() => _context.Dispose();

    private sealed class DateTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.DateInputInvalidDateTime ? "Hora local: {0}" : null;
    }
}
