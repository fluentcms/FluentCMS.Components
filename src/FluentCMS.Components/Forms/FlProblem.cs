namespace FluentCMS.Components;

public sealed class FlProblem(string text)
{
    public string Text { get; } = text;
    public string? For { get; init; }
}
