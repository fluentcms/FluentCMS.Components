using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed class FlColumn<TRow>(string key, string title, RenderFragment<TRow> cell)
{
    public string Key { get; } = key;
    public string Title { get; } = title;
    public RenderFragment<TRow> Cell { get; } = cell;
    public bool Sortable { get; init; }
    public bool Numeric { get; init; }
    public bool RowHeader { get; init; }
    public bool ActionsColumn { get; init; }
    public bool Choice { get; init; }
}
