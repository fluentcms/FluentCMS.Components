namespace FluentCMS.Components;

public sealed class FlCheckboxGridCell(string row, string column)
{
    public string Row { get; } = row;
    public string Column { get; } = column;
    public string? Note { get; init; }
    public string? Locked { get; init; }
    public bool Tickable { get; init; }
    public string? Text { get; init; }
    public string? Invalid { get; init; }

    // What the box posts and what Checked holds: the keys of its row and its column, joined by a colon.
    public string Value => Row + ":" + Column;
}
