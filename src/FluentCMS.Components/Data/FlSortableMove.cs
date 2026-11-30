using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FluentCMS.Components;

// One move of one item: where it was and where it is now, both counted from zero in the list before and after.
public sealed class FlSortableMove(string itemId, int oldIndex, int newIndex)
{
    public string ItemId { get; } = itemId;
    public int OldIndex { get; } = oldIndex;
    public int NewIndex { get; } = newIndex;

    // The value of a move button in static rendering. The id comes last, so it may hold any character.
    internal string Posted => string.Create(CultureInfo.InvariantCulture, $"{OldIndex}:{NewIndex}:{ItemId}");

    public static bool TryParse(string? posted, [NotNullWhen(true)] out FlSortableMove? move)
    {
        move = null;
        string[] parts = posted?.Split(':', 3) ?? [];
        if (parts.Length != 3 || parts[2].Length == 0
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int oldIndex)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int newIndex))
        {
            return false;
        }

        move = new FlSortableMove(parts[2], oldIndex, newIndex);
        return true;
    }

    // Fails for a list that is no longer the one the move was made in: the item is not at its old place, or a place
    // is outside the list. A posted move comes from a page that may be older than the order the host holds.
    public bool TryApply<TItem>(IReadOnlyList<TItem> items, Func<TItem, string> itemId, [NotNullWhen(true)] out IReadOnlyList<TItem>? moved)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(itemId);
        moved = null;
        if (OldIndex < 0 || OldIndex >= items.Count || NewIndex < 0 || NewIndex >= items.Count
            || !string.Equals(itemId(items[OldIndex]), ItemId, StringComparison.Ordinal))
        {
            return false;
        }

        List<TItem> list = [.. items];
        TItem item = list[OldIndex];
        list.RemoveAt(OldIndex);
        list.Insert(NewIndex, item);
        moved = list;
        return true;
    }
}
