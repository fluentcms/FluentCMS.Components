using System.Globalization;
using Gallery.Client.Recipes;

namespace FluentCMS.Components.Tests.Recipes;

// The editing-culture recipe of the gallery (Gallery.Client/Recipes/EditingFormats.cs), compiled into this project.
public sealed class EditingFormatsTests
{
    private static EditingFormats Formats(string name) => new(CultureInfo.GetCultureInfo(name));

    [Theory]
    [InlineData("fr-FR", "31/12/2026", "14:05", "1234,5")]
    [InlineData("en-US", "12/31/2026", "2:05 PM", "1234.5")]
    [InlineData("de-DE", "31.12.2026", "14:05", "1234,5")]
    public void EachCultureReadsItsOwnTextsAndWritesTheInvariantValue(string culture, string date, string time, string number)
    {
        EditingFormats formats = Formats(culture);
        Assert.True(formats.TryParseDate(date, out DateOnly parsedDate));
        Assert.True(formats.TryParseTime(time, out TimeOnly parsedTime));
        Assert.True(formats.TryParseNumber(number, out decimal parsedNumber));
        Assert.Equal("2026-12-31", EditingFormats.Invariant(parsedDate));
        Assert.Equal("14:05", EditingFormats.Invariant(parsedTime));
        Assert.Equal("1234.5", EditingFormats.Invariant(parsedNumber));
        Assert.Equal(date, formats.DateExample);
        Assert.Equal(time, formats.TimeExample.Replace('\u202F', ' '));
        Assert.Equal(number, formats.NumberExample);
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("ja-JP")]
    public void AValueRoundTripsThroughItsOwnText(string culture)
    {
        EditingFormats formats = Formats(culture);
        foreach (DateOnly date in new[] { new DateOnly(2026, 1, 2), new DateOnly(2026, 12, 31), new DateOnly(1999, 2, 28) })
        {
            Assert.True(formats.TryParseDate(formats.FormatDate(date), out DateOnly back));
            Assert.Equal(date, back);
        }
        foreach (TimeOnly time in new[] { new TimeOnly(0, 0), new TimeOnly(9, 5), new TimeOnly(23, 59) })
        {
            Assert.True(formats.TryParseTime(formats.FormatTime(time), out TimeOnly back));
            Assert.Equal(time, back);
        }
        foreach (decimal number in new[] { 0m, 1234.5m, -0.25m, 1234567.125m })
        {
            Assert.True(formats.TryParseNumber(formats.FormatNumber(number), out decimal back));
            Assert.Equal(number, back);
        }
    }

    [Fact]
    public void TheSameDateTextMeansAnotherDayInAnotherCulture()
    {
        Assert.True(Formats("fr-FR").TryParseDate("01/02/2026", out DateOnly french));
        Assert.True(Formats("en-US").TryParseDate("01/02/2026", out DateOnly english));
        Assert.Equal(new DateOnly(2026, 2, 1), french);
        Assert.Equal(new DateOnly(2026, 1, 2), english);
    }

    [Theory]
    [InlineData("en-US", "31/12/2026")]
    [InlineData("en-US", "2026-12-31")]
    [InlineData("fr-FR", "12/31/2026")]
    [InlineData("fr-FR", "31/12/26")]
    [InlineData("fr-FR", "31/12")]
    [InlineData("fr-FR", "31.12.2026")]
    [InlineData("de-DE", "31/12/2026")]
    public void ADateInAnotherOrderOrPartialIsRefused(string culture, string text) =>
        Assert.False(Formats(culture).TryParseDate(text, out _));

    [Theory]
    [InlineData("en-US", "14:05")]
    [InlineData("fr-FR", "2:05 PM")]
    [InlineData("fr-FR", "14h05")]
    [InlineData("fr-FR", "25:00")]
    public void ATimeInAnotherClockIsRefused(string culture, string text) =>
        Assert.False(Formats(culture).TryParseTime(text, out _));

    [Theory]
    [InlineData("en-US", "1234,5")]
    [InlineData("en-US", "1,234.5")]
    [InlineData("fr-FR", "1234.5")]
    [InlineData("fr-FR", "1\u202F234,5")]
    [InlineData("fr-FR", "1\u00A0234,5")]
    [InlineData("de-DE", "1.234,5")]
    [InlineData("de-DE", "1234.5")]
    [InlineData("fr-FR", "12abc")]
    [InlineData("fr-FR", "")]
    [InlineData("fr-FR", " ")]
    public void ANumberWithAGroupSeparatorOrAnotherDecimalMarkIsRefused(string culture, string text) =>
        Assert.False(Formats(culture).TryParseNumber(text, out _));

    [Fact]
    public void AnUnknownCultureIsNotGuessed()
    {
        Assert.False(EditingFormats.TryGet("xx-NOPE", out _));
        Assert.False(EditingFormats.TryGet("", out _));
        Assert.True(EditingFormats.TryGet("fr-FR", out EditingFormats? formats));
        Assert.Equal("fr-FR", formats.Culture.Name);
    }
}
