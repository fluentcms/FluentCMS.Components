namespace FluentCMS.Components;

// The box of a row or a column that was used. As in a cell, the key of the other axis is empty.
public sealed class FlCheckboxGridTickAll(string row, string column, bool ticked)
{
    public string Row { get; } = row;
    public string Column { get; } = column;
    public bool Ticked { get; } = ticked;
}
