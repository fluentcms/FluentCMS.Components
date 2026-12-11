using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlNumberValueTests
{
    [Fact]
    public void EachSupportedTypeAndItsNullableFormIsReadAndWrittenInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            RoundTrip(-12, "-12");
            RoundTrip(9_000_000_000L, "9000000000");
            RoundTrip((short)7, "7");
            RoundTrip(1.5f, "1.5");
            RoundTrip(12.25, "12.25");
            RoundTrip(0.01m, "0.01");
            RoundTrip<int?>(3, "3");
            RoundTrip<decimal?>(2.50m, "2.50");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("4")]
    [InlineData(" 4 ")]
    [InlineData("-4")]
    [InlineData("5-")]
    [InlineData("1.0")]
    [InlineData("1.5")]
    [InlineData("1,234")]
    [InlineData("1,234.5")]
    [InlineData("1,5")]
    [InlineData("1e3")]
    [InlineData("1e400")]
    [InlineData("40000")]
    [InlineData("9000000000")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    public void ReadsWhatTheFrameworkReads(string? text)
    {
        SameAsTheFramework<int>(text);
        SameAsTheFramework<long>(text);
        SameAsTheFramework<short>(text);
        SameAsTheFramework<float>(text);
        SameAsTheFramework<double>(text);
        SameAsTheFramework<decimal>(text);
        SameAsTheFramework<int?>(text);
        SameAsTheFramework<double?>(text);
        SameAsTheFramework<decimal?>(text);
    }

    [Fact]
    public void BlankIsNullOnlyForANullableType()
    {
        Assert.True(FlNumberValue.TryParse("", out double? blank));
        Assert.Null(blank);
        Assert.True(FlNumberValue.TryParse(null, out long? missing));
        Assert.Null(missing);
        Assert.False(FlNumberValue.TryParse("", out int _));
        Assert.Null(FlNumberValue.Format<int?>(null));
    }

    [Fact]
    public void TextThatIsNotANumberOfTheTypeIsRefused()
    {
        Assert.False(FlNumberValue.TryParse("abc", out int _));
        Assert.False(FlNumberValue.TryParse("1.5", out int _));
        Assert.False(FlNumberValue.TryParse("1.5", out long? _));
        Assert.False(FlNumberValue.TryParse("40000", out short _));
        Assert.False(FlNumberValue.TryParse("NaN", out double _));
        Assert.False(FlNumberValue.TryParse("Infinity", out float _));
        Assert.False(FlNumberValue.TryParse("1", out string? _));
    }

    // The framework's InputNumber keeps every member of TValue and a type converter in a trimmed app.
    [Theory]
    [InlineData(typeof(FlNumberInput<>))]
    [InlineData(typeof(FlSlider<>))]
    public void ATrimmedAppKeepsNothingOfTheValueTypeForIt(Type component)
    {
        Assert.Equal(typeof(InputBase<>), component.BaseType!.GetGenericTypeDefinition());
        Assert.Empty(component.GetGenericArguments()[0].GetCustomAttributes(typeof(DynamicallyAccessedMembersAttribute), false));
    }

    private static void SameAsTheFramework<T>(string? text)
    {
        bool expected = BindConverter.TryConvertTo(text, CultureInfo.InvariantCulture, out T? framework);
        Assert.Equal(expected, FlNumberValue.TryParse(text, out T? parsed));
        Assert.Equal(framework, parsed);
    }

    private static void RoundTrip<T>(T value, string text)
    {
        Assert.Equal(text, FlNumberValue.Format(value));
        Assert.True(FlNumberValue.TryParse(text, out T? parsed));
        Assert.Equal(value, parsed);
    }
}
