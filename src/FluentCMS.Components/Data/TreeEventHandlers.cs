using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.TreeEvents;

// Razor needs both flags to generate the stop-propagation modifier. The component never sets preventDefault.
[EventHandler("onfltreerequest", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers;
