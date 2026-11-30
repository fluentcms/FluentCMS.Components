using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.SortableEvents;

// Razor needs both flags to generate the stop-propagation modifier. The component never sets preventDefault.
[EventHandler("onflsortablerequest", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers;
