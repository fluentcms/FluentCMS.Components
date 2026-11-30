using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// One file in a FlFileDropZone. The zone makes one for each file the user chooses, with the browser's file to read from;
// a host makes one for a file it already holds. Status, Progress and Error are the host's to set while it sends the file.
public sealed class FlFile
{
    public FlFile(string id, string name, long size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        Id = id;
        Name = name;
        Size = size;
    }

    public string Id { get; }
    public string Name { get; }
    public long Size { get; }
    public string? ContentType { get; init; }
    public IBrowserFile? BrowserFile { get; init; }
    public FlFileStatus Status { get; set; }
    public double? Progress { get; set; }
    public string? Error { get; set; }
}
