using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Feedback;

public sealed class FlToastServiceTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly object _receiver = new();

    private FlToastService Service() => new(_clock);

    private static FlToastMessage Saved => new() { Title = "Project saved", Tone = FlTone.Success };

    private static FlToastMessage Failed => new() { Title = "The changes were not saved", Tone = FlTone.Danger };

    private static string[] Titles(FlToastService service) => [.. service.Snapshot().Select(toast => toast.Message.Title)];

    private FlToastMessage WithAction(Action action, string title = "Project deleted") =>
        new() { Title = title, ActionLabel = "Undo", OnAction = EventCallback.Factory.Create(_receiver, action) };

    [Fact]
    public void TheServiceIsScopedSoTwoScopesShareNoToast()
    {
        var services = new ServiceCollection();
        services.AddFluentCmsComponents();
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(IFlToastService)).Lifetime);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        var one = (FlToastService)first.ServiceProvider.GetRequiredService<IFlToastService>();
        var two = (FlToastService)second.ServiceProvider.GetRequiredService<IFlToastService>();

        Assert.NotSame(one, two);
        Assert.Same(one, first.ServiceProvider.GetRequiredService<IFlToastService>());
        int changes = 0;
        two.Changed += () => changes++;
        one.Show(Saved);
        one.Show(Failed);

        Assert.Equal(["Project saved", "The changes were not saved"], Titles(one));
        Assert.Empty(two.Snapshot());
        Assert.Equal(0, changes);
        // No queue of the whole application: the root gives none.
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IFlToastService>());
    }

    [Fact]
    public void AScopeThatEndsStopsItsTimersAndTakesNoMoreToasts()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddFluentCmsComponents();
        using ServiceProvider provider = services.BuildServiceProvider();
        IServiceScope scope = provider.CreateScope();
        var service = (FlToastService)scope.ServiceProvider.GetRequiredService<IFlToastService>();
        service.Show(Saved);
        Assert.Equal(1, _clock.Running);

        scope.Dispose();

        Assert.Equal(0, _clock.Running);
        Assert.Empty(service.Snapshot());
        Assert.Equal(0, service.Show(Saved));
        Assert.Empty(service.Snapshot());
        Assert.False(service.Dismiss(1));
    }

    [Fact]
    public void AHostServiceRegisteredFirstIsKept()
    {
        var services = new ServiceCollection();
        var own = new HostService();
        services.AddSingleton<IFlToastService>(own);
        services.AddFluentCmsComponents();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(own, provider.GetRequiredService<IFlToastService>());
    }

    [Fact]
    public void AToastLeavesAfterFiveSecondsAndAnErrorStays()
    {
        FlToastService service = Service();
        int changes = 0;
        service.Changed += () => changes++;
        long saved = service.Show(Saved);
        long failed = service.Show(Failed);
        Assert.Equal([1L, 2L], [saved, failed]);
        Assert.Equal(2, changes);
        Assert.Equal([false, true], service.Snapshot().Select(toast => toast.Assertive));

        _clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Equal(2, service.Snapshot().Length);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(["The changes were not saved"], Titles(service));
        Assert.Equal(3, changes);

        _clock.Advance(TimeSpan.FromHours(8));
        Assert.Equal(["The changes were not saved"], Titles(service));
        Assert.Equal(0, _clock.Running);
        Assert.True(service.Dismiss(failed));
        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public void DurationSetsTheTimeAndAnEndlessOneStaysUntilDismissed()
    {
        FlToastService service = Service();
        service.Show(new() { Title = "Draft saved", Duration = TimeSpan.FromSeconds(2) });
        long export = service.Show(new() { Title = "The export is ready", Tone = FlTone.Info, Duration = Timeout.InfiniteTimeSpan });
        service.Show(new() { Title = "Member removed", Duration = TimeSpan.FromSeconds(20) });

        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(["The export is ready", "Member removed"], Titles(service));
        Assert.False(Assert.Single(service.Snapshot(), toast => toast.Id == export).Assertive);

        _clock.Advance(TimeSpan.FromSeconds(18));
        Assert.Equal(["The export is ready"], Titles(service));
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(["The export is ready"], Titles(service));
    }

    [Fact]
    public void AToastWithAnActionStaysUnlessItIsGivenATimeOrCannotBeClosed()
    {
        FlToastService service = Service();
        EventCallback action = EventCallback.Factory.Create(_receiver, () => { });
        long undo = service.Show(new() { Title = "Project deleted", ActionLabel = "Undo", OnAction = action });
        service.Show(new() { Title = "Member removed", ActionLabel = "Undo", OnAction = action, Duration = TimeSpan.FromSeconds(20) });
        service.Show(new() { Title = "A new version is ready", ActionLabel = "Reload", OnAction = action, Dismissible = false });

        Assert.Null(Assert.Single(service.Snapshot(), toast => toast.Id == undo).Duration);
        _clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(["Project deleted", "Member removed"], Titles(service));
        _clock.Advance(TimeSpan.FromSeconds(15));
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(["Project deleted"], Titles(service));
    }

    [Fact]
    public void TheTimeStopsWhileThePointerOrFocusHoldsTheToastAndStartsAgainInFull()
    {
        FlToastService service = Service();
        long id = service.Show(Saved);

        _clock.Advance(TimeSpan.FromSeconds(4));
        service.Hold(id, FlToastHold.Pointer);
        Assert.Equal(0, _clock.Running);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Single(service.Snapshot());

        // Focus goes in before the pointer leaves: the toast is still held.
        service.Hold(id, FlToastHold.Focus);
        service.Release(id, FlToastHold.Pointer);
        Assert.Equal(0, _clock.Running);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Single(service.Snapshot());

        service.Release(id, FlToastHold.Focus);
        Assert.Equal(1, _clock.Running);
        _clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Single(service.Snapshot());
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public void AReleaseWithNoHoldDoesNotRestartTheTime()
    {
        FlToastService service = Service();
        long id = service.Show(Saved);

        _clock.Advance(TimeSpan.FromSeconds(4));
        service.Release(id, FlToastHold.Focus);
        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public void ATimerThatFiredBeforeAHoldDoesNotEndTheToast()
    {
        FlToastService service = Service();
        long id = service.Show(Saved);
        ManualTimeProvider.ManualTimer first = Assert.Single(_clock.Timers);

        service.Hold(id, FlToastHold.Pointer);
        first.Fire();
        Assert.Single(service.Snapshot());

        service.Release(id, FlToastHold.Pointer);
        first.Fire();
        Assert.Single(service.Snapshot());
        _clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public async Task TheActionRunsOnceAndTheToastLeavesBeforeItRuns()
    {
        FlToastService service = Service();
        int runs = 0;
        int left = -1;
        long id = service.Show(WithAction(() =>
        {
            runs++;
            left = service.Snapshot().Length;
        }));

        // From several threads at once, and once more afterwards.
        await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() => service.ActAsync(id), TestContext.Current.CancellationToken)));
        await service.ActAsync(id);

        Assert.Equal(1, runs);
        Assert.Equal(0, left);
        Assert.Equal(0, _clock.Running);
        Assert.False(service.Dismiss(id));
    }

    [Fact]
    public async Task AToastThatWasDismissedOrRanOutDoesNotRunItsAction()
    {
        FlToastService service = Service();
        int runs = 0;
        long dismissed = service.Show(WithAction(() => runs++));
        long expired = service.Show(new() { Title = "Member removed", ActionLabel = "Undo", OnAction = EventCallback.Factory.Create(_receiver, () => runs++), Duration = TimeSpan.FromSeconds(5) });

        Assert.True(service.Dismiss(dismissed));
        Assert.False(service.Dismiss(dismissed));
        _clock.Advance(TimeSpan.FromSeconds(5));
        await service.ActAsync(dismissed);
        await service.ActAsync(expired);

        Assert.Equal(0, runs);
        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public async Task AnActionThatFailsStillTookItsToastAway()
    {
        FlToastService service = Service();
        long id = service.Show(WithAction(() => throw new InvalidOperationException("No connection.")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ActAsync(id));

        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public void ARegionThatLeavesLosesNoToastAndTheNextOneDrawsThem()
    {
        FlToastService service = Service();
        object first = new();
        object second = new();
        service.Attach(first);
        service.Attach(second);
        Assert.True(service.Shows(first));
        Assert.False(service.Shows(second));
        long held = service.Show(Saved);
        service.Show(Failed);
        service.Hold(held, FlToastHold.Pointer);
        int changes = 0;
        service.Changed += () => changes++;

        service.Detach(second);
        Assert.Equal(0, changes);
        Assert.Equal(0, _clock.Running);

        service.Attach(second);
        service.Detach(first);
        Assert.Equal(1, changes);
        Assert.True(service.Shows(second));
        Assert.Equal(["Project saved", "The changes were not saved"], Titles(service));

        // The pointer that held the toast went with the region, so its time runs again, with or without a region.
        service.Detach(second);
        Assert.False(service.Shows(second));
        _clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(["The changes were not saved"], Titles(service));
    }

    [Theory]
    [MemberData(nameof(Contradictions))]
    public void AMessageThatContradictsItselfIsRefused(FlToastMessage message, string words)
    {
        FlToastService service = Service();

        ArgumentException error = Assert.Throws<ArgumentException>(() => service.Show(message));

        Assert.Contains(words, error.Message, StringComparison.Ordinal);
        Assert.Empty(service.Snapshot());
        Assert.Empty(_clock.Timers);
    }

    public static TheoryData<FlToastMessage, string> Contradictions()
    {
        EventCallback action = EventCallback.Factory.Create(new object(), () => { });
        return new()
        {
            { new() { Title = " " }, "needs a Title" },
            { new() { Title = "Saved", Text = "" }, "Text must contain text" },
            { new() { Title = "Saved", Tone = FlTone.Accent }, "no Accent or Pending tone" },
            { new() { Title = "Saved", Tone = FlTone.Pending }, "no Accent or Pending tone" },
            { new() { Title = "Deleted", ActionLabel = "Undo" }, "go together" },
            { new() { Title = "Deleted", OnAction = action }, "go together" },
            { new() { Title = "Deleted", ActionLabel = " ", OnAction = action }, "go together" },
            { new() { Title = "Saved", Duration = TimeSpan.Zero }, "more than zero" },
            { new() { Title = "Saved", Duration = TimeSpan.FromSeconds(-2) }, "more than zero" },
            { new() { Title = "Saved", Duration = TimeSpan.MaxValue }, "longer than a timer can count" },
            { new() { Title = "Saved", Duration = TimeSpan.FromDays(50), Dismissible = false }, "longer than a timer can count" },
            { new() { Title = "Not saved", Tone = FlTone.Danger, Duration = TimeSpan.FromSeconds(5) }, "takes no Duration" },
            { new() { Title = "Not saved", Tone = FlTone.Danger, Dismissible = false }, "needs its close button" },
            { new() { Title = "Ready", Duration = Timeout.InfiniteTimeSpan, Dismissible = false }, "needs its close button" },
        };
    }

    [Fact]
    public void AnErrorMayNameAnEndlessDurationAndANullMessageIsRefused()
    {
        FlToastService service = Service();

        service.Show(new() { Title = "Not saved", Tone = FlTone.Danger, Duration = Timeout.InfiniteTimeSpan });

        Assert.Null(Assert.Single(service.Snapshot()).Duration);
        Assert.Throws<ArgumentNullException>(() => service.Show(null!));
    }

    [Fact]
    public void AnAnnouncementWithNoRegionIsRefusedSoTheHostSaysItInThePage()
    {
        FlToastService service = Service();
        int changes = 0;
        service.Changed += () => changes++;

        Assert.False(service.Announce("Import half done"));

        Assert.Empty(service.Snapshot());
        Assert.Equal(0, changes);
        Assert.Throws<ArgumentException>(() => service.Announce(" "));
    }

    [Fact]
    public void AnAnnouncementJoinsTheListOfItsPolitenessInOrderAndLeavesAfterItsTime()
    {
        FlToastService service = Service();
        object region = new();
        service.Attach(region);
        int changes = 0;
        service.Changed += () => changes++;

        service.Show(Saved);
        Assert.True(service.Announce("Import half done"));
        Assert.True(service.Announce("Import stopped", assertive: true));

        FlToastEntry[] entries = service.Snapshot();
        Assert.Equal(["Project saved", "Import half done", "Import stopped"], Titles(service));
        Assert.Equal([false, true, true], entries.Select(entry => entry.Announcement));
        Assert.Equal([false, false, true], entries.Select(entry => entry.Assertive));
        Assert.Equal(3, changes);

        // Not a toast: it has no number, so Dismiss and a hold find nothing.
        Assert.False(service.Dismiss(entries[1].Id));
        service.Hold(entries[1].Id, FlToastHold.Focus);

        _clock.Advance(FlToastService.AnnouncementLifetime);
        Assert.Empty(service.Snapshot());
        Assert.Equal(6, changes);
    }

    // Each call is a new entry, so the same words twice are read twice. A host that does not want that keeps its own
    // last message.
    [Fact]
    public void TheSameWordsTwiceAreTwoAnnouncements()
    {
        FlToastService service = Service();
        service.Attach(new object());

        service.Announce("Saved");
        service.Announce("Saved");

        FlToastEntry[] entries = service.Snapshot();
        Assert.Equal(2, entries.Length);
        Assert.NotEqual(entries[0].Id, entries[1].Id);
    }

    [Fact]
    public void AScopeThatEndsTakesNoMoreAnnouncements()
    {
        FlToastService service = Service();
        service.Attach(new object());
        service.Announce("Import half done");

        service.Dispose();

        Assert.False(service.Announce("Import done"));
        Assert.Empty(service.Snapshot());
    }

    [Fact]
    public void WithALimitTheOldestToastLeavesWithoutItsActionAndAnnouncementsDoNotCount()
    {
        FlToastService service = Service();
        object region = new();
        service.Attach(region);
        service.Limit(region, 2);
        int undone = 0;
        long first = service.Show(WithAction(() => undone++));
        service.Show(Failed);
        service.Announce("Import half done");
        foreach (FlToastEntry entry in service.Snapshot())
        {
            entry.Drawn = true;
        }

        service.Show(Saved);

        Assert.Equal(["The changes were not saved", "Import half done", "Project saved"], Titles(service));
        Assert.False(service.Dismiss(first));
        Assert.Equal(0, undone);
        Assert.Equal(2, _clock.Running);
    }

    [Fact]
    public void AToastThatTheLimitTakesAwayBeforeItWasDrawnLeavesItsWordsInItsList()
    {
        FlToastService service = Service();
        object region = new();
        service.Attach(region);
        service.Limit(region, 1);

        service.Show(new() { Title = "Not saved", Text = "The connection was lost.", Tone = FlTone.Danger });
        service.Show(new() { Title = "Not sent!", Text = "Try later.", Tone = FlTone.Danger });
        service.Show(new() { Title = "Project saved", Duration = Timeout.InfiniteTimeSpan });

        FlToastEntry[] entries = service.Snapshot();
        Assert.Equal(["Not saved. The connection was lost.", "Not sent! Try later.", "Project saved"], Titles(service));
        Assert.Equal([true, true, false], entries.Select(entry => entry.Announcement));
        Assert.Equal([true, true, false], entries.Select(entry => entry.Assertive));

        _clock.Advance(FlToastService.AnnouncementLifetime);
        Assert.Equal(["Project saved"], Titles(service));
    }

    [Fact]
    public void ALowerLimitTrimsAtOnceAndTheLimitOfAWaitingRegionHoldsOnceItDraws()
    {
        FlToastService service = Service();
        object first = new();
        object second = new();
        service.Attach(first);
        service.Attach(second);
        service.Limit(second, 1);
        service.Show(Failed);
        service.Show(Saved);
        service.Show(new() { Title = "Link copied" });
        int changes = 0;
        service.Changed += () => changes++;

        Assert.Equal(3, service.Snapshot().Length);

        service.Limit(first, 2);
        Assert.Equal(1, changes);
        Assert.Equal(["Project saved", "Link copied"], service.Snapshot().Where(entry => !entry.Announcement).Select(entry => entry.Message.Title));

        service.Limit(first, null);
        service.Detach(first);
        Assert.Equal(["Link copied"], service.Snapshot().Where(entry => !entry.Announcement).Select(entry => entry.Message.Title));
    }

    private sealed class HostService : IFlToastService
    {
        public long Show(FlToastMessage message) => 0;

        public bool Dismiss(long id) => false;

        public bool Announce(string message, bool assertive = false) => false;
    }
}
