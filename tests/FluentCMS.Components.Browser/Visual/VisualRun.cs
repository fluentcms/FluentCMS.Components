using System.Reflection;
using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

// What a run does with the committed baselines, from the environment. With FLUENTCMS_VISUAL unset the
// visual rows are skipped: a baseline holds only on the platform it was taken on, which is the one CI
// compares on, so a plain run on a developer's machine has nothing to compare with.
public static class VisualRun
{
    public const string Variable = "FLUENTCMS_VISUAL";
    public const string BaselinesVariable = "FLUENTCMS_VISUAL_BASELINES";
    public const string OutputVariable = "FLUENTCMS_VISUAL_OUTPUT";

    // A pixel differs when one of its channels is further than this from the baseline, of 255. Two
    // runners of CI draw a few edges one or two levels apart, and a change of four cannot be seen.
    public const int ChannelTolerance = 4;

    // A capture fails when more pixels than this differ. An edge that lies at a fraction of a pixel is
    // drawn a little differently by two runners, in a few pixels of a capture and never in a patch.
    public const int AllowedPixels = 30;

    // None of those pixels may be further than this from the baseline, of 255: the noise of an edge is a
    // shade, and a mark that appears or leaves is not.
    public const int AllowedDistance = 64;

    // Text without subpixel colour or hinting, and a rasterizer that does not pick its code by the
    // processor, so that two runners draw the same page the same way. And a tile is drawn whole or not
    // at all: the browser would otherwise draw again only the part of it that changed, and an edge that
    // the border of that part cuts comes out a level or more apart. Which parts change together is a
    // matter of timing (a scroll, the style that hides the caret for a capture), so two runs would differ.
    public static readonly string[] BrowserArguments =
        ["--disable-lcd-text", "--font-render-hinting=none", "--disable-skia-runtime-opts", "--disable-partial-raster"];

    public static bool Compares { get; } = Mode == "compare";

    public static bool Updates { get; } = Mode == "update";

    // Why a visual row does not run, or null when it does.
    public static string? Skip { get; } =
        !Compares && !Updates ? $"Set {Variable} to compare or update to run the visual baselines (docs/guides/visual-baselines.md)."
        : RunSettings.Browser != "chromium" ? "The visual baselines are those of Chromium."
        : null;

    public static string Baselines { get; } = Environment.GetEnvironmentVariable(BaselinesVariable) is { Length: > 0 } folder
        ? Path.GetFullPath(folder)
        : Metadata("VisualBaselinesPath");

    public static string Output { get; } = Environment.GetEnvironmentVariable(OutputVariable) is { Length: > 0 } folder
        ? Path.GetFullPath(folder)
        : Metadata("VisualOutputPath");

    private static string Mode => (Environment.GetEnvironmentVariable(Variable) ?? "").Trim().ToLowerInvariant() switch
    {
        "" => "",
        "compare" => "compare",
        "update" => "update",
        string other => throw new InvalidOperationException($"{Variable} is '{other}'. Use compare or update."),
    };

    private static string Metadata(string key) => Path.GetFullPath(typeof(VisualRun).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == key).Value!);
}
