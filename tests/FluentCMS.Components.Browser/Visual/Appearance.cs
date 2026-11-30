using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

// The three looks every route is captured in. Dark, compact and right to left share one capture, and
// forced colours shares one with the 320 pixel window, so each of the five is seen on every route
// without five times the images. docs/guides/visual-baselines.md says what that leaves out.
public sealed record Appearance(string Name, string Theme, string Density, string Direction, int Width, bool ForcedColors)
{
    public const int Height = 800;

    public static readonly Appearance Light = new("light", "light", "comfortable", "ltr", 1280, false);
    public static readonly Appearance DarkCompactRtl = new("dark-compact-rtl", "dark", "compact", "rtl", 1280, false);
    public static readonly Appearance Forced320 = new("forced-320", "light", "comfortable", "ltr", 320, true);

    public static readonly IReadOnlyList<Appearance> All = [Light, DarkCompactRtl, Forced320];

    public static Appearance Named(string name) => All.Single(appearance => appearance.Name == name);

    public GalleryOptions Options => new()
    {
        Theme = Theme,
        Density = Density,
        Direction = Direction,
        Width = Width,
        Height = Height,
        ReducedMotion = true,
        Locale = "en-US",
    };
}
