using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.OverlayEvents;

// Razor needs both flags to generate the stop-propagation modifier. No component sets preventDefault.
[EventHandler("onfloverlaytoggle", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers;
