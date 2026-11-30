using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed class FlToastMessage
{
    public required string Title { get; init; }
    public string? Text { get; init; }
    public FlBadgeTone Tone { get; init; }
    public string? ActionLabel { get; init; }
    public EventCallback OnAction { get; init; }
    public TimeSpan? Duration { get; init; }
    public bool Dismissible { get; init; } = true;
}
