using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// What the links of one navigation share: its state as a rail, and which link the address makes current.
internal sealed class FlNavigationContext(NavigationManager navigation)
{
    private readonly List<FlNavigationLink> _links = [];
    private FlNavigationLink? _current;
    private bool _resolved;

    internal bool Collapsed { get; set; }
    internal EventCallback<bool> CollapsedChanged { get; set; }

    internal event Action? LinksChanged;

    internal FlNavigationLink? Current
    {
        get
        {
            if (!_resolved)
            {
                _current = Resolve();
                _resolved = true;
            }
            return _current;
        }
    }

    internal void Invalidate() => _resolved = false;

    internal void Register(FlNavigationLink link)
    {
        _links.Add(link);
        Changed();
    }

    internal void Unregister(FlNavigationLink link)
    {
        if (_links.Remove(link))
        {
            Changed();
        }
    }

    // Links that already rendered have read the current link, so they render again only if it moved. A link that
    // joins, leaves or changes where it points, or whether it can be current, while a render is under way, can outrank one that was drawn before it.
    internal void Changed()
    {
        bool read = _resolved;
        FlNavigationLink? before = _current;
        Invalidate();
        if (read && !ReferenceEquals(Current, before))
        {
            LinksChanged?.Invoke();
        }
    }

    internal Task RequestExpandAsync() => Collapsed ? CollapsedChanged.InvokeAsync(false) : Task.CompletedTask;

    // Of the links that match the address, the one with the longest path is the current one, so that a link
    // to /content and a link to /content/new are never both current. The first of two equal links wins.
    private FlNavigationLink? Resolve()
    {
        FlNavigationLink? best = null;
        int bestLength = -1;
        foreach (FlNavigationLink link in _links)
        {
            int length = link.CanBeCurrent ? Match(link.Href!, link.Match) : -1;
            if (length > bestLength)
            {
                best = link;
                bestLength = length;
            }
        }
        return best;
    }

    // The length of the path of the link when the address is that path or, for a prefix, below it; otherwise -1.
    // Query and fragment do not count, and a path is only below another across a "/", so /projects-archive is not
    // below /projects.
    private int Match(string href, FlNavigationMatch match)
    {
        Uri target, location;
        try
        {
            target = navigation.ToAbsoluteUri(href);
            location = navigation.ToAbsoluteUri(navigation.Uri);
        }
        catch (UriFormatException)
        {
            return -1;
        }

        if (!string.Equals(target.Scheme, location.Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.Authority, location.Authority, StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        string path = target.AbsolutePath.TrimEnd('/');
        string current = location.AbsolutePath.TrimEnd('/');
        bool same = string.Equals(path, current, StringComparison.OrdinalIgnoreCase);
        bool below = match == FlNavigationMatch.Prefix && current.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase);
        return same || below ? path.Length : -1;
    }
}
