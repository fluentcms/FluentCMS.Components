using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlAvatarTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void InitialsAvatarIsOneNamedImageAndItsInitialsAreNotSpokenAgain()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Jonas Weber").Add(a => a.Category, 1));

        var avatar = cut.Find("span.fl-avatar.fl-avatar--category-1");
        Assert.Equal("img", avatar.GetAttribute("role"));
        Assert.Equal("Jonas Weber", avatar.GetAttribute("aria-label"));
        Assert.Equal("JW", avatar.TextContent);
        Assert.False(avatar.HasAttribute("aria-hidden"));
    }

    [Theory]
    [InlineData("Ada Lindqvist", "AL")]
    [InlineData("priya nair", "PN")]
    [InlineData("Automation", "A")]
    [InlineData("  Jean   Luc  Picard ", "JP")]
    [InlineData("Émile Zola", "ÉZ")]
    public void InitialsComeFromTheFirstAndLastWord(string name, string expected)
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, name));

        Assert.Equal(expected, cut.Find("span.fl-avatar").TextContent);
    }

    [Fact]
    public void InitialsParameterOverridesTheDerivedOnesForACount()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "3 more members").Add(a => a.Initials, "+3").Add(a => a.Category, 0));

        var avatar = cut.Find("span.fl-avatar");
        Assert.Equal("+3", avatar.TextContent);
        Assert.Equal("3 more members", avatar.GetAttribute("aria-label"));
        Assert.Equal("fl-avatar", avatar.ClassName);
    }

    [Theory]
    [InlineData(FlAvatarSize.Small, "fl-avatar fl-avatar--s")]
    [InlineData(FlAvatarSize.Medium, "fl-avatar")]
    [InlineData(FlAvatarSize.Large, "fl-avatar fl-avatar--l")]
    [InlineData(FlAvatarSize.ExtraLarge, "fl-avatar fl-avatar--xl")]
    public void SizeMapsToItsClass(FlAvatarSize size, string classes)
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Ada Lindqvist").Add(a => a.Category, 0).Add(a => a.Size, size));

        Assert.Equal(classes, cut.Find("span.fl-avatar").ClassName);
    }

    [Fact]
    public void ACategoryIsStableForAName()
    {
        string First() => _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Ada Lindqvist")).Find("span").ClassName!;

        string first = First();
        Assert.Equal(first, First());
        Assert.Matches(@"^fl-avatar fl-avatar--category-[1-6]$", first);
        // Unnamed-by-category icon avatars stay neutral.
        Assert.Equal("fl-avatar", _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Automation").Add(a => a.Icon, FlIcons.Bot)).Find("span").ClassName);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void CategoryOutsideZeroToSixIsRejected(int category)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlAvatar>(p => p
            .Add(a => a.Name, "Ada Lindqvist").Add(a => a.Category, category)));
        Assert.Contains("Category", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ImageIsABackgroundOverTheInitialsAndHiddenFromAssistiveTechnology()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Ada Lindqvist").Add(a => a.Src, "/people/ada.png"));

        var avatar = cut.Find("span.fl-avatar");
        Assert.Equal("AL", avatar.ChildNodes[0].TextContent);
        var image = cut.Find("span.fl-avatar > span.fl-avatar__image[aria-hidden='true']");
        Assert.Equal("background-image:url(\"/people/ada.png\")", image.GetAttribute("style"));
        Assert.Empty(cut.FindAll("img"));
        // The name is spoken once, on the avatar, not by its initials or its image.
        Assert.Equal("Ada Lindqvist", avatar.GetAttribute("aria-label"));
        Assert.Single(cut.FindAll("[aria-label]"));
    }

    [Theory]
    [InlineData("/a b.png", "/a b.png")]
    [InlineData("/a\"b.png", "/a\\\"b.png")]
    [InlineData("/a\\b.png", "/a\\\\b.png")]
    [InlineData("x\");} body{display:none} /*", "x\\\");} body{display:none} /*")]
    [InlineData("/a\nb\r.png", "/a\\a b\\d .png")]
    public void TheAddressIsWrittenAsACssStringThatItCannotLeave(string src, string escaped)
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Ada Lindqvist").Add(a => a.Src, src));

        Assert.Equal($"background-image:url(\"{escaped}\")", cut.Find(".fl-avatar__image").GetAttribute("style"));
    }

    [Fact]
    public void AnImageCanSitOverAnIconWhichShowsWhenTheImageFails()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Automation").Add(a => a.Icon, FlIcons.Bot).Add(a => a.Src, "/bot.png"));

        Assert.Single(cut.FindAll("span.fl-avatar > svg.fl-icon"));
        Assert.Single(cut.FindAll("span.fl-avatar > span.fl-avatar__image"));
    }
    [Fact]
    public void IconTakesThePlaceOfInitialsAsADecorativeDrawing()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Automation").Add(a => a.Icon, FlIcons.Bot));

        var avatar = cut.Find("span.fl-avatar");
        Assert.Equal("Automation", avatar.GetAttribute("aria-label"));
        Assert.Equal("true", avatar.FirstElementChild!.GetAttribute("aria-hidden"));
        Assert.Empty(avatar.TextContent);
    }

    [Fact]
    public void DecorativeHidesTheAvatarFromAssistiveTechnologyAndHasNoName()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Jonas Weber").Add(a => a.Decorative, true).Add(a => a.Category, 1));

        var avatar = cut.Find("span.fl-avatar");
        Assert.Equal("true", avatar.GetAttribute("aria-hidden"));
        Assert.False(avatar.HasAttribute("role"));
        Assert.False(avatar.HasAttribute("aria-label"));
        Assert.Equal("JW", avatar.TextContent);
    }

    [Fact]
    public void HostCannotRemoveTheNameOrOverrideTheOwnedRoleAndKeepsOtherAttributes()
    {
        var host = new Dictionary<string, object> { ["role"] = "button", ["aria-label"] = "Other", ["aria-hidden"] = "true", ["tabindex"] = "0", ["CLASS"] = "extra", ["data-x"] = "1" };
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Name, "Ada Lindqvist").Add(a => a.Category, 0).Add(a => a.AdditionalAttributes, host));

        var avatar = cut.Find("span.fl-avatar[data-x='1']");
        Assert.Equal("img", avatar.GetAttribute("role"));
        Assert.Equal("Ada Lindqvist", avatar.GetAttribute("aria-label"));
        Assert.False(avatar.HasAttribute("aria-hidden"));
        Assert.False(avatar.HasAttribute("tabindex"));
        Assert.Equal("fl-avatar extra", avatar.ClassName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ANamedAvatarNeedsANonblankName(string? name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlAvatar>(p => p.Add(a => a.Name, name).Add(a => a.Icon, FlIcons.Bot)));
        Assert.Contains("Name", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADecorativeIconAvatarNeedsNoName()
    {
        var cut = _context.Render<FlAvatar>(p => p.Add(a => a.Icon, FlIcons.Bot).Add(a => a.Decorative, true));

        Assert.Equal("true", cut.Find("span.fl-avatar").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void ADecorativeAvatarWithNothingToShowIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlAvatar>(p => p.Add(a => a.Decorative, true)));
    }

    [Fact]
    public void InitialsAndIconCannotBothBeShown()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlAvatar>(p => p
            .Add(a => a.Name, "Automation").Add(a => a.Initials, "AU").Add(a => a.Icon, FlIcons.Bot)));
    }

    public void Dispose() => _context.Dispose();
}
