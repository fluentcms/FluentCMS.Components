namespace FluentCMS.Components;

public sealed class FlCheckboxGridItem(string key, string label)
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string? Value { get; init; }

    // Why the box that ticks all has nothing to tick. Without effect while it has, and beside a Value.
    public string? Locked { get; init; }
}
