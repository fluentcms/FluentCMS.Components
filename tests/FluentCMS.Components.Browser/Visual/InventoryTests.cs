using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

public sealed class InventoryTests(GalleryFixture gallery)
{
    // Runs with the static rows of any run, so a new page of the gallery is noticed before the visual job.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task EveryRouteOfTheGalleryHasBaselinesOrAReasonToHaveNone(RenderMode mode)
    {
        await using GalleryPage start = await gallery.OpenAsync(mode, "");
        string prefix = new Uri(gallery.BaseAddress, $"{mode.Segment()}/").AbsolutePath;
        string[] listed = await start.Page.Locator("nav.gallery-nav a").EvaluateAllAsync<string[]>(
            "(links, prefix) => links.map(link => new URL(link.href).pathname.slice(prefix.length))", prefix);
        Assert.True(listed.Length > 10, $"The header of the gallery lists {listed.Length} pages.");

        string[] captured = [.. VisualInventory.Routes.Select(route => route.Path)];
        Assert.Empty(captured.Intersect(VisualInventory.LeftOut.Keys));
        Assert.Equal(captured.Length, captured.Distinct().Count());

        string[] known = [.. captured, .. VisualInventory.LeftOut.Keys];
        string[] unknown = [.. listed.Except(known)];
        string[] gone = [.. known.Except(listed)];
        Assert.True(unknown.Length == 0,
            $"The gallery has pages the visual inventory does not know: {string.Join(", ", unknown)}. Add each to VisualInventory, as a route with baselines or with the reason it has none.");
        Assert.True(gone.Length == 0, $"The visual inventory names routes the gallery does not list: {string.Join(", ", gone)}.");
    }

    [Fact]
    public async Task BaselinesWereTakenInThisEnvironment()
    {
        Assert.SkipWhen(VisualRun.Skip is not null, VisualRun.Skip ?? "");
        VisualEnvironment here = await VisualEnvironment.ReadAsync(gallery);
        if (VisualRun.Updates)
        {
            here.Save(VisualRun.Baselines);
            return;
        }

        Snapshots.StartRun();
        here.Save(Snapshots.ActualFolder);
        VisualEnvironment? theirs = VisualEnvironment.Load(VisualRun.Baselines);
        Assert.True(theirs is not null, $"{VisualRun.Baselines} has no {VisualEnvironment.FileName}, so there are no baselines to compare with.");
        Assert.True(here == theirs,
            $"The baselines were taken in another environment, so a difference in this run may be the environment's and not the change's.{Environment.NewLine}"
            + $"Baselines: {theirs}{Environment.NewLine}This run: {here}{Environment.NewLine}"
            + "If the browser or the fonts of the CI runner changed, retake every baseline in a pull request of its own (docs/guides/visual-baselines.md).");
    }
}
