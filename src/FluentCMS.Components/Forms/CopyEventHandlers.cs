using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.CopyEvents;

// Razor needs both flags to generate the stop-propagation modifier. The component never sets either.
[EventHandler("onflcopy", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers;
