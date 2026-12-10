namespace FluentCMS.Components;

[Flags]
internal enum FlToastHold
{
    None = 0,
    Pointer = 1,
    Focus = 2,
}

internal sealed class FlToastEntry(long id, FlToastMessage message, TimeSpan? duration, bool assertive, bool announcement = false)
{
    internal long Id { get; } = id;
    internal FlToastMessage Message { get; } = message;

    // No duration: the toast stays until it is dismissed.
    internal TimeSpan? Duration { get; } = duration;

    internal bool Assertive { get; } = assertive;

    // Words for the live regions alone, with no toast drawn (Announce).
    internal bool Announcement { get; } = announcement;
    // Set by the region while it renders the toast, so a toast that the limit takes away before it was ever drawn
    // still has its words read.
    internal bool Drawn { get; set; }
    internal FlToastHold Holds { get; set; }
    internal ITimer? Timer { get; set; }
    internal object? Run { get; set; }
}

// Registered once for each scope: a circuit, a WebAssembly application or a request. So the toasts of one user are
// never seen by another, and there is no queue of the whole application. The service owns the messages, their actions
// and their time; a region draws what the service holds and reports what the reader did (decision record 0008).
internal sealed class FlToastService(TimeProvider time) : IFlToastService, IDisposable
{
    internal static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(5);

    // An announcement is read when it is added; it stays a while only so that a region that moves into a dialog
    // carries little old text with it.
    internal static readonly TimeSpan AnnouncementLifetime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    private readonly Lock _gate = new();
    private readonly List<FlToastEntry> _toasts = [];
    private readonly List<object> _regions = [];
    private readonly Dictionary<object, int> _limits = [];
    private long _lastId;
    private bool _disposed;

    internal event Action? Changed;

    public long Show(FlToastMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Validate(message);
        FlToastEntry entry;
        lock (_gate)
        {
            // The scope has ended, so nobody is left to read it. A save that ends after its page is gone must not fail here.
            if (_disposed)
            {
                return 0;
            }

            // An action that runs out on a timer fails WCAG 2.2.1, so a toast with one stays unless the host gives it a time.
            bool stays = message.Tone == FlTone.Danger || message.Duration == Timeout.InfiniteTimeSpan
                || message.Duration is null && message.OnAction.HasDelegate && message.Dismissible;
            entry = new FlToastEntry(++_lastId, message, stays ? null : message.Duration ?? DefaultDuration, message.Tone == FlTone.Danger);
            _toasts.Add(entry);
            Start(entry);
            Trim();
        }

        Changed?.Invoke();
        return entry.Id;
    }

