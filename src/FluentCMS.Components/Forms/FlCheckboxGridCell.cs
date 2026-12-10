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
    public bool Alone { get; init; }

    // The value of its own of a row, a column or the corner, set by the grid on its copy of a head box.
    internal string? Own { get; init; }

    // What the box posts and what Checked holds: the keys of its row and its column, joined by a colon.
    public string Value => Own ?? Row + ":" + Column;
}
