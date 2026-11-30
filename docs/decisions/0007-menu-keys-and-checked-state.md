# 0007. The keys of a menu and who owns its checked state

Status: accepted, 29 November 2026.

## Context

[Record 0003](0003-script-policy.md) lists what the script adds to a menu, and [record 0006](0006-overlay-contract.md) leaves the roving focus and the keys of a menu to `FlMenu`. Two points were open when `FlMenu`, `FlMenuItem` and `FlSplitButton` were built (issue 89).

- **A disabled first item.** The page script of the design system puts focus on the first item of a menu when it opens, and the Columns menu of the design starts with an item that is checked and cannot be changed. Issue 27 noted this as an open point: the script "focuses its first item even when it is disabled". It was an accident of the demo and had to become a rule or go.
- **Checked state.** Record 0003 says that a press on a checkbox or radio item "sets `aria-checked`" in the script. The component also renders `aria-checked`, from a parameter of the host. Two writers of one attribute disagree as soon as the host refuses a change: Blazor sends no change for an attribute whose value it did not change, so the value of the script would stay.

The ARIA Authoring Practices say for a menu that focus goes to the first item when the menu opens, and that a disabled item stays focusable and cannot be activated, so that a reader of the keyboard and of a screen reader can find it and learn that it exists.

## Decision

### Keys

The browser opens the menu from its button (`popovertarget`), places it, closes it on Escape and on a press outside, and gives focus back. The script adds the following, for every element with the class `fl-menu` and the `popover` attribute.

| Where | Key | What happens |
| --- | --- | --- |
| The button | Enter, Space | The browser opens the menu. Focus goes to the first item when the browser reports the opening. |
| The button | Arrow down | The script opens the menu and puts focus on the first item. |
| An item | Arrow down, Arrow up | The next and the previous item, around the ends. |
| An item | Home, End | The first and the last item. |
| An item | A letter or a digit | The next item whose words start with it, around the end. |
| An item | Enter, Space | The item is pressed. Space also presses an item that is a link. |
| An item | Tab, Shift+Tab | The menu closes and focus moves on from the button: forwards to what follows the menu, backwards to what comes before the button. |
| An item | Escape | The browser closes the menu and gives focus back to the button. |

- **The first item takes focus when the menu opens, also when it is disabled.** This is the rule of the Authoring Practices, and it is what the Columns menu needs: its first item says that the Name column is always shown.
- **A disabled item keeps its place under every key.** The arrow keys, Home, End and a typed letter stop on it. It is a `<button>` with `aria-disabled="true"` and not with `disabled`, so that it takes focus. A disabled item that would be a link is rendered as such a button too.
- **A disabled or busy item cannot be activated.** The component renders it with `type="button"`, no `href`, no callback and none of the attributes that act (`command`, `popovertarget`, the `form…` attributes). The script cancels the default action of a press on it and leaves the menu open.
- **Focus stays on an item while the menu is open.** A press on a label, a separator or the padding of the menu does not take focus. A press on an item that leaves the menu open (a choice, a disabled item) puts focus on that item, also where a press gives a button none. If a render replaces the item that had focus and focus falls to the page, the next key of the menu finds an item again.
- **The items of an open menu are not tab stops.** The script sets `tabindex="-1"` on them as the menu opens. The attribute is the script's alone: the component renders none and drops one from the host. Without the script every item is a tab stop, in the order of the page, which puts them right after the button.
- **An action closes the menu.** A press on an item that is not disabled closes the menu at once, and the browser gives focus back to the button. The action then runs: the link is followed, the form is posted, or .NET hears the click. An action that fails says so in the page; the menu does not wait for it.

### Checked state

**Whoever rendered `aria-checked` owns it. The script never writes it.** This replaces the words "it sets `aria-checked`" in the table of record 0003.

- In an interactive mode the owner is the host. `FlMenuItem` with `Checked` is a `menuitemcheckbox`; a press calls `CheckedChanged` with the state that the press asks for. `FlMenuItem` with a `Choice` inside a `FlMenuGroup` is a `menuitemradio`; a press on an item that is not the picked one calls `ValueChanged` of the group with that `Choice`. The component changes nothing itself. The host sets its state, and the next render shows it; a host that leaves its state refuses the change, and the item stays as it was. `@bind-Checked` and `@bind-Value` are the short form of accepting every change.
- The script leaves the menu open after a press on a `menuitemcheckbox` or a `menuitemradio` that is a plain button, so that several choices can be made in one visit.
- In static rendering the owner is the server. A choice is then a link or a submit button, as any item may be: the press asks the server for the new state, and the page that comes back shows it. Such a press leaves the page, so the menu closes as after any action.

### No script, and no .NET in the page

An item with an `Href` is `<a class="fl-menu__item" role="menuitem" href>`. An item with `Type="Submit"` is `<button class="fl-menu__item" type="submit" role="menuitem">` with the `name`, `value` and `form` attributes that the host passes; it posts the form around the menu, or the form that `form` names. Both work with JavaScript off. A form's first submit button is the one that Enter in a field presses, also when it is in a closed menu: a form with fields keeps its own submit button before the menu, or the items name a form without fields. The parameter of a choice is named `Choice` and not `Value` for the posting item's sake: Blazor matches parameters without regard to case, and a parameter `Value` would take the `value` attribute that a submit item posts.

### The split button

`FlSplitButton` renders two native buttons and a `FlMenu`. The action is a button, a submit button or a link, and the component drops a `popovertarget` that the host passes for it, and a `commandfor` that names the menu. The toggle has `popovertarget`, `aria-haspopup="menu"` and its own name (`ToggleLabel`, required), and has no callback, no `href` and no `type="submit"`. So the action cannot open the menu and the toggle cannot run the action, with or without script.

## Consequences

- The open point of issue 27 is settled as a rule, with tests: `MenuTests` in the browser tests press the keys on the Columns menu in the three render modes.
- Record 0003 keeps its list, with one line replaced as said above. The script holds no state of a menu.
- A choice made in an interactive mode waits for .NET before the mark moves. In interactive server mode that is one round trip.
- Not built: a menu inside a menu, Arrow up on the button, and a typed text of more than one letter. The design system has none of them.
- A menu that is drawn in the page, without the `popover` attribute, is a drawing for a documentation page. The script gives it no keys.
- A busy split button disables its toggle, as the design draws it. If the host makes it busy while focus is on the toggle, after a choice in the menu, focus is on a disabled control until the work ends; the next Tab goes on from there.
- The script now gives a button its `aria-expanded` also when it becomes the invoker of a popover later, as a toggle does when its split button stops being disabled or busy. That is a line added to the overlay code of record 0006.
- What a screen reader says for a disabled first item, and for a choice that the host refuses, was not heard. Real Safari was not run; record 0006 holds what is owed there.
