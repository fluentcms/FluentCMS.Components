using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.DisclosureEvents;

[EventHandler("onfldisclosuretoggle", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: false)]
public static class EventHandlers;
