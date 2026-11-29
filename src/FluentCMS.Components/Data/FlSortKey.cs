namespace FluentCMS.Components;

public sealed class FlSortKey(string key, bool descending = false)
{
    public string Key { get; } = key;
    public bool Descending { get; } = descending;
}
