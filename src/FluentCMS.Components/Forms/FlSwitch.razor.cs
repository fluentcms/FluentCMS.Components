using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlSwitch : IFlFieldControl
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool LabelStart { get; set; }
    [Parameter] public bool Required { get; set; }
    [Parameter] public FlIconDefinition? Mark { get; set; }
    [Parameter] public string? MarkText { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private readonly FlFieldBinding _binding;

    public FlSwitch() => _binding = new(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? Name => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? DescriptionId => !string.IsNullOrWhiteSpace(Description) ? $"{_binding.Id}__description" : null;
    private bool DrawsLabel => !_binding.InSingleField && !string.IsNullOrWhiteSpace(Label);

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        string? identity = !string.IsNullOrWhiteSpace(Label) ? Label : !string.IsNullOrWhiteSpace(Description) ? Description : null;
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, identity);
        if (Mark is not null && string.IsNullOrWhiteSpace(MarkText))
        {
            throw new InvalidOperationException("A FlSwitch with a Mark needs a MarkText: the icon alone says nothing to a screen reader.");
        }
        if ((Required || Mark is not null) && !DrawsLabel)
        {
            throw new InvalidOperationException("Required and Mark are drawn in the Label of the switch; for a switch alone in a field, set them on the FlField.");
        }
    }

    protected override bool TryParseValueFromString(string? value, out bool result, [NotNullWhen(false)] out string? validationErrorMessage) =>
        throw new NotSupportedException("FlSwitch binds to Boolean values, not strings.");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _binding.Dispose(Services);
        }
        base.Dispose(disposing);
    }
}
