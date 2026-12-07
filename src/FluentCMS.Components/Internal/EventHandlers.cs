using System.ComponentModel;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.Internal;

// Plumbing for the script's DOM events. Razor ignores an internal handler class, so this one stays public.
// It needs both flags to generate the stop-propagation modifier; no component sets preventDefault.
[EditorBrowsable(EditorBrowsableState.Never)]
[EventHandler("onflcopy", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onfldisclosuretoggle", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onflsortablerequest", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
[EventHandler("onfltreerequest", typeof(ChangeEventArgs), enableStopPropagation: true, enablePreventDefault: true)]
public static class EventHandlers;