    // The same two live regions as the toasts, so that a host that announces and a toast never speak through two
    // pairs. False when no region is there to read it: the host then says it in the page.
    public bool Announce(string message, bool assertive = false)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("An announcement needs words.", nameof(message));
        }

        lock (_gate)
        {
            if (_disposed || _regions.Count == 0)
            {
                return false;
            }

            FlToastEntry entry = new(++_lastId, new FlToastMessage { Title = message }, AnnouncementLifetime, assertive, announcement: true);
            _toasts.Add(entry);
            Start(entry);
        }

        Changed?.Invoke();
        return true;
    }

    public bool Dismiss(long id)
    {
        lock (_gate)
        {
            if (Find(id) is not { } entry)
            {
                return false;
            }

            Remove(entry);
        }

        Changed?.Invoke();
        return true;
    }

    // The toast leaves before its action runs, so a second press, or a press that crosses the end of its time, finds
    // nothing to run: the action is called once or not at all.
    internal async Task ActAsync(long id)
    {
        FlToastEntry? entry;
        lock (_gate)
        {
            entry = Find(id);
            if (entry is null)
            {
                return;
            }

            Remove(entry);
        }

        Changed?.Invoke();
        await entry.Message.OnAction.InvokeAsync();
    }

    internal void Hold(long id, FlToastHold reason)
    {
        lock (_gate)
        {
            if (Find(id) is { } entry)
            {
                entry.Holds |= reason;
                Stop(entry);
            }
        }
    }

    // The time starts again in full once neither the pointer nor focus holds the toast.
    internal void Release(long id, FlToastHold reason)
    {
        lock (_gate)
        {
            if (Find(id) is { Holds: not FlToastHold.None } entry)
            {
                entry.Holds &= ~reason;
                Start(entry);
            }
        }
    }

    internal void Attach(object region)
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                _regions.Add(region);
            }
        }
    }

    // A region that leaves takes its drawing with it and nothing else. The toasts stay here and their time runs on;
    // the pointer and focus that held one are gone with the region, so those start again.
    internal void Detach(object region)
    {
        bool shown;
        lock (_gate)
        {
            shown = IsFirst(region);
            _regions.Remove(region);
            _limits.Remove(region);
            if (shown)
            {
                Trim();
                foreach (FlToastEntry entry in _toasts)
                {
                    if (entry.Holds != FlToastHold.None)
                    {
                        entry.Holds = FlToastHold.None;
                        Start(entry);
                    }
                }
            }
        }

        if (shown)
        {
            Changed?.Invoke();
        }
    }

    // The limit of the region that draws the toasts holds; that of a region that waits holds once it takes over.
    internal void Limit(object region, int? limit)
    {
        bool trimmed;
        lock (_gate)
        {
            if (limit is { } most)
            {
                _limits[region] = most;
            }
            else
            {
                _limits.Remove(region);
            }

            trimmed = IsFirst(region) && Trim();
        }

        if (trimmed)
        {
            Changed?.Invoke();
        }
    }

    // One region draws the toasts of a scope, the one that came first, so that no toast is read twice.
    internal bool Shows(object region)
    {
        lock (_gate)
        {
            return IsFirst(region);
        }
    }

    internal FlToastEntry[] Snapshot()
    {
        lock (_gate)
        {
            return [.. _toasts];
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (FlToastEntry entry in _toasts)
            {
                Stop(entry);
            }

            _toasts.Clear();
            _regions.Clear();
            _limits.Clear();
        }

        Changed = null;
    }

    private bool IsFirst(object region) => _regions.Count > 0 && ReferenceEquals(_regions[0], region);

    // The oldest toast leaves while there are more than the limit, whatever its tone, and its action is not run: the
    // newest is the one a reader has just heard of. One that was drawn was read when it came. One that the limit takes
    // away before any render drew it leaves its words in its live list, as an announcement does.
    private bool Trim()
    {
        if (_regions.Count == 0 || !_limits.TryGetValue(_regions[0], out int limit))
        {
            return false;
        }

        bool trimmed = false;
        while (_toasts.Count(entry => !entry.Announcement) > limit)
        {
            int index = _toasts.FindIndex(entry => !entry.Announcement);
            FlToastEntry oldest = _toasts[index];
            Remove(oldest);
            if (!oldest.Drawn)
            {
                FlToastEntry announcement = new(++_lastId, new FlToastMessage { Title = Words(oldest.Message) }, AnnouncementLifetime, oldest.Assertive, announcement: true);
                _toasts.Insert(index, announcement);
                Start(announcement);
            }

            trimmed = true;
        }

        return trimmed;
    }

    private static string Words(FlToastMessage message) => message.Text switch
    {
        null => message.Title,
        { } text when char.IsPunctuation(message.Title[^1]) => $"{message.Title} {text}",
        { } text => $"{message.Title}. {text}",
    };

    private FlToastEntry? Find(long id) => _toasts.Find(entry => entry.Id == id && !entry.Announcement);

    private void Remove(FlToastEntry entry)
    {
        Stop(entry);
        _toasts.Remove(entry);
    }

    private void Start(FlToastEntry entry)
    {
        Stop(entry);
        if (entry.Duration is { } duration && entry.Holds == FlToastHold.None)
        {
            // A timer that has fired may still wait for the lock when its toast is held and released again. The run
            // tells that late call from the one of the timer that counts now.
            object run = new();
            entry.Run = run;
            entry.Timer = time.CreateTimer(Expire, (entry, run), duration, Timeout.InfiniteTimeSpan);
        }
    }

    private static void Stop(FlToastEntry entry)
    {
        entry.Run = null;
        entry.Timer?.Dispose();
        entry.Timer = null;
    }

    private void Expire(object? state)
    {
        (FlToastEntry entry, object run) = ((FlToastEntry, object))state!;
        lock (_gate)
        {
            if (!ReferenceEquals(entry.Run, run))
            {
                return;
            }

            Remove(entry);
        }

        Changed?.Invoke();
    }

    private static void Validate(FlToastMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.Title))
        {
            throw new ArgumentException("A toast needs a Title: it says what happened.", nameof(message));
        }
        if (message.Text is not null && string.IsNullOrWhiteSpace(message.Text))
        {
            throw new ArgumentException("Text must contain text; omit it for a toast of one line.", nameof(message));
        }
        if (message.Tone is FlTone.Accent or FlTone.Pending)
        {
            throw new ArgumentException("A toast has no Accent or Pending tone; use Neutral, Info, Success, Warning or Danger.", nameof(message));
        }
        if (string.IsNullOrWhiteSpace(message.ActionLabel) == message.OnAction.HasDelegate)
        {
            throw new ArgumentException("ActionLabel and OnAction go together: the action needs its words and what it runs.", nameof(message));
        }

        bool endless = message.Duration == Timeout.InfiniteTimeSpan;
        if (message.Duration is { } duration && !endless && duration <= TimeSpan.Zero)
        {
            throw new ArgumentException("Duration must be more than zero, or Timeout.InfiniteTimeSpan for a toast that stays.", nameof(message));
        }
        if (message.Duration > MaxDuration)
        {
            throw new ArgumentException("Duration is longer than a timer can count; use Timeout.InfiniteTimeSpan for a toast that stays.", nameof(message));
        }
        if (message.Tone == FlTone.Danger && message.Duration is not null && !endless)
        {
            throw new ArgumentException("An error stays until it is dismissed; it takes no Duration.", nameof(message));
        }
        if (!message.Dismissible && (endless || message.Tone == FlTone.Danger))
        {
            throw new ArgumentException("A toast that stays needs its close button; leave Dismissible set.", nameof(message));
        }
    }
}
