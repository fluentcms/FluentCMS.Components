using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// What the links of one navigation share: its state as a rail, and which link the address makes current.
// The navigation cascades it as a fixed value, so nothing renders a link because the navigation rendered:
// a link hears here of what changes for it.
internal sealed class FlNavigationContext(NavigationManager navigation)
{
    private readonly List<FlNavigationLink> _links = [];
    private FlNavigationLink? _current;
    private int _currentLength = -1;
    // The address in parts, read once for each change of it and not once for each link.
    private (string Scheme, string Authority, string Path)? _location;
    private bool _locationRead;

    internal bool Collapsed { get; private set; }
    internal Func<Task>? Expand { get; set; }
    internal FlNavigationLink? Current => _current;

    // Every link draws the rail: its title, and a group its panel.
    internal void SetCollapsed(bool collapsed)
    {
        if (Collapsed == collapsed)
        {
            return;
        }
        Collapsed = collapsed;
        foreach (FlNavigationLink link in _links.ToArray())
        {
            link.ContextChanged();
        }
    }

    internal void LocationChanged()
    {
        _locationRead = false;
        Resolve();
    }

    // A link that joins is current only if it beats the one that is: the first of two equal links wins.
    internal void Register(FlNavigationLink link)
    {
        _links.Add(link);
        int length = Match(link);
        if (length > _currentLength)
        {
            FlNavigationLink? before = _current;
            _current = link;
            _currentLength = length;
            // The link has not rendered yet, and it tells its own group itself (ChildRegistered).
            Notify(before, null);
        }
    }

    internal void Unregister(FlNavigationLink link)
    {
        if (_links.Remove(link) && ReferenceEquals(link, _current))
        {
            Resolve();
        }
    }

    // A link changed where it points, or whether it can be current.
    internal void Changed() => Resolve();

    // The navigation is going: its links leave one by one and none of them is to be drawn again.
    internal void Close() => _links.Clear();

    internal Task RequestExpandAsync() => Collapsed && Expand is { } expand ? expand() : Task.CompletedTask;

    // Of the links that match the address, the one with the longest path is the current one, so that a link
    // to /content and a link to /content/new are never both current. The first of two equal links wins.
    private void Resolve()
    {
        FlNavigationLink? before = _current;
        _current = null;
        _currentLength = -1;
        foreach (FlNavigationLink link in _links)
        {
            int length = Match(link);
            if (length > _currentLength)
            {
                _current = link;
                _currentLength = length;
            }
        }
        if (!ReferenceEquals(before, _current))
        {
            Notify(before, _current);
        }
    }

    // Only the links that gain or lose the current page, and the groups that hold them, draw anything else.
    private static void Notify(FlNavigationLink? before, FlNavigationLink? after)
    {
        before?.ContextChanged();
        before?.Group?.ContextChanged();
        after?.ContextChanged();
        if (!ReferenceEquals(after?.Group, before?.Group))
        {
            after?.Group?.ContextChanged();
        }
    }

    private (string Scheme, string Authority, string Path)? Location
    {
        get
        {
            if (!_locationRead)
            {
                _locationRead = true;
                try
                {
                    Uri location = navigation.ToAbsoluteUri(navigation.Uri);
                    _location = (location.Scheme, location.Authority, location.AbsolutePath.TrimEnd('/'));
                }
                catch (UriFormatException)
                {
                    _location = null;
                }
            }
            return _location;
        }
    }

    // The length of the path of the link when the address is that path or, for a prefix, below it; otherwise -1.
    // Query and fragment do not count, and a path is only below another across a "/", so /projects-archive is not
    // below /projects.
    private int Match(FlNavigationLink link)
    {
        if (!link.CanBeCurrent || Location is not var (scheme, authority, current))
        {
            return -1;
        }

        Uri target;
        try
        {
            target = navigation.ToAbsoluteUri(link.Href);
        }
        catch (UriFormatException)
        {
            return -1;
        }

        if (!string.Equals(target.Scheme, scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.Authority, authority, StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        string path = target.AbsolutePath.TrimEnd('/');
        bool same = string.Equals(path, current, StringComparison.OrdinalIgnoreCase);
        bool below = link.Match == FlNavigationMatch.Prefix && current.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase);
        return same || below ? path.Length : -1;
    }
}
