const supports = {
  popover: 'popover' in HTMLElement.prototype,
  mixed: 'indeterminate' in HTMLInputElement.prototype,
  steps: 'stepUp' in HTMLInputElement.prototype && 'stepDown' in HTMLInputElement.prototype,
  closedBy: 'closedBy' in HTMLDialogElement.prototype,
};

const mixedAttribute = 'data-fl-indeterminate';
const checkbox = 'input.fl-checkbox__control[type="checkbox"]';
const numberBox = '.fl-number-input';
const number = 'input.fl-number-input__control[type="number"]';
const stepButton = 'button.fl-number-input__step';
const panel = ':is(.fl-popover, .fl-menu)[popover][id]';
const invoker = 'button[popovertarget]:not([popovertargetaction="hide" i])';
const clearButton = '.fl-input > button.fl-input__action[data-fl-clear]';
const revealButton = '.fl-input > button.fl-input__action[data-fl-reveal]';
const railGroup = 'details.fl-navigation__group > summary.fl-navigation__link';
const disclosureState = 'data-fl-disclosure-open';
// A bound disclosure, and a group of a navigation: both keep their state in .NET and hear of each toggle of the page.
const controlledDisclosure = `details:is(.fl-disclosure, .fl-navigation__group)[${disclosureState}]`;
const disclosureEvent = 'fldisclosuretoggle';
// The dialog, the drawer and the command palette are a modal <dialog>; the popover and the menu are a popover.
const overlayDialog = 'dialog:is(.fl-dialog, .fl-drawer, .fl-command-palette)';
const overlay = `${overlayDialog}, :is(.fl-popover, .fl-menu)[popover]`;
const overlayState = 'data-fl-overlay-open';
const controlledOverlay = `:is(${overlay})[${overlayState}]`;
const overlayEvent = 'floverlaytoggle';
const controlled = `${controlledDisclosure}, ${controlledOverlay}`;
const openRequests = new WeakMap();
// The overlays that were asked to open and were not seen to close, each with who opened it.
const openOverlays = new Map();
let overlaySerial = 0;
let openingFromModel = false;
let lastPressed = null;
let pressedAt = 0;
const tableSelector = 'table.fl-table[data-fl-table]';
const tableRow = 'tr[data-fl-table-row]';
const tableCheck = 'input[data-fl-table-check]';
const tablePageCheck = 'input[data-fl-table-page]';
const tableSelection = 'data-fl-table-selection';
const tableChecked = 'data-fl-table-checked';
const tablePositions = new WeakMap();
let focusedTable;
const grid = 'table.fl-checkbox-grid[data-fl-checkbox-grid]';
const gridBox = 'input[data-fl-grid-box]';
const gridAll = 'input[data-fl-grid-all]';
const gridVersion = 'data-fl-checkbox-grid';
const gridChecked = 'data-fl-grid-checked';
const crumb = 'nav.fl-breadcrumb[data-fl-breadcrumb]';
const crumbMore = 'button.fl-breadcrumb__more';
const crumbState = 'data-fl-breadcrumb';
const appShell = '.fl-app-shell';
const shellDrawer = 'dialog.fl-app-shell__drawer';
const shellMenu = '.fl-app-shell__menu';
const shellMain = '.fl-app-shell__main';
const needsSetup = `[${mixedAttribute}], ${numberBox}, ${panel}, ${invoker}, ${tableSelector}, ${grid}, ${controlledDisclosure}, ${crumb}, ${appShell}, ${shellMenu}`;
const afterEnhancedLoad = `${tableSelector}, ${grid}, ${numberBox}, ${invoker}, ${appShell}`;

const visibleRows = table => [...table.querySelectorAll(`:scope > tbody > ${tableRow}`)];
const rowChecks = table => [...table.querySelectorAll(`:scope > tbody > tr > .fl-table__select > .fl-checkbox > ${tableCheck}`)];

function syncTableSelection(table, reconcile = false) {
  const inputs = rowChecks(table);
  if (reconcile) {
    for (const input of inputs) input.checked = input.getAttribute(tableChecked) === 'true';
  }
  // A selection with a title in its header has no checkbox for the page.
  const all = table.querySelector(`:scope > thead > tr > .fl-table__select > .fl-checkbox > ${tablePageCheck}`);
  if (!all) return;
  const selected = inputs.filter(input => input.checked).length;
  all.checked = inputs.length > 0 && selected === inputs.length;
  if (supports.mixed) all.indeterminate = selected > 0 && selected < inputs.length;
  all.parentElement.hidden = false;
}

function onTableChange({ target }) {
  if (!target.matches?.(`${tableCheck}, ${tablePageCheck}`)) return;
  const table = target.closest(tableSelector);
  if (!table) return;
  if (target.matches(tablePageCheck)) {
    for (const input of rowChecks(table)) input.checked = target.checked;
  }
  syncTableSelection(table);
}

// A checkbox grid: a box of a row or a column ticks all the boxes of it that are not locked or ticked alone, and shows
// whether they all, some or none are ticked. Without script these stay hidden and each box is ticked alone.
function gridMembers(table, all) {
  const boxes = all.getAttribute('data-fl-grid-all') === 'column'
    ? table.querySelectorAll(`:scope > tbody > tr > td ${gridBox}[data-fl-grid-column="${CSS.escape(all.getAttribute('data-fl-grid-column'))}"]`)
    : all.closest('tr').querySelectorAll(`:scope > td ${gridBox}`);
  return [...boxes].filter(box => box.getAttribute('aria-disabled') !== 'true' && !box.hasAttribute('data-fl-grid-alone'));
}

function syncGrid(table, reconcile = false) {
  if (reconcile) {
    for (const box of table.querySelectorAll(`${gridBox}[${gridChecked}]`)) box.checked = box.getAttribute(gridChecked) === 'true';
  }
  for (const all of table.querySelectorAll(gridAll)) {
    const boxes = gridMembers(table, all);
    const ticked = boxes.filter(box => box.checked).length;
    all.checked = boxes.length > 0 && ticked === boxes.length;
    if (supports.mixed) all.indeterminate = ticked > 0 && ticked < boxes.length;
    all.parentElement.hidden = false;
  }
}

function onGridChange({ target }) {
  if (!target.matches?.(`${gridBox}, ${gridAll}`)) return;
  const table = target.closest(grid);
  if (!table) return;
  if (target.matches(gridAll)) {
    for (const box of gridMembers(table, target)) box.checked = target.checked;
  }
  syncGrid(table);
}

// A locked box keeps its focus, so that its reason is read, and does not change.
function onGridClick(event) {
  if (event.target.matches?.(`:is(${gridBox}, ${gridAll})[aria-disabled="true"]`) && event.target.closest(grid)) event.preventDefault();
}

function syncTableRows(table, recoverFocus = false) {
  const rows = visibleRows(table);
  const position = tablePositions.get(table) ?? { index: 0 };
  const match = rows.findIndex(row => row.getAttribute('data-fl-table-row') === position.id);
  const index = match < 0 ? Math.min(position.index, rows.length - 1) : match;
  const next = rows[index];
  if (match >= 0) position.index = match;
  for (const row of rows) row.tabIndex = row === next ? 0 : -1;

  if (recoverFocus && focusedTable === table && document.activeElement === document.body) {
    const previous = position.element;
    // Keyed moves may blur a node without removing it. Prefer that control, then its row, then the scroll region.
    if (next && match >= 0 && next.contains(previous)) previous.focus();
    if (document.activeElement === document.body) (next ?? table.parentElement).focus();
  }
}

function onTableFocus({ target }) {
  const table = target.closest?.(tableSelector);
  const row = target.closest?.(tableRow);
  focusedTable = row?.closest(tableSelector) === table ? table : null;
  if (!focusedTable) return;
  const index = visibleRows(table).indexOf(row);
  if (index < 0) {
    focusedTable = null;
    return;
  }
  tablePositions.set(table, { id: row.getAttribute('data-fl-table-row'), index, element: target });
  syncTableRows(table);
}

function onTableBlur({ target, relatedTarget }) {
  const table = focusedTable;
  if (!table || relatedTarget) return;
  const position = tablePositions.get(table);
  if (position?.element !== target) return;
  // A move can blur the old node before the observer sees its removal. Resolve that batch before forgetting it.
  queueMicrotask(() => {
    if (focusedTable !== table || tablePositions.get(table) !== position) return;
    const records = observer.takeRecords();
    if (records.length) onMutations(records);
    if (focusedTable === table && tablePositions.get(table) === position && document.activeElement !== target) focusedTable = null;
  });
}

function onTableKeys(event) {
  const { target, key } = event;
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey || !target.matches?.(tableRow)) return;
  const table = target.closest(tableSelector);
  if (!table) return;
  const rows = visibleRows(table);
  const index = rows.indexOf(target);
  if (index < 0) return;
  switch (key) {
    case 'ArrowUp':
    case 'ArrowDown':
    case 'Home':
    case 'End': {
      const next = key === 'Home' ? rows[0] : key === 'End' ? rows.at(-1) : rows[index + (key === 'ArrowUp' ? -1 : 1)];
      event.preventDefault();
      next?.focus();
      break;
    }
    case ' ': {
      const input = target.querySelector(`:scope > .fl-table__select > .fl-checkbox > ${tableCheck}`);
      if (input && !input.disabled) {
        event.preventDefault();
        input.click();
      }
      break;
    }
  }
}

function syncInvokers(id, open) {
  for (const button of document.querySelectorAll(`${invoker}[popovertarget="${CSS.escape(id)}"]`)) {
    button.setAttribute('aria-expanded', String(open));
  }
}

function onToggle({ target, newState }) {
  if (target.matches?.(panel)) syncInvokers(target.id, newState === 'open');
  // The input of a combobox is the invoker of its list.
  else if (target.matches?.(comboPopover)) comboParts(target.parentElement)?.input.setAttribute('aria-expanded', String(newState === 'open'));
}

function modelIsOpen(state) {
  return state.startsWith('1:');
}

// A state that .NET owns, on a details or on an overlay: the attribute holds the state of the model and the number of
// the last toggle of the page that .NET has answered. The page toggles the element itself and reports each toggle with
// the next number; a render with that number, or a later one, is carried out here, so a host that refuses a toggle wins.
const stateAttribute = target => (target.localName === 'details' ? disclosureState : overlayState);
const isOpen = target => ('open' in target ? target.open : supports.popover && target.matches(':popover-open'));

function setOpen(target, open) {
  if (target.localName === 'details') target.open = open;
  else if (target.localName !== 'dialog' && !supports.popover) return;
  else if (!open) target.localName === 'dialog' ? target.close() : target.hidePopover();
  else {
    openingFromModel = true;
    try {
      if (target.localName === 'dialog') target.showModal();
      else {
        // The first invoker is named, so that the stylesheet places the popover against it as it does after a press.
        const source = target.id ? document.querySelector(`${invoker}[popovertarget="${CSS.escape(target.id)}"]`) : null;
        target.showPopover(source ? { source } : undefined);
      }
    } finally {
      openingFromModel = false;
    }
  }
}

function openRequest(target) {
  let request = openRequests.get(target);
  if (!request) {
    const model = target.getAttribute(stateAttribute(target));
    request = { sequence: Number(model.slice(2)), open: modelIsOpen(model) };
    openRequests.set(target, request);
  }
  return request;
}

function onControlledToggle({ target }) {
  if (!target.matches?.(controlled)) return;
  const request = openRequest(target);
  const open = isOpen(target);
  if (open === request.open) return;
  request.open = open;
  const detail = { sequence: ++request.sequence, open };
  target.dispatchEvent(new CustomEvent(target.localName === 'details' ? disclosureEvent : overlayEvent, { bubbles: true, detail }));
}

function reconcileOpen(targets) {
  const writes = [];
  for (const target of targets) {
    if (!target.isConnected || !target.matches(controlled)) {
      openRequests.delete(target);
      continue;
    }
    const model = target.getAttribute(stateAttribute(target));
    const request = openRequests.get(target) ?? { sequence: Number(model.slice(2)), open: isOpen(target) };
    // Keep a newer request (or a native toggle whose event hasn't been delivered yet).
    if (Number(model.slice(2)) < request.sequence || isOpen(target) !== request.open) continue;
    request.open = modelIsOpen(model);
    openRequests.set(target, request);
    writes.push([target, request.open]);
  }
  // One model render can change multiple group members. Record all decisions before native grouping runs.
  for (const [target, open] of writes) {
    if (isOpen(target) !== open) setOpen(target, open);
  }
}

// Overlays. Opening and closing from an invoker, Esc, the backdrop, light dismissal, the top layer and modality are the
// browser's, and none of it is done again here. The browser also gives focus back to the control that had it. What is
// added is the opener where that falls short: a press that gave the button no focus (WebKit), an opener that is hidden
// or gone by the time the overlay closes, and an overlay that is taken out of the page while it is open.

// The control that was pressed last, or none after a press on no control or after a key. Where a press gives a control
// focus, this is the control that has focus; where it does not (WebKit), it stands in for it. A press inside an overlay
// is not a press on what lies around the overlay.
function onPress({ target }) {
  const control = target.closest?.('button, a[href], input, select, textarea, summary, [tabindex]') ?? null;
  const within = control && target.closest(overlay);
  lastPressed = within && within !== control && control.contains(within) ? null : control;
  pressedAt = ++overlaySerial;
}

function onKeyAfterPress() {
  lastPressed = null;
}

// Before an overlay shows, focus is still where it was. The opener is the invoker that the browser names. An overlay
// that .NET opens was opened by no press on an invoker, so its opener is the control that had focus, or the pressed
// control that focus is around. The openers of the overlay around the opener follow it, for an item of a popover that
// opens a dialog and is hidden when the dialog closes.
function onOverlayOpening({ target, newState, source }) {
  if (newState !== 'open' || !target.matches?.(overlay)) return;
  const active = document.activeElement;
  const outside = element => !!element && !target.contains(element);
  const before = active !== document.body && outside(active) ? active : null;
  const pressed = lastPressed?.isConnected && outside(lastPressed) && (!before || before.contains(lastPressed)) ? lastPressed : null;
  const opener = (openingFromModel ? pressed ?? before ?? source : source ?? before) ?? null;
  const around = opener && openOverlays.get(opener.closest(overlay));
  // An overlay that the model shows again as it closes (a refused close) keeps the opener it had.
  const openers = opener ? [opener, ...(around?.openers ?? [])] : openOverlays.get(target)?.openers ?? [];
  openOverlays.set(target, { before, openers, serial: ++overlaySerial });
}

function takesFocus(element) {
  if (!element.isConnected) return false;
  element.focus({ preventScroll: true });
  return document.activeElement === element;
}

// Runs after the browser has given focus back, and leaves focus alone wherever it is on a control that can be seen:
// that is the opener already, or a place the reader or the host chose.
function returnFocus(target) {
  const state = openOverlays.get(target);
  if (!state) return;
  openOverlays.delete(target);
  const active = document.activeElement;
  const [opener] = state.openers;
  // A control of a closed overlay stays the active element until the browser next renders.
  const lost = !active || active === document.body || !active.checkVisibility() || target.contains(active);
  // A press gives a button no focus in WebKit: focus goes to what is around the button, and comes back to it.
  const aroundOpener = active === state.before && active !== opener && !!opener?.isConnected && active.contains(opener);
  if (!lost && !aroundOpener) return;
  // A control outside the overlay that was pressed while it was open is where the reader went. Where a press gives
  // focus, focus is on it and this is not reached.
  const pressed = pressedAt > state.serial && lastPressed?.isConnected && !target.contains(lastPressed) ? lastPressed : null;
  if (pressed && takesFocus(pressed)) return;
  if (state.openers.some(takesFocus)) return;
  // No opener takes focus: the nearest thing around its place that does, such as a region or the main region.
  let place = state.place ?? (opener?.isConnected ? opener.parentElement : null);
  for (; place?.isConnected && place !== document.body && place !== document.documentElement; place = place.parentElement) {
    if (takesFocus(place)) return;
  }
}

function onOverlayToggle({ target }) {
  if (!target.matches?.(overlay)) return;
  // WebKit hides a popover with no event when a modal dialog opens over it.
  for (const other of [...openOverlays.keys()]) {
    if (other === target || !other.isConnected || isOpen(other)) continue;
    if (other.matches(panel)) syncInvokers(other.id, false);
    onControlledToggle({ target: other });
    returnFocus(other);
  }
  if (!isOpen(target)) returnFocus(target);
}

// The place of an opener that leaves the page while its overlay is open is where focus goes when the overlay closes.
// A place that leaves in its turn hands on to what held it.
function noteRemovedOpeners(parent, removedNodes) {
  for (const state of openOverlays.values()) {
    const gone = state.place ?? state.openers[0];
    if (gone && [...removedNodes].some(node => node.contains(gone))) state.place = parent;
  }
}

// An enhanced navigation writes the server's attributes over a dialog it keeps, and so takes away the open attribute
// that the browser set. That leaves the dialog out of sight and the page behind it inert, in every engine. An overlay
// with a state of .NET is brought to the state in the markup, and keeps the number of its last report, so that a live
// component still tells its next toggle from an old one. Any other dialog is closed, as a new document would have it,
// and so is one of the package that the navigation kept with the classes of the host.
function syncOverlaysAfterEnhancedLoad() {
  for (const target of document.querySelectorAll(controlledOverlay)) {
    const request = openRequest(target);
    request.open = modelIsOpen(target.getAttribute(overlayState));
    if (isOpen(target) !== request.open) setOpen(target, request.open);
  }
  for (const dialog of [...document.querySelectorAll(`${overlayDialog}:modal`), ...openOverlays.keys()]) {
    if (!dialog.matches(overlay)) openOverlays.delete(dialog);
    else if (dialog.open) continue;
    if (!dialog.matches(':modal')) continue;
    dialog.setAttribute('open', '');
    dialog.close();
  }
}

// With no .NET running, the value beside a slider follows the thumb. It is the number the browser posts, so a value
// text rendered for the old value is dropped rather than read out wrong.
const staticSlider = 'input.fl-slider__control[data-fl-static]';
function syncSlider(input) {
  if (!input.matches?.(staticSlider)) return;
  const shown = input.parentElement.querySelector(':scope > .fl-slider__value');
  if (shown) shown.textContent = input.value;
  input.removeAttribute('aria-valuetext');
}

function numericValue(input) {
  return input.value === '' ? null : input.valueAsNumber;
}

function syncSteps(box) {
  const input = box.querySelector(number);
  const [down, up] = box.querySelectorAll(stepButton);
  if (!input || !down || !up) return;

  const locked = input.disabled || input.readOnly || input.step.toLowerCase() === 'any';
  // Let the browser resolve the step grid (including decimal steps and an off-grid max).
  let probe;
  const atLimit = direction => {
    probe ??= input.cloneNode();
    probe.value = input.value;
    probe[direction]();
    return numericValue(probe) === numericValue(input);
  };
  down.toggleAttribute('disabled', locked || (input.min !== '' && atLimit('stepDown')));
  up.toggleAttribute('disabled', locked || (input.max !== '' && atLimit('stepUp')));
}

function onStep({ target }) {
  const button = target.closest?.(stepButton);
  const box = button?.closest(numberBox);
  const input = box?.querySelector(number);
  if (!input || button.disabled || input.matches(':disabled, [readonly]') || input.step.toLowerCase() === 'any') return;

  const [down, up] = box.querySelectorAll(stepButton);
  if (!down || !up) return;
  const before = numericValue(input);
  if (button === down) input.stepDown();
  else if (button === up) input.stepUp();
  if (numericValue(input) !== before) {
    input.dispatchEvent(new Event('input', { bubbles: true }));
    input.dispatchEvent(new Event('change', { bubbles: true }));
  } else {
    syncSteps(box);
  }
}

function syncNumber(input) {
  const box = input.matches?.(number) && input.closest(numberBox);
  if (box) syncSteps(box);
}

// Clear empties the input the way typing would, so a bound value hears the same input and change events.
function onInputAction({ target }) {
  const button = target.closest?.(`${clearButton}, ${revealButton}`);
  const input = button?.parentElement.querySelector(':scope > input.fl-input__control');
  if (!input || button.disabled || input.disabled) return;

  if (button.matches(revealButton)) {
    const show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    button.setAttribute('aria-pressed', String(show));
    return;
  }
  if (input.readOnly) return;
  if (input.value !== '') {
    input.value = '';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    input.dispatchEvent(new Event('change', { bubbles: true }));
  }
  input.focus();
}

// Copy and Secret of a text input and a text area. A secret is hidden while its button is not pressed: the stylesheet
// reads aria-pressed, and with scripting off it shows the value. Copy writes the value to the clipboard and tells
// .NET the result, which an interactive component announces; in a static page nothing can announce it, so the button
// takes the name Copied for a while. A refused clipboard leaves the value shown and selected, to copy by hand.
const valueBox = ':is(.fl-input, .fl-textarea-box)';
const secretButton = `${valueBox} button[data-fl-secret]`;
const copyButton = `${valueBox} button[data-fl-copy]`;
const copyEvent = 'flcopy';
const copyTime = 2000;
const copyTimers = new WeakMap();

function valueControl(button) {
  return button.closest(valueBox)?.querySelector(':scope > :is(input.fl-input__control, textarea.fl-textarea)');
}

function onSecret({ target }) {
  const button = target.closest?.(secretButton);
  if (!button || button.disabled) return;
  button.setAttribute('aria-pressed', String(button.getAttribute('aria-pressed') !== 'true'));
}

async function onCopy({ target }) {
  const button = target.closest?.(copyButton);
  const control = button && valueControl(button);
  if (!control || button.disabled || control.disabled) return;
  let copied = false;
  try {
    await navigator.clipboard.writeText(control.value);
    copied = true;
  } catch {
    // No clipboard here, or the browser refused it.
  }
  if (!button.isConnected) return;
  if (copied) {
    showCopied(button);
  } else {
    const secret = button.parentElement.querySelector(':scope > button[data-fl-secret][aria-pressed="false"]');
    secret?.setAttribute('aria-pressed', 'true');
    control.focus();
    control.select();
  }
  button.dispatchEvent(new CustomEvent(copyEvent, { bubbles: true, detail: copied ? 'copied' : 'refused' }));
}

function showCopied(button) {
  clearTimeout(copyTimers.get(button));
  if (!button.hasAttribute('data-fl-copied')) {
    button.setAttribute('data-fl-copied', button.getAttribute('aria-label') ?? '');
    if (button.dataset.flCopy !== 'announce') button.setAttribute('aria-label', button.dataset.flCopiedText);
  }
  copyTimers.set(button, setTimeout(() => {
    const label = button.getAttribute('data-fl-copied');
    button.removeAttribute('data-fl-copied');
    if (button.dataset.flCopy !== 'announce') button.setAttribute('aria-label', label);
  }, copyTime));
}

// A live text field sends .NET every input event. The text of an unfinished composition is not a value yet, so it is
// held back from Blazor's listener on the document, which is added after this one, and the finished text is sent when
// the composition ends. Where the browser sends its own input after compositionend, the second, equal value changes
// nothing in .NET. A live number field holds back a text the browser cannot read as a number yet ("-", "1e"): its value
// would arrive as a blank, which is a cleared field. The change event still carries it, to show the parsing error.
const liveControl = '[data-fl-live]';
function onLiveInput(event) {
  if ((event.isComposing || event.target.validity?.badInput) && event.target.matches?.(liveControl)) event.stopImmediatePropagation();
}

function onLiveCompositionEnd({ target }) {
  if (!target.matches?.(liveControl)) return;
  setTimeout(() => {
    if (target.isConnected) target.dispatchEvent(new Event('input', { bubbles: true }));
  });
}

// A group opened in a rail has no room for its links, so the navigation becomes the full sidebar on the same markup.
// This is for markup that no component runs: static pages, enhanced navigation, and a prerendered page before it becomes
// interactive. A live rail holds the click back through Blazor (preventDefault) and answers itself, so this runs at the
// window, after Blazor's listener on the document, and leaves a click that is already claimed. Nothing is replaced and
// the details is never prevented from opening here, so the summary keeps focus. A group that is already open stays
// open: the click would close it.
function onRailGroup(event) {
  const summary = event.target.closest?.(railGroup);
  const nav = summary?.closest('.fl-navigation');
  // In a modal drawer the navigation is drawn whole, whatever the sidebar is: a group is an ordinary disclosure there.
  if (event.defaultPrevented || !nav?.matches('.fl-navigation--collapsed') || summary.closest(':modal')) return;
  if (summary.parentElement.open) event.preventDefault();
  nav.classList.remove('fl-navigation--collapsed');
  for (const link of nav.querySelectorAll('.fl-navigation__link[title]')) {
    if (link.title === link.querySelector('.fl-navigation__label')?.textContent) link.removeAttribute('title');
  }
  // A shell around the navigation can follow it.
  nav.dispatchEvent(new CustomEvent('fl-navigation-expand', { bubbles: true }));
}

// The app shell. The drawer and the sidebar are one dialog that is open as a modal below 48rem of the width of the shell;
// the rest of the behaviour is native (invoker commands, closedby, the skip link). What HTML lacks is the width: when the
// shell grows past the breakpoint while the drawer is open it gives up modality, and the control that had focus keeps it.
// The container query measures the content box of the shell, to the fraction; so does this. A change of the root font
// size moves the breakpoint with no resize of the shell, but the container query then hides the menu button, so that
// button is observed too.
function shellIsWide(shell, contentWidth) {
  const style = getComputedStyle(shell);
  const width = contentWidth ?? shell.getBoundingClientRect().width - ['paddingInlineStart', 'paddingInlineEnd', 'borderInlineStartWidth', 'borderInlineEndWidth'].reduce((sum, key) => sum + parseFloat(style[key]), 0);
  return width >= 48 * parseFloat(getComputedStyle(document.documentElement).fontSize);
}

// Where focus goes when the browser has none to give back: the menu button if it shows, else the main region.
// A control that was just hidden is still the active element until the browser next renders and drops it to the page,
// so it counts as no focus here; waiting for that would leave focus on the page until the close event.
function recoverShellFocus(shell) {
  const active = document.activeElement;
  if (active && active !== document.body && active.checkVisibility()) return;
  const menu = shell.querySelector(`:scope > header > ${shellMenu}`);
  (menu?.checkVisibility() ? menu : shell.querySelector(`:scope > ${shellMain}`))?.focus({ preventScroll: true });
}

function releaseDrawer(shell, drawer) {
  const focused = drawer.contains(document.activeElement) ? document.activeElement : null;
  // The drawer becomes the sidebar, so focus in it has not lost its place: the rule for an overlay that closed is not for it.
  openOverlays.delete(drawer);
  drawer.close();
  // The browser sends focus back to the menu button, which is hidden now; the control that had focus is still there.
  if (focused?.isConnected && focused.checkVisibility()) focused.focus({ preventScroll: true });
  else recoverShellFocus(shell);
}

const shellObserver = new ResizeObserver(entries => {
  for (const { target, contentBoxSize } of entries) {
    // A node that an enhanced navigation kept may have stopped being a shell or its menu button.
    const shell = target.matches(appShell) ? target : target.matches(shellMenu) && target.closest(appShell);
    if (!target.isConnected || !shell) {
      shellObserver.unobserve(target);
      continue;
    }
    const drawer = shell.querySelector(`:scope > .fl-app-shell__sidebar > ${shellDrawer}[open]`);
    if (drawer && shellIsWide(shell, shell === target ? contentBoxSize?.[0]?.inlineSize : undefined)) releaseDrawer(shell, drawer);
  }
});

// The drawer closes when a link in it is followed, so that a page that stays (a client navigation) does not keep it open.
function onShellClick(event) {
  const link = event.target.closest?.(`${shellDrawer}[open] a[href]`);
  if (!link || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  if (link.target && link.target !== '_self') return;
  link.closest(shellDrawer).close();
}

// The skip link moves focus itself: where Blazor handles the link (a client or enhanced navigation) it scrolls to the main
// region but does not focus it.
function onSkipLink(event) {
  const link = event.target.closest?.('.fl-app-shell__skip');
  if (!link || event.button !== 0) return;
  document.getElementById(decodeURIComponent(link.hash.slice(1)))?.focus();
}

// A close that left focus on the page itself (a pointer opening in WebKit, a removed opener) is given a place.
function onShellClose({ target }) {
  if (target.matches?.(`.fl-app-shell__sidebar > ${shellDrawer}`)) recoverShellFocus(target.closest(appShell));
}

// A dialog or a drawer that closes only by an action has closedby="none". A browser with no closedby closes it on
// Escape, the default of its cancel event, so the cancel is refused here. The keydown still reaches the page.
function onRequiredCancel(event) {
  if (event.target.matches?.(`${overlayDialog}[closedby="none" i]`)) event.preventDefault();
}

// A navigation that the script expanded in a collapsed shell expands the shell with it.
function onNavigationExpand({ target }) {
  target.closest?.('.fl-app-shell--collapsed')?.classList.remove('fl-app-shell--collapsed');
}
function onReset(event) {
  if (!(event.target instanceof HTMLFormElement)) return;
  // The cancelable reset event precedes the browser's restoration of the form values.
  setTimeout(() => {
    if (!event.defaultPrevented) {
      let tables;
      let grids;
      for (const control of event.target.elements) {
        if (supports.steps) syncNumber(control);
        syncSlider(control);
        const table = control.matches?.(tableCheck) && control.closest(tableSelector);
        if (table) (tables ??= new Set()).add(table);
        const owner = control.matches?.(gridBox) && control.closest(grid);
        if (owner) (grids ??= new Set()).add(owner);
      }
      // .NET hears of no reset: a bound selection goes back to what it holds.
      for (const table of tables ?? []) syncTableSelection(table, table.hasAttribute(tableSelection));
      for (const table of grids ?? []) syncGrid(table, true);
    }
  }, 0);
}

// Tabs. The server renders jump links to panels that are all in the page; this makes them the tabs pattern.
// It owns role, aria-selected, tabindex, hidden and the name of each panel, and reads what the component
// renders: the selected panel's data-fl-selected and, in data-fl-tabs, how many presses .NET has answered.
// A press is shown at once. Once every press it sent has an answer, the selection .NET rendered wins, so a
// host that refused a change gets its tab back, and an answer to an older press never draws an older tab
// over a newer one. When .NET's answer moves the selection while focus is in the list, focus follows it.
const tabset = '.fl-tabs[data-fl-tabs]';
const tabsAttributes = new Set(['data-fl-tabs', 'data-fl-selected', 'aria-disabled', 'aria-controls']);
const tabsState = new WeakMap();

const tabsOf = root => [...root.querySelectorAll(':scope > .fl-tabs__list > .fl-tabs__tab')];
const panelsOf = root => [...root.querySelectorAll(':scope > .fl-tabs__panel')];
const enabledTab = tab => tab.getAttribute('aria-disabled') !== 'true';
const answered = root => Number(root.getAttribute('data-fl-tabs')) || 0;
// With no tab of the value, the first panel, which is the first enabled tab's in the host's order.
const renderedPanel = root =>
  (root.querySelector(':scope > .fl-tabs__panel[data-fl-selected]') ?? root.querySelector(':scope > .fl-tabs__panel'))?.id ?? null;

function tabsetOf(tab) {
  const list = tab?.parentElement;
  const root = list?.parentElement;
  return list?.matches('.fl-tabs__list') && root?.matches(tabset) ? root : null;
}

function drawTabs(root, state) {
  const list = root.querySelector(':scope > .fl-tabs__list');
  if (!list) return;
  const tabs = tabsOf(root);
  const panels = panelsOf(root);
  if (!panels.some(panel => panel.id === state.selected)) state.selected = renderedPanel(root);
  const chosen = tab => state.selected !== null && tab.getAttribute('aria-controls') === state.selected;
  const stop = tabs.find(tab => enabledTab(tab) && chosen(tab)) ?? tabs.find(enabledTab);
  list.setAttribute('role', 'tablist');
  for (const tab of tabs) {
    tab.setAttribute('role', 'tab');
    tab.setAttribute('aria-selected', String(chosen(tab)));
    if (enabledTab(tab)) tab.setAttribute('tabindex', tab === stop ? '0' : '-1');
    else tab.removeAttribute('tabindex');
  }
  for (const panel of panels) {
    const tab = tabs.find(tab => tab.getAttribute('aria-controls') === panel.id);
    panel.setAttribute('role', 'tabpanel');
    if (tab?.id) panel.setAttribute('aria-labelledby', tab.id);
    else panel.removeAttribute('aria-labelledby');
    panel.setAttribute('tabindex', '0');
    panel.hidden = panel.id !== state.selected;
  }
}

function syncTabs(root, fresh = false) {
  let state = tabsState.get(root);
  let adopted = false;
  if (!state || fresh) {
    state = { sent: answered(root), selected: renderedPanel(root) };
    tabsState.set(root, state);
  } else if (answered(root) >= state.sent) {
    state.sent = answered(root);
    state.selected = renderedPanel(root);
    adopted = true;
  }
  drawTabs(root, state);
  const focused = document.activeElement;
  if (adopted && focused?.matches('.fl-tabs__tab') && tabsetOf(focused) === root) {
    tabsOf(root).find(tab => tab.getAttribute('tabindex') === '0' && tab !== focused)?.focus();
  }
}

// A set that became a list of pages keeps its elements; take back what the script gave them.
function unmakeTabs(root) {
  tabsState.delete(root);
  root.querySelector(':scope > .fl-tabs__list')?.removeAttribute('role');
  for (const tab of root.querySelectorAll(':scope > .fl-tabs__list > .fl-tabs__tab')) {
    for (const name of ['role', 'aria-selected', 'tabindex']) {
      if (name !== 'role' || tab.getAttribute('role') === 'tab') tab.removeAttribute(name);
    }
  }
}

// In the capture phase, so that no link handler, Blazor's included, follows the jump link first.
function onTabClick(event) {
  const tab = event.target.closest?.('.fl-tabs__tab');
  const root = tabsetOf(tab);
  if (!root || event.button !== 0 || event.ctrlKey || event.shiftKey || event.altKey || event.metaKey) return;
  event.preventDefault();
  if (!enabledTab(tab)) return;
  // A press on the tab the page shows is no change: it is not counted, and .NET does not hear it, so
  // that each press .NET hears is a change the user saw.
  if (tab.getAttribute('aria-selected') === 'true') {
    event.stopPropagation();
    return;
  }
  if (!tabsState.has(root)) syncTabs(root);
  const state = tabsState.get(root);
  state.sent++;
  state.selected = tab.getAttribute('aria-controls');
  drawTabs(root, state);
}

function onTabKey(event) {
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  const tab = event.target.closest?.('.fl-tabs__tab[role="tab"]');
  const root = tabsetOf(tab);
  if (!root) return;
  const tabs = tabsOf(root).filter(enabledTab);
  const at = tabs.indexOf(tab);
  if (at < 0) return;
  const forward = getComputedStyle(tab.parentElement).direction === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
  const next = {
    [forward]: tabs[(at + 1) % tabs.length],
    [forward === 'ArrowLeft' ? 'ArrowRight' : 'ArrowLeft']: tabs[(at - 1 + tabs.length) % tabs.length],
    Home: tabs[0],
    End: tabs.at(-1),
    ' ': tab,
  }[event.key];
  if (!next) return;
  event.preventDefault();
  next.focus();
  // The press goes through click, so that a pointer and a key take the one path to .NET.
  if (next.getAttribute('aria-selected') !== 'true') next.click();
}

// The summary of a form's problems. A link opens the tab panels and disclosures around its control as a press would, so
// .NET hears each, then focuses the control: Blazor would only scroll to it, and the browser alone puts it at the top of
// the view, above its label. A control that cannot take focus is left to the link.
const problemLink = 'a.fl-problem-summary__link[href*="#"]';

function revealControl(control) {
  const closed = [];
  for (let node = control.parentElement; node; node = node.parentElement) {
    if (node.matches('.fl-tabs__panel[hidden], details:not([open])')) closed.unshift(node);
  }
  for (const part of closed) {
    if (part.matches('details')) part.open = true;
    else tabsOf(part.parentElement).find(tab => tab.getAttribute('aria-controls') === part.id)?.click();
  }
}

// A refused submit fires invalid on each invalid control, in order, and then the browser focuses the first it can. One in
// a hidden panel or a closed details it cannot, so the first is revealed while the events fire, before the browser looks.
let invalidRevealed = false;

function onInvalid({ target }) {
  if (invalidRevealed || !(target instanceof Element)) return;
  invalidRevealed = true;
  setTimeout(() => (invalidRevealed = false), 0);
  revealControl(target);
}

// In the capture phase, before Blazor's listener on the document follows the link.
function onProblemLink(event) {
  const link = event.target.closest?.(problemLink);
  if (!link || event.button !== 0 || event.ctrlKey || event.shiftKey || event.altKey || event.metaKey) return;
  const control = document.getElementById(decodeURIComponent(link.hash.slice(1)));
  if (!control) return;
  revealControl(control);
  control.focus({ preventScroll: true });
  if (document.activeElement !== control) return;
  event.preventDefault();
  (control.closest('.fl-field') ?? control).scrollIntoView({ block: 'nearest' });
}

// Combobox. The component renders the input, the list as a manual popover and every option, and keeps the options,
// the filter and the selection in .NET. This opens and closes the list, moves the active option under the arrow keys
// and keeps focus in the input. A choice goes to .NET as a click on the option, and Backspace as a click on the last
// tag's button, so that a pointer and a key take the one path. The list says in data-fl-query which text it answers:
// after typing, the first option becomes active only once the list is the one for the text in the input.
const combo = '.fl-combobox';
const comboInput = 'input.fl-combobox__input[role="combobox"]';
const comboPopover = '.fl-combobox__popover[popover]';
const comboOption = '.fl-combobox__option[role="option"]';
const comboQuery = 'data-fl-query';
// The inputs whose text the list does not answer yet, with the last arrow key pressed meanwhile.
const comboTyped = new WeakMap();
// The tag buttons that Backspace has pressed since the input took focus. A second Backspace that comes before .NET
// has removed the first tag goes to the tag before it.
const comboAsked = new WeakMap();
let comboQuiet = false;

function comboParts(root) {
  const input = root?.querySelector(`:scope > .fl-combobox__box > .fl-combobox__values > ${comboInput}`);
  const popover = root?.querySelector(`:scope > ${comboPopover}`);
  const list = popover?.querySelector(':scope > .fl-combobox__list');
  return supports.popover && input && list ? { input, popover, list } : null;
}

const comboAnswers = ({ input, list }) => list.getAttribute(comboQuery) === input.value && list.getAttribute('aria-busy') !== 'true';

const comboChoices = list => [...list.querySelectorAll(`${comboOption}:not([aria-disabled="true"])`)];

function comboActivate({ input, list }, option) {
  for (const old of list.querySelectorAll('[data-fl-active]')) {
    if (old !== option) old.removeAttribute('data-fl-active');
  }
  if (option) {
    option.setAttribute('data-fl-active', '');
    input.setAttribute('aria-activedescendant', option.id);
    option.scrollIntoView({ block: 'nearest' });
  } else {
    input.removeAttribute('aria-activedescendant');
  }
}

function comboOpen(parts, open) {
  if (parts.popover.matches(':popover-open') !== open) parts.popover.togglePopover(open);
  if (!open) comboActivate(parts, null);
}

// The list changed, or the text it answers did.
function syncCombo(root) {
  const parts = comboParts(root);
  if (!parts) return;
  const { input, list, popover } = parts;
  if (input.disabled || input.readOnly) {
    comboOpen(parts, false);
    return;
  }
  if (comboTyped.has(input) && comboAnswers(parts)) {
    const key = comboTyped.get(input);
    comboTyped.delete(input);
    const choices = comboChoices(list);
    const moved = document.getElementById(input.getAttribute('aria-activedescendant') ?? '');
    // An input that takes typed text keeps it: no option becomes active until an arrow key moves to one.
    const option = !key ? (input.hasAttribute('data-fl-text') ? null : choices[0])
      : choices.includes(moved) ? moved : key === 'ArrowUp' ? choices.at(-1) : choices[0];
    comboActivate(parts, popover.matches(':popover-open') ? option ?? null : null);
    return;
  }
  const id = input.getAttribute('aria-activedescendant');
  const active = id && document.getElementById(id);
  if (!id) return;
  // An option that was made again under the same id is still the active one.
  comboActivate(parts, active && list.contains(active) && active.getAttribute('aria-disabled') !== 'true' ? active : null);
}

// A press anywhere but in the input would take focus out of it.
function onComboPress(event) {
  const root = event.target.closest?.(combo);
  if (root && !event.target.matches(comboInput) && comboParts(root)) event.preventDefault();
}

function onComboClick({ target }) {
  const parts = comboParts(target.closest?.(combo));
  if (!parts || parts.input.disabled) return;
  const { input, list, popover } = parts;
  const option = target.closest(comboOption);
  if (option) {
    // An option of an older text chooses nothing.
    if (input.readOnly || option.getAttribute('aria-disabled') === 'true' || comboTyped.has(input) && !comboAnswers(parts)) return;
    comboTyped.delete(input);
    if (list.getAttribute('aria-multiselectable') !== 'true') comboOpen(parts, false);
    return;
  }
  if (!target.closest('.fl-combobox__box')) return;
  const action = target.closest('.fl-combobox__action');
  if (!input.readOnly && !target.closest('.fl-combobox__remove, [data-fl-clear]')) {
    comboOpen(parts, !(action && popover.matches(':popover-open')));
  }
  input.focus();
  // While nothing is typed the text is the chosen option, so the next key starts a new text.
  if (!input.readOnly && list.getAttribute(comboQuery) === '') input.select();
}

function onComboInput({ target }) {
  if (comboQuiet || !target.matches?.(comboInput)) return;
  const parts = comboParts(target.closest(combo));
  if (!parts) return;
  comboActivate(parts, null);
  comboTyped.set(target, null);
  comboOpen(parts, true);
  // A text the list already answers gets no new answer to wait for.
  syncCombo(target.closest(combo));
}

function onComboKey(event) {
  const input = event.target;
  // WebKit sends the Enter that ends a composition after it, with this key code.
  if (event.defaultPrevented || event.isComposing || event.keyCode === 229 || event.ctrlKey || event.metaKey || !input.matches?.(comboInput) || input.readOnly) return;
  const root = input.closest(combo);
  const parts = comboParts(root);
  if (!parts) return;
  const open = parts.popover.matches(':popover-open');
  const active = parts.list.querySelector(`${comboOption}[data-fl-active]`);
  if (event.altKey) {
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      comboOpen(parts, true);
    }
    return;
  }
  switch (event.key) {
    case 'ArrowDown':
    case 'ArrowUp': {
      event.preventDefault();
      comboOpen(parts, true);
      // A key pressed before the list answers the text moves once it does.
      if (comboTyped.has(input) && !comboAnswers(parts)) {
        comboTyped.set(input, event.key);
        break;
      }
      comboTyped.delete(input);
      const choices = comboChoices(parts.list);
      const at = choices.indexOf(active);
      const next = event.key === 'ArrowDown' ? (at + 1) % choices.length : (at < 0 ? choices.length : at) - 1;
      comboActivate(parts, choices.at(next) ?? null);
      break;
    }
    case 'Enter':
      // With the list closed, Enter is the form's.
      if (!open) return;
      event.preventDefault();
      if (active) {
        if (active.getAttribute('aria-disabled') !== 'true') active.click();
      } else if (input.hasAttribute('data-fl-text')) {
        comboOpen(parts, false);
      }
      break;
    case 'Escape':
      if (open) {
        comboOpen(parts, false);
      } else if (input.value !== '') {
        input.value = '';
        comboTyped.delete(input);
        comboQuiet = true;
        input.dispatchEvent(new Event('input', { bubbles: true }));
        comboQuiet = false;
      } else {
        return;
      }
      event.preventDefault();
      break;
    case 'Backspace': {
      // A key held down to erase the text stops at the tags.
      if (input.value !== '' || event.repeat) return;
      const asked = comboAsked.get(input) ?? new WeakSet();
      comboAsked.set(input, asked);
      const last = [...root.querySelectorAll(':scope > .fl-combobox__box > .fl-combobox__values > .fl-combobox__tag > .fl-combobox__remove')].findLast(button => !asked.has(button));
      if (last) {
        asked.add(last);
        last.click();
      }
      break;
    }
  }
}

// A press on the list or on a button never takes focus from the input, so a blur is focus going elsewhere.
function onComboBlur({ target }) {
  if (!target.matches?.(comboInput)) return;
  comboAsked.delete(target);
  const parts = comboParts(target.closest(combo));
  if (parts) comboOpen(parts, false);
}

// Command palette. The dialog, Escape, the backdrop and focus back are the browser's and the overlay code's. The
// component renders the input, the list and every option, and keeps the items, the filter and the answers of a search
// in .NET. This adds the shortcut that opens the palette and closes it again, moves the active option under the arrow
// keys, runs it on Enter as a click on the option, and keeps focus in the input. aria-selected on the options and
// aria-activedescendant on the input are the script's: the component renders neither. As in the combobox, the list says
// in data-fl-query which text it answers, and after typing the first option becomes active only once that is the text
// in the input. A palette with no list is the search form of static rendering: there the form is the browser's.
const palette = 'dialog.fl-command-palette';
const paletteInput = 'input.fl-command-palette__input';
const paletteOption = '.fl-command-palette__option[role="option"]';
const paletteShortcut = 'data-fl-shortcut';
const paletteTyped = new WeakMap();

function paletteParts(root) {
  const input = root?.querySelector(`:scope > .fl-command-palette__search > ${paletteInput}`);
  const list = root?.querySelector(':scope > .fl-command-palette__list');
  return input && list ? { input, list } : null;
}

function paletteActivate({ input, list }, option) {
  for (const each of list.querySelectorAll(paletteOption)) each.setAttribute('aria-selected', String(each === option));
  if (option) {
    input.setAttribute('aria-activedescendant', option.id);
    option.scrollIntoView({ block: 'nearest' });
  } else {
    input.removeAttribute('aria-activedescendant');
  }
}

// The palette opens, or its list or the text the list answers changed. The active option stays while it is there;
// the first one takes its place when the list is the one for the text in the input.
function syncPalette(root, open = root.open) {
  const parts = paletteParts(root);
  if (!parts || !open) return;
  const { input, list } = parts;
  const answered = list.getAttribute(comboQuery) === input.value && list.getAttribute('aria-busy') !== 'true';
  const id = input.getAttribute('aria-activedescendant');
  const active = id && !paletteTyped.has(input) ? document.getElementById(id) : null;
  const kept = active && list.contains(active) && active.getAttribute('aria-disabled') !== 'true' ? active : null;
  const choices = [...list.querySelectorAll(`${paletteOption}:not([aria-disabled="true"])`)];
  const at = paletteTyped.get(input) === 'ArrowUp' ? -1 : 0;
  if (answered) paletteTyped.delete(input);
  paletteActivate(parts, kept ?? (answered ? choices.at(at) : null));
}

function onPaletteOpening({ target, newState }) {
  if (newState === 'open' && target.matches?.(palette)) syncPalette(target, true);
}

function onPaletteToggle({ target }) {
  if (!target.matches?.(palette) || target.open) return;
  const parts = paletteParts(target);
  if (!parts) return;
  paletteTyped.delete(parts.input);
  paletteActivate(parts, null);
}

// A press anywhere but in the input would take focus out of it.
function onPalettePress(event) {
  const root = event.target.closest?.(palette);
  if (root && !event.target.closest(paletteInput) && paletteParts(root)) event.preventDefault();
}

// A result of an older text runs nothing and is not followed.
function onPaletteClick(event) {
  const parts = paletteParts(event.target.closest?.(palette));
  if (parts && paletteTyped.has(parts.input) && event.target.closest(paletteOption)) event.preventDefault();
}

function onPaletteInput({ target }) {
  if (!target.matches?.(paletteInput)) return;
  const root = target.closest(palette);
  if (!paletteParts(root)) return;
  paletteTyped.set(target, null);
  syncPalette(root);
}

// Control and Meta are one modifier here: the Control key, and the Command key of a Mac.
function shortcutPressed(shortcuts, event) {
  return shortcuts.trim().split(/\s+/).some(shortcut => {
    const keys = shortcut.toLowerCase().split('+');
    const key = keys.pop();
    const command = keys.includes('control') || keys.includes('meta');
    const alt = keys.includes('alt');
    // A key with no modifier is text while it is typed into a field.
    if (!command && !alt && event.target.closest?.('input, textarea, select, [contenteditable]')) return false;
    const typed = event.key.toLowerCase();
    // A layout with no Latin letters types another character for the key; the place of the key then stands for the letter.
    return (typed === key || (typed.length === 1 && typed > '\u007f' && event.code.toLowerCase() === `key${key}`))
      && (event.ctrlKey || event.metaKey) === command && event.altKey === alt && event.shiftKey === keys.includes('shift');
  });
}

// One listener serves every palette on every page: a palette is found by its attribute when the key is pressed, so a
// navigation adds nothing and leaves nothing behind. A palette does not open over another modal dialog, which holds a
// question that is not answered yet.
function onPaletteShortcut(event) {
  if (event.defaultPrevented || event.repeat || event.isComposing || typeof event.key !== 'string') return;
  for (const root of document.querySelectorAll(`${palette}[${paletteShortcut}]`)) {
    if (!shortcutPressed(root.getAttribute(paletteShortcut), event)) continue;
    event.preventDefault();
    if (root.open) root.close();
    else if (!document.querySelector('dialog:modal')) root.showModal();
    return;
  }
}

function onPaletteKey(event) {
  const input = event.target;
  // WebKit sends the Enter that ends a composition after it, with this key code.
  if (event.defaultPrevented || event.isComposing || event.keyCode === 229 || event.ctrlKey || event.metaKey || event.altKey || !input.matches?.(paletteInput)) return;
  const parts = paletteParts(input.closest(palette));
  if (!parts) return;
  const active = parts.list.querySelector(`${paletteOption}[aria-selected="true"]`);
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault();
    if (paletteTyped.has(input)) {
      paletteTyped.set(input, event.key);
      return;
    }
    const choices = [...parts.list.querySelectorAll(`${paletteOption}:not([aria-disabled="true"])`)];
    const at = choices.indexOf(active);
    const next = event.key === 'ArrowDown' ? (at + 1) % choices.length : (at < 0 ? choices.length : at) - 1;
    paletteActivate(parts, choices.at(next) ?? null);
  } else if (event.key === 'Enter') {
    // Before the list answers the text there is no active option, and Enter runs nothing. A key that is held runs once.
    event.preventDefault();
    if (!event.repeat && active?.getAttribute('aria-disabled') !== 'true') active?.click();
  }
}

// Sortable list. .NET owns the order, the item that is lifted and what the status says, and the two buttons of an item
// are plain buttons that it hears. This turns the rest into requests, each of which names what is wanted of one item:
// the arrow keys and Escape on a lifted handle; focus on another control or a press elsewhere while an item is lifted,
// which drops it; and the path of a pointer that drags a handle, as the place the item would have. The dragged item
// follows the pointer here. A render that moves an item takes focus from the button in it, since the browser drops the
// focus of a node that is moved; focus is put back on the button that was focused or pressed last, or on the other one
// of the pair where that one is now disabled. An action of the host that takes its item away, such as Remove, leaves
// focus on the same action of the item now in that place, or of the last item.
const sortable = 'ol.fl-sortable-list[data-fl-sortable]';
const sortItem = 'li.fl-sortable-list__item';
const sortHandle = 'button.fl-sortable-list__handle';
const sortEvent = 'flsortablerequest';
const sortId = 'data-fl-sortable-item';
const sortMove = 'data-fl-sortable-move';
const sortLifted = `${sortable} > ${sortItem} > ${sortHandle}[aria-pressed="true"]`;
const sortThreshold = 4;
let sortFocus = null;
let sortDrag = null;
// The handle whose click after a drag is the end of the drag, not a press of the handle.
let sortClick = null;
// The handle that was pressed to lift its item, until .NET has said that it is lifted: the keys that follow the press
// at once are the item's already, and .NET hears them after the press.
let sortAsked = null;

function requestSort(item, action, to) {
  const detail = `${action}:${to === undefined ? '' : `${to}:`}${item.getAttribute(sortId)}`;
  item.dispatchEvent(new CustomEvent(sortEvent, { bubbles: true, detail }));
}

const sortItems = list => [...list.children].filter(each => each.matches(sortItem));
const sortActions = item => [...item.querySelectorAll(`:scope > .fl-sortable-list__actions button:not([${sortMove}])`)];

// The handle, a move button or an action of the host that a control is, as the item and the part, so that it is found
// again after a render has made, moved or removed it.
function sortPart(control) {
  const item = control?.closest(`${sortable} > ${sortItem}`);
  if (!item) return null;
  const list = item.parentElement;
  const id = item.getAttribute(sortId);
  if (control.matches(sortHandle) && control.parentElement === item) return { list, id, part: 'handle' };
  if (control.closest('.fl-sortable-list__actions')?.parentElement !== item) return null;
  const move = control.getAttribute(sortMove);
  return move ? { list, id, part: move } : { list, id, part: 'action', at: sortActions(item).indexOf(control), place: sortItems(list).indexOf(item) };
}

function onSortFocus({ target }) {
  sortFocus = sortPart(target instanceof Element ? target : null);
  // Focus on another control, by Tab or because a dialog opened, puts a lifted item down where it is.
  const held = document.querySelector(sortLifted) ?? sortAsked;
  if (held?.isConnected && held !== target) requestSort(held.parentElement, 'drop');
  if (target !== sortAsked) sortAsked = null;
}

function restoreSortFocus() {
  const focus = sortFocus;
  if (!focus?.list.isConnected) {
    sortFocus = null;
    return;
  }
  const active = document.activeElement;
  if (active && active !== document.body && active.isConnected && !active.disabled) return;
  const item = [...focus.list.children].find(each => each.getAttribute(sortId) === focus.id);
  if (focus.part === 'action') {
    const items = sortItems(focus.list);
    const next = item ?? items[Math.min(focus.place, items.length - 1)];
    const wanted = next ? sortActions(next)[focus.at] : null;
    if (wanted && !wanted.disabled) wanted.focus();
    return;
  }
  if (!item) return;
  const buttons = [...item.querySelectorAll(`:scope > .fl-sortable-list__actions > [${sortMove}]`)];
  const wanted = focus.part === 'handle' ? item.querySelector(`:scope > ${sortHandle}`) : buttons[focus.part === 'up' ? 0 : 1];
  // The browser scrolls to it if the move took it out of view.
  (wanted && !wanted.disabled ? wanted : buttons.find(button => !button.disabled))?.focus();
}

function onSortKey(event) {
  if (event.key === 'Escape' && sortDrag?.moving) {
    event.preventDefault();
    endSortDrag('cancel');
    return;
  }
  const handle = event.target.closest?.(`${sortable} > ${sortItem} > ${sortHandle}`);
  if (!handle || event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey) return;
  // Space presses the handle when it goes down, as Enter does. The browser presses it when the key comes up, and a
  // render that moves the item before then takes focus from the handle and the press with it.
  if (event.key === ' ') {
    event.preventDefault();
    if (!event.repeat) handle.click();
    return;
  }
  if (handle.getAttribute('aria-pressed') === 'true') sortAsked = null;
  else if (handle !== sortAsked) return;
  const action = { ArrowUp: 'up', ArrowDown: 'down', Escape: 'cancel' }[event.key];
  if (!action) return;
  if (action === 'cancel') sortAsked = null;
  // Escape is the item's here, not that of a dialog around the list.
  event.preventDefault();
  requestSort(handle.parentElement, action);
}

function onSortPointerDown(event) {
  sortClick = null;
  sortAsked = null;
  // A press gives a button no focus in every browser, and a press on no control takes focus to the page: either way
  // the control that was pressed, or none, is the one a render gives focus back to.
  sortFocus = sortPart(event.target.closest?.('button') ?? null);
  const handle = event.target.closest?.(`${sortable} > ${sortItem} > ${sortHandle}`);
  const lifted = document.querySelector(sortLifted);
  if (lifted && lifted !== handle) requestSort(lifted.parentElement, 'drop');
  if (!handle || handle.disabled || event.button !== 0 || !event.isPrimary) return;
  const item = handle.parentElement;
  sortDrag = { list: item.parentElement, item, handle, pointer: event.pointerId, start: event.clientY, y: event.clientY, grip: event.clientY - item.getBoundingClientRect().top, to: -1, moving: false };
}

// The item follows the pointer from the place it has in the list, and the place it would drop at is the number of
// items whose middle the pointer has passed.
function placeSortDrag() {
  const drag = sortDrag;
  if (!drag?.moving) return;
  if (!drag.item.isConnected) {
    sortDrag = null;
    return;
  }
  drag.item.style.translate = '';
  drag.item.style.translate = `0 ${drag.y - drag.grip - drag.item.getBoundingClientRect().top}px`;
  const others = [...drag.list.querySelectorAll(`:scope > ${sortItem}`)].filter(each => each !== drag.item);
  const to = others.filter(each => {
    const box = each.getBoundingClientRect();
    return box.top + box.height / 2 < drag.y;
  }).length;
  if (to !== drag.to) {
    drag.to = to;
    requestSort(drag.item, 'to', to);
  }
}

function onSortPointerMove(event) {
  const drag = sortDrag;
  if (!drag || event.pointerId !== drag.pointer) return;
  drag.y = event.clientY;
  if (!drag.moving) {
    if (Math.abs(drag.y - drag.start) < sortThreshold) return;
    drag.moving = true;
    drag.handle.setPointerCapture(drag.pointer);
    requestSort(drag.item, 'grab');
  }
  placeSortDrag();
}

function endSortDrag(action) {
  const drag = sortDrag;
  sortDrag = null;
  if (!drag?.moving) return;
  drag.item.style.translate = '';
  if (drag.handle.hasPointerCapture(drag.pointer)) drag.handle.releasePointerCapture(drag.pointer);
  sortClick = drag.handle;
  if (drag.item.isConnected) requestSort(drag.item, action);
}

function onSortPointerEnd(event) {
  if (sortDrag && event.pointerId === sortDrag.pointer) endSortDrag(event.type === 'pointerup' ? 'drop' : 'cancel');
  // The click of a release comes in the same task; after it a press of the handle is a press again.
  if (sortClick) setTimeout(() => (sortClick = null));
}

function onSortClick(event) {
  if (sortClick?.contains(event.target)) {
    sortClick = null;
    event.preventDefault();
    event.stopPropagation();
    return;
  }
  const handle = event.target.closest?.(`${sortable} > ${sortItem} > ${sortHandle}`);
  sortAsked = handle?.getAttribute('aria-pressed') === 'false' ? handle : null;
  // Where a press gives a button no focus, the keys of the item it lifted would go elsewhere.
  if (sortAsked && document.activeElement !== handle) handle.focus({ preventScroll: true });
}

// Tree. In an interactive mode the component renders the tree pattern, and .NET owns every state in it: what is open,
// selected, current, disabled or loading. This gives the items their roving tabindex, moves focus with the keys at once,
// and asks .NET for each change of state with one event that names what is wanted ("expand", never "toggle"), so a key
// pressed twice before the answer asks twice for the same thing. A row that is a link is followed by the browser.
// When a render takes away the item that has focus (its branch closed, the items were refreshed), focus goes to the
// nearest item above it that is still there. The static form, a list of links with no role, is left alone.
const treeSelector = 'ul.fl-tree[data-fl-tree]';
const treeItem = 'li.fl-tree__item[role="treeitem"]';
const treeEvent = 'fltreerequest';
const treeStops = new WeakMap();
const changedTrees = new Set();
let treeFocus = null;

const treeOf = item => item?.closest(treeSelector) ?? null;
const treeItems = tree => [...tree.querySelectorAll(treeItem)];
const treeParent = item => item.parentElement.closest(treeItem);

function requestTree(item, action, id = item.getAttribute('data-fl-tree-item')) {
  if (id !== null) item.dispatchEvent(new CustomEvent(treeEvent, { bubbles: true, detail: `${action}:${id}` }));
}

// The item focus had, or the nearest one above it, by node and then by id: a refresh may have made the same item again.
function treeFocusTarget(tree, trail) {
  for (const [node, id] of trail) {
    if (node.isConnected && treeOf(node) === tree) return node;
    const again = id === null ? null : tree.querySelector(`${treeItem}[data-fl-tree-item="${CSS.escape(id)}"]`);
    if (again) return again;
  }
  return null;
}

function syncTree(tree) {
  const items = treeItems(tree);
  const focus = treeFocus?.tree === tree ? treeFocus : null;
  const lost = focus && (!document.activeElement || document.activeElement === document.body);
  let stop = treeStops.get(tree);
  if (!stop?.isConnected || treeOf(stop) !== tree) {
    stop = (focus && treeFocusTarget(tree, focus.trail))
      ?? tree.querySelector(`${treeItem}[aria-selected="true"]`) ?? tree.querySelector(`${treeItem}[aria-current]`) ?? items[0] ?? null;
    if (stop) treeStops.set(tree, stop);
    else treeStops.delete(tree);
  }
  for (const item of items) {
    const value = item === stop ? '0' : '-1';
    if (item.getAttribute('tabindex') !== value) item.setAttribute('tabindex', value);
  }
  // The item is the stop; its link is reached through it.
  for (const link of tree.querySelectorAll('a.fl-tree__row:not([tabindex="-1"])')) link.setAttribute('tabindex', '-1');
  if (lost) (treeFocusTarget(tree, focus.trail) ?? stop)?.focus();
}

function noteTreeChange(target, addedNodes) {
  const tree = target.closest?.(treeSelector);
  if (tree) changedTrees.add(tree);
  for (const node of addedNodes) visit(node, treeSelector, added => changedTrees.add(added));
}

function flushTrees() {
  if (treeFocus && !treeFocus.tree.isConnected) treeFocus = null;
  for (const tree of changedTrees) {
    if (tree.isConnected) syncTree(tree);
  }
  changedTrees.clear();
}

function onTreeFocusIn({ target }) {
  const item = target.closest?.(treeItem);
  const tree = treeOf(item);
  if (!tree) {
    treeFocus = null;
    return;
  }
  // A press can leave focus on the link of a row. The item is what the keys answer, so it takes the focus, with no
  // scroll: the page must not move under a pointer that is still down.
  if (target !== item && target.matches('a.fl-tree__row')) {
    item.focus({ preventScroll: true });
    return;
  }
  const trail = [];
  for (let node = item; node && treeOf(node) === tree; node = treeParent(node)) trail.push([node, node.getAttribute('data-fl-tree-item')]);
  treeFocus = { tree, target, trail };
  if (treeStops.get(tree) !== item) {
    treeStops.set(tree, item);
    syncTree(tree);
  }
}

function onTreeFocusOut({ target, relatedTarget }) {
  const focus = treeFocus;
  if (!focus || relatedTarget || focus.target !== target) return;
  // A render that removes the item may blur it before the observer hears of it. Let that render be answered first;
  // what is left is a user who put focus on the page itself, which a later render must not take back.
  queueMicrotask(() => {
    if (treeFocus !== focus) return;
    const records = observer.takeRecords();
    if (records.length) onMutations(records);
    if (treeFocus === focus && document.activeElement !== target) treeFocus = null;
  });
}

function activateTreeItem(item) {
  if (item.hasAttribute('data-fl-tree-retry')) requestTree(item, 'retry', item.getAttribute('data-fl-tree-retry'));
  else if (item.getAttribute('aria-disabled') === 'true') return;
  else if (item.hasAttribute('aria-selected')) requestTree(item, 'select');
  else item.querySelector(':scope > a.fl-tree__row[href]')?.click();
}

// In the capture phase, so that a press on the toggle of a link row is not followed by any link handler, Blazor's included.
function onTreeClick(event) {
  const row = event.target.closest?.('.fl-tree__row');
  const item = row?.parentElement;
  if (!item?.matches(treeItem) || !treeOf(item) || event.button !== 0) return;
  if (event.target.closest('.fl-tree__toggle')) {
    event.preventDefault();
    requestTree(item, item.getAttribute('aria-expanded') === 'true' ? 'collapse' : 'expand');
  } else if (event.ctrlKey || event.shiftKey || event.altKey || event.metaKey) {
    return;
  } else if (!row.matches('a[href]')) {
    activateTreeItem(item);
  }
  item.focus({ preventScroll: true });
}

function onTreeKey(event) {
  const item = event.target;
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || !item.matches?.(treeItem)) return;
  const tree = treeOf(item);
  if (!tree) return;
  const items = treeItems(tree);
  const at = items.indexOf(item);
  const expanded = item.getAttribute('aria-expanded');
  const rtl = getComputedStyle(tree).direction === 'rtl';
  const key = rtl ? ({ ArrowLeft: 'ArrowRight', ArrowRight: 'ArrowLeft' }[event.key] ?? event.key) : event.key;
  if (event.shiftKey && key.length !== 1) return;
  let next;
  switch (key) {
    case 'ArrowDown': next = items[at + 1]; break;
    case 'ArrowUp': next = items[at - 1]; break;
    case 'Home': next = items[0]; break;
    case 'End': next = items.at(-1); break;
    case 'ArrowRight':
      if (expanded === 'false') requestTree(item, 'expand');
      else if (expanded === 'true') next = item.querySelector(`:scope > .fl-tree__group > ${treeItem}`);
      break;
    case 'ArrowLeft':
      if (expanded === 'true') requestTree(item, 'collapse');
      else next = treeParent(item);
      break;
    case 'Enter':
    case ' ':
      activateTreeItem(item);
      break;
    case '*':
      for (const sibling of item.parentElement.querySelectorAll(`:scope > ${treeItem}[aria-expanded="false"]`)) requestTree(sibling, 'expand');
      break;
    default: {
      // A character goes to the next item in view whose text starts with it.
      if (key.length !== 1) return;
      const starts = other => other.querySelector(':scope > .fl-tree__row > .fl-tree__label')?.textContent.trim().toLocaleLowerCase().startsWith(key.toLocaleLowerCase());
      next = [...items.slice(at + 1), ...items.slice(0, at)].find(starts);
      if (!next) return;
    }
  }
  event.preventDefault();
  next?.focus();
}

let treeRegistered = false;
function registerTreeEvent(blazor) {
  if (treeRegistered) return;
  treeRegistered = true;
  blazor.registerCustomEventType(treeEvent, { createEventArgs: event => ({ value: event.detail }) });
}

// Menu. The browser opens the popover from its button, places it, closes it on Escape and on a press outside, and gives
// focus back; the overlay code above adds the opener where that falls short. This adds the keys of the menu pattern,
// which HTML does not have: focus on the first item when the menu opens, the arrow keys, Home, End and a typed letter
// between the items, Arrow down on the button, Tab that closes and moves on, and the close after an action. The first
// item takes focus also when it is disabled, and a disabled item keeps its place under every key, so that it can be
// found; nothing here acts on it. The items of an open menu leave the tab order: their tabindex is the script's, and
// the component renders none. No state is kept here. A menuitemcheckbox or menuitemradio that is a plain button is
// changed by whoever rendered its aria-checked, and the menu stays open for the next choice; an item that goes
// somewhere or posts its form closes the menu, as any action does. While a menu is open the keys need an item in
// focus, so a press inside the menu never takes focus from the items.
const menu = '.fl-menu[popover]';
const menuItem = '.fl-menu__item';
const menuItems = root => [...root.querySelectorAll(menuItem)];
const menuItemText = item => (item.querySelector(':scope > .fl-menu__text') ?? item).textContent.trim().toLocaleLowerCase();

function onMenuOpening({ target, newState }) {
  if (newState !== 'open' || !target.matches?.(menu)) return;
  for (const item of menuItems(target)) item.tabIndex = -1;
}

function onMenuOpened({ target, newState }) {
  if (newState !== 'open' || !target.matches?.(menu) || !target.matches(':popover-open') || target.contains(document.activeElement)) return;
  menuItems(target)[0]?.focus();
}

// A press on a label, a separator or the padding of a menu would take focus from the item that has it.
function onMenuPress(event) {
  if (event.target.closest?.(menu) && !event.target.closest(menuItem)) event.preventDefault();
}

function onMenuKey(event) {
  const { target, key } = event;
  if (event.defaultPrevented || event.isComposing || event.altKey || event.ctrlKey || event.metaKey || !target.matches) return;
  // An item that opens a popover of its own is still an item: only the button of a menu opens one with this key.
  const opens = key === 'ArrowDown' && !event.shiftKey && target.matches(invoker) ? target.popoverTargetElement : null;
  if (opens?.matches(menu)) {
    event.preventDefault();
    if (!opens.matches(':popover-open')) opens.showPopover({ source: target });
    menuItems(opens)[0]?.focus();
    return;
  }
  // Focus that fell to the page while a menu is open, because a render replaced the item that had it, is still the
  // menu's: the next key finds an item again.
  const lost = target === document.body;
  const root = lost ? [...document.querySelectorAll(`${menu}:popover-open`)].at(-1) : target.closest(menu);
  const items = root ? menuItems(root) : [];
  const at = items.indexOf(target.closest(menuItem));
  if ((at < 0 && !(lost && items.length)) || (event.shiftKey && key.length !== 1 && key !== 'Tab')) return;
  let next;
  switch (key) {
    case 'ArrowDown': next = items[(at + 1) % items.length]; break;
    case 'ArrowUp': next = items.at(at < 0 ? -1 : at - 1); break;
    case 'Home': next = items[0]; break;
    case 'End': next = items.at(-1); break;
    case 'Tab': {
      // The key is not held back. Focus is put on the button first, and no item is a tab stop, so the browser goes on
      // to what follows the menu, or with Shift to what comes before the button.
      for (const item of items) item.tabIndex = -1;
      const opener = openOverlays.get(root)?.openers[0];
      if (opener?.isConnected) opener.focus({ preventScroll: true });
      root.hidePopover();
      return;
    }
    case ' ':
      // Space presses a button and not a link.
      if (target.localName === 'a') {
        event.preventDefault();
        target.click();
      }
      return;
    default: {
      if (key.length !== 1) return;
      const letter = key.toLocaleLowerCase();
      next = [...items.slice(at + 1), ...items.slice(0, at)].find(item => menuItemText(item).startsWith(letter));
      if (!next) return;
    }
  }
  event.preventDefault();
  next.focus();
}

function onMenuClick(event) {
  const item = event.target.closest?.(menuItem);
  const root = item?.closest(menu);
  if (!root) return;
  const role = item.getAttribute('role');
  const disabled = item.getAttribute('aria-disabled') === 'true';
  if (disabled) event.preventDefault();
  if (disabled || ((role === 'menuitemcheckbox' || role === 'menuitemradio') && item.matches('button[type="button"]'))) {
    // The menu stays open, and the pressed item is where the keys go on from, also where a press gives it no focus.
    if (document.activeElement !== item) item.focus({ preventScroll: true });
    return;
  }
  if (root.matches(':popover-open')) root.hidePopover();
}

// Toast region. FlToastRegion renders the region as a manual popover inside an element that keeps its place in the
// page; .NET owns the toasts, their actions and their time. This shows the region and keeps it shown, so that it lies
// in the top layer and its two live regions are in the page before a toast arrives. A modal dialog makes everything
// outside it inert, a popover in the top layer too. So while one is open the region is moved into the dialog that is
// on top, where a toast can be read, pressed and reached with Tab, and it goes back when that dialog closes or leaves
// the page. Showing it after the dialog has opened also draws it over the dialog. Only the region moves: the element
// around it stays where Blazor rendered it, so what Blazor inserts or removes beside it keeps its place. When a toast
// that held focus leaves, focus goes back to the control that had it before, if that control still takes it.
const toastRegion = '.fl-toast-region[popover]';
const toastHome = '.fl-toast-region-home';
const toastHomes = new Map();
// The modal dialogs that are open, in the order they opened.
const modalDialogs = new Set();
let toastFocus = null;
let beforeToast = null;

function topModalDialog() {
  let top = null;
  for (const dialog of modalDialogs) {
    if (dialog.isConnected && dialog.matches(':modal')) top = dialog;
    else modalDialogs.delete(dialog);
  }
  return top;
}

function placeToastRegion(region, top = topModalDialog()) {
  let home = toastHomes.get(region);
  if (!home) {
    home = region.parentElement;
    if (!home?.matches(toastHome)) return;
    toastHomes.set(region, home);
  }
  // The component is gone. A region that is away in a dialog goes with it.
  if (!home.isConnected) {
    toastHomes.delete(region);
    region.remove();
    return;
  }
  const place = top ?? home;
  // A move takes the region out of the top layer, so it is shown again, over what opened before it.
  if (region.parentElement !== place) place.append(region);
  if (!region.matches(':popover-open')) region.showPopover();
}

// Also with no region on the page, so that a dialog that left the page while open is forgotten.
function syncToasts() {
  const top = topModalDialog();
  for (const region of [...toastHomes.keys()]) placeToastRegion(region, top);
}

// The toast that held focus has left the page, and focus fell to the page with it.
function returnToastFocus() {
  if (!toastFocus || toastFocus.isConnected) return;
  toastFocus = null;
  const active = document.activeElement;
  if ((!active || active === document.body) && beforeToast) takesFocus(beforeToast);
}

function onDialogToggle({ target }) {
  if (target.localName !== 'dialog') return;
  if (target.matches(':modal')) modalDialogs.add(target);
  else modalDialogs.delete(target);
  syncToasts();
}

function onToastFocus({ target }) {
  if (target.closest?.(toastRegion)) toastFocus = target;
  else {
    toastFocus = null;
    beforeToast = target;
  }
}

// File drop zone. The file input lies over the area, so a click, a key and a drop reach it and the browser takes the
// files: nothing here reads, sends or refuses a file. The area carries data-fl-dragover while files are held over it,
// since no selector tells a drag. The component retires its input for a new one after each choice, and takes a file out
// of the list when it is removed. Where that takes away the element that had focus, focus goes to the file that is now
// in its place in the list, or to the input. A zone may have the host's button in place of its area: a click in that
// trigger opens the dialog of its unseen input, and the list stands alone where the host put it.
const dropZone = '.fl-file-drop-zone';
const dropArea = `${dropZone} > .fl-file-drop-zone__area:not(.fl-file-drop-zone__area--page)`;
const dropTrigger = `${dropZone} > .fl-file-drop-zone__trigger`;
const dropOverlay = `${dropZone} > .fl-file-drop-zone__area--page`;
const fileList = 'ul.fl-file-drop-zone__list';
const dropInput = ':scope > :is(.fl-file-drop-zone__area, .fl-file-drop-zone__trigger) > input.fl-file-drop-zone__input';
const dropFiles = ':scope > .fl-file-drop-zone__list > .fl-file-drop-zone__file, :scope.fl-file-drop-zone__list > .fl-file-drop-zone__file';
let dropFocus = null;

function onFileDrag({ type, target, relatedTarget, dataTransfer }) {
  const area = (target.closest ? target : target.parentElement)?.closest(dropArea);
  if (!area) return;
  if (type === 'dragenter' || type === 'dragover') {
    const takes = dataTransfer?.types.includes('Files') && takingInput(area.parentElement.querySelector(`${dropInput}:not(:disabled)`));
    area.toggleAttribute('data-fl-dragover', Boolean(takes));
  } else if (type === 'drop' || !relatedTarget || !area.contains(relatedTarget)) area.removeAttribute('data-fl-dragover');
}

// Files from outside a zone, on an element the host marks with data-fl-file-drop or data-fl-file-paste, whose value is
// the id of a zone. Only the active input of a zone carries that id, so a retired input is never chosen. The files are
// given to that input as a choice is, and the zone checks and lists them as it does any choice. The innermost marked
// element whose zone takes files wins, so one drop or paste never reaches two zones. A drop on the area of a zone or
// on any file input is the browser's, and a paste into a control that takes text is the control's. A marked element
// never lets a file that is dropped on it open in the page, also when no zone takes it.
const fileDropMark = 'data-fl-file-drop';
const filePasteMark = 'data-fl-file-paste';
const textTypes = new Set(['button', 'checkbox', 'radio', 'submit', 'reset', 'file', 'image', 'range', 'color']);
let fileSurfaceOver = null;

// The active input of the zone, null where no enabled zone has that id, and false while the zone is busy for a moment.
const activeFileInput = id => takingInput(id ? document.getElementById(id) : null);
// Inputs of an area or a trigger that took a choice. InputFile empties an input on a click and a form reset empties it
// too, so its files cannot tell that it is still busy.
const chosenInputs = new WeakSet();

function takingInput(input) {
  if (!input?.matches('input[type=file]:not(:disabled):not([hidden])') || !input.closest(dropZone)) return null;
  if (!input.closest(`${dropArea}, ${dropTrigger}`)) return input;
  // The input of an area is empty until it takes a choice and then gives way to a new one. Until .NET has rendered that
  // one, new files here would take the place of the choice that is being read: InputFile forgets the files of a choice
  // when the input takes new ones. A new input hears nothing until InputFile has started on it, after its render: files
  // given before then would be lost and would block the input.
  return chosenInputs.has(input) || input.files.length || input._blazorInputFileNextFileId === undefined ? false : input;
}

// A busy input opens no dialog. The capture comes before InputFile's own listeners on the input.
function onFileInputClick(event) {
  if (takingInput(event.target) === false) event.preventDefault();
}

// What still reaches a busy input, such as a script that sets its files, does not reach InputFile.
function onFileInputChange(event) {
  const input = event.target;
  if (!input.matches?.('input[type=file]') || !input.closest(`${dropArea}, ${dropTrigger}`) || !input.files.length) return;
  if (chosenInputs.has(input)) event.stopImmediatePropagation();
  else chosenInputs.add(input);
}

function fileSurface(element, mark) {
  let marked = null;
  for (let surface = element.closest(`[${mark}]`); surface; surface = surface.parentElement?.closest(`[${mark}]`)) {
    marked ??= surface;
    const input = activeFileInput(surface.getAttribute(mark));
    // A busy zone is still the one the files were meant for: they do not go to a zone around it.
    if (input !== null) return { surface, input: input || null };
  }
  return { surface: marked, input: null };
}

function giveFiles(input, files) {
  if (!files.length) return;
  const data = new DataTransfer();
  for (const file of input.multiple ? files : files.slice(0, 1)) data.items.add(file);
  input.files = data.files;
  input.dispatchEvent(new Event('input', { bubbles: true }));
  input.dispatchEvent(new Event('change', { bubbles: true }));
}

function markSurfaceOver(surface) {
  if (fileSurfaceOver === surface) return;
  fileSurfaceOver?.removeAttribute('data-fl-dragover');
  fileSurfaceOver = surface;
  surface?.setAttribute('data-fl-dragover', '');
}

function onSurfaceDrag(event) {
  const { type, target, relatedTarget, dataTransfer } = event;
  const element = target.closest ? target : target.parentElement;
  if (!element || !dataTransfer?.types.includes('Files') || element.closest(`${dropArea}, input[type=file]`)) {
    if (type !== 'dragleave') markSurfaceOver(null);
    // The browser drops on the input under the pointer, and a busy one takes nothing.
    if (type !== 'dragleave' && dataTransfer?.types.includes('Files') && takingInput(element) === false) {
      event.preventDefault();
      dataTransfer.dropEffect = 'none';
    }
    return;
  }
  // The area that a zone with a trigger shows over the page takes the files for that zone.
  const overlay = element.closest(dropOverlay);
  const { surface, input } = overlay
    ? { surface: overlay, input: takingInput(overlay.parentElement.querySelector(dropInput)) || null }
    : fileSurface(element, fileDropMark);
  if (!surface) {
    markSurfaceOver(null);
    return;
  }
  if (type === 'dragleave') {
    if (!relatedTarget || !fileSurfaceOver?.contains(relatedTarget)) markSurfaceOver(null);
    return;
  }
  event.preventDefault();
  if (type === 'drop') {
    markSurfaceOver(null);
    if (input) giveFiles(input, [...dataTransfer.files]);
    return;
  }
  dataTransfer.dropEffect = input ? 'copy' : 'none';
  markSurfaceOver(input ? surface : null);
}

// Files held over the page, for the area of a zone with a trigger. The mark leaves with the drop, the end of the drag,
// or when the drag leaves the window.
function onPageDrag({ type, relatedTarget, dataTransfer }) {
  const root = document.documentElement;
  if ((type === 'dragenter' || type === 'dragover') && dataTransfer?.types.includes('Files')) {
    if (!root.hasAttribute('data-fl-file-drag')) root.setAttribute('data-fl-file-drag', '');
  } else if (type === 'drop' || type === 'dragend' || (type === 'dragleave' && !relatedTarget)) {
    root.removeAttribute('data-fl-file-drag');
  }
}

function onTriggerClick({ target }) {
  const trigger = target.closest?.(dropTrigger);
  if (!trigger || target.matches('input[type=file]')) return;
  const input = takingInput(trigger.querySelector(':scope > input.fl-file-drop-zone__input:not([hidden])'));
  if (input) input.click();
}

const takesText = element => element.isContentEditable || element.localName === 'textarea'
  || (element.localName === 'input' && !textTypes.has(element.type));

function onFilePaste(event) {
  const { target, clipboardData } = event;
  const element = target.closest ? target : target.parentElement;
  if (!element || !clipboardData || takesText(element)) return;
  let files = [...clipboardData.files];
  if (!files.length) files = [...clipboardData.items].filter(item => item.kind === 'file').map(item => item.getAsFile()).filter(Boolean);
  if (!files.length) return;
  const { input } = fileSurface(element, filePasteMark);
  if (!input) return;
  event.preventDefault();
  giveFiles(input, files);
}

const fileIndex = (zone, row) => (row ? [...zone.querySelectorAll(dropFiles)].indexOf(row) : -1);

function onFileFocusIn({ target }) {
  const zone = target.closest?.(dropZone) ?? target.closest?.(fileList);
  const row = zone && target.closest('.fl-file-drop-zone__file');
  dropFocus = zone ? { zone, target, row, index: fileIndex(zone, row) } : null;
}

function onFileFocusOut({ target, relatedTarget }) {
  const focus = dropFocus;
  if (!focus || relatedTarget || focus.target !== target) return;
  // As for the tree: a render that removes the button may blur it before the observer hears of it. Let that render be
  // answered first; what is left is a user who put focus on the page itself, which a later render must not take back.
  queueMicrotask(() => {
    if (dropFocus !== focus) return;
    const records = observer.takeRecords();
    if (records.length) onMutations(records);
    if (dropFocus === focus && document.activeElement !== target) dropFocus = null;
  });
}

function recoverFileFocus() {
  const { zone, target, row } = dropFocus;
  if (zone.isConnected && target.isConnected && !target.matches(':disabled, [hidden]')) {
    // A file above may have come or gone while focus stayed where it is.
    dropFocus.index = fileIndex(zone, row);
    return;
  }
  const { index } = dropFocus;
  dropFocus = null;
  // A browser may still name the retired input as the active element until it next draws the page.
  const active = document.activeElement;
  if (!zone.isConnected || (active && active !== document.body && active !== target)) return;
  const rows = zone.querySelectorAll(dropFiles);
  // A list on its own has no input to fall back on, so the last file takes focus.
  const place = index < 0 ? null : rows[index] ?? (zone.matches(fileList) ? rows[rows.length - 1] : null);
  (place?.querySelector('button:not(:disabled)') ?? zone.querySelector(`${dropInput}:not(:disabled)`))?.focus();
}

// A step of the pager that reaches the first or the last page is drawn as text, or disabled, and so loses focus. Focus
// goes to the current page, or where the pager shows no pages, to its other step.
const pager = 'nav.fl-pagination';
const pagerControl = ':scope > .fl-pagination__pages :is(a[href], button:not(:disabled))';
let pagerFocus = null;

function onPagerFocusIn({ target }) {
  const nav = target.closest?.(pager);
  pagerFocus = nav ? { nav, target } : null;
}

function onPagerFocusOut({ target, relatedTarget }) {
  const focus = pagerFocus;
  if (!focus || relatedTarget || focus.target !== target) return;
  // As for the files of a drop zone: let a render that took the control away be answered first.
  queueMicrotask(() => {
    if (pagerFocus !== focus) return;
    const records = observer.takeRecords();
    if (records.length) onMutations(records);
    if (pagerFocus === focus && document.activeElement !== target) pagerFocus = null;
  });
}

function recoverPagerFocus() {
  const { nav, target } = pagerFocus;
  if (target.isConnected && !target.matches(':disabled')) return;
  pagerFocus = null;
  const active = document.activeElement;
  if (!nav.isConnected || (active && active !== document.body && active !== target)) return;
  const controls = [...nav.querySelectorAll(pagerControl)];
  (controls.find(control => control.getAttribute('aria-current') === 'page') ?? controls[0])?.focus();
}

// The server renders every ancestor as a link, or as text where it has no page. A trail with a button starts shortened,
// and the button shows the levels in place. The state lives in the markup, so a page that is updated in place and writes the server's value back
// is shortened again by the attribute observer.
function onCrumbMore({ target }) {
  const button = target.closest?.(crumbMore);
  const nav = button?.closest(crumb);
  if (!nav || nav.getAttribute(crumbState) !== 'collapsed') return;
  nav.setAttribute(crumbState, 'expanded');
  button.setAttribute('aria-expanded', 'true');
  // The button leaves with the shortening, so focus goes to the first level it showed, also when that level is text.
  const first = nav.querySelector('[data-fl-overflow] :is(a.fl-breadcrumb__link, .fl-breadcrumb__text)');
  if (first && !first.matches('a')) first.tabIndex = -1;
  first?.focus();
}

// Tooltip. A control names its tooltip with interestfor, and a browser with interest invokers shows and hides the hint
// by itself: the listeners below are not added there. Elsewhere the hint shows when the control is pointed at, after the
// delay those browsers use, or takes focus from the keyboard. It hides when the pointer has left the control and the
// hint, on blur, when the control is used, and when the control leaves the page, is disabled or stops naming it. Esc, a
// press elsewhere, a popover that opens and the place of the hint are the browser's in every engine, since the hint is a
// popover that is shown with its control as the source. The description of the control is in the markup and not here.
const nativeInterest = 'interestForElement' in HTMLButtonElement.prototype;
// The elements that an interest invoker may be, so that a control shows a tooltip on both paths or on neither.
const tipControl = ':is(button, a, area)[interestfor]';
const tooltip = '.fl-tooltip[popover]';
const tipDelay = 500;
// The control whose hint shows, the hint, and the control under the pointer, which may be another or none.
const tip = { control: null, hint: null, pointed: null, timer: 0 };

function hideTip() {
  clearTimeout(tip.timer);
  const { hint } = tip;
  tip.control = tip.hint = null;
  if (hint?.isConnected && hint.matches(':popover-open')) hint.hidePopover();
}

const tipOf = control =>
  (control.isConnected && control.matches(`${tipControl}:not(:disabled)`) ? document.getElementById(control.getAttribute('interestfor')) : null);

function showTip(control) {
  clearTimeout(tip.timer);
  if (tip.control === control) return;
  // A control that has no hint to show leaves the hint of another control as it is.
  const hint = tipOf(control);
  if (!hint?.matches(tooltip)) return;
  hideTip();
  tip.control = control;
  tip.hint = hint;
  if (!hint.matches(':popover-open')) hint.showPopover({ source: control });
}

// The pointer is on the control, or on its hint, which keeps the hint for a magnified view that has to reach it.
function pointTip(control) {
  if (control === tip.pointed) return;
  tip.pointed = control;
  clearTimeout(tip.timer);
  if (control) tip.timer = setTimeout(showTip, tipDelay, control);
  // The hint of a control that holds keyboard focus stays until the focus leaves.
  else if (tip.control && !(tip.control === document.activeElement && tip.control.matches(':focus-visible'))) tip.timer = setTimeout(hideTip, tipDelay);
}

function onTipPointerOver({ target, pointerType }) {
  // A touch points at nothing. What a touch user has is the name of the control.
  if (pointerType !== 'touch') pointTip(target.closest?.(tipControl) ?? (tip.hint?.contains(target) ? tip.control : null));
}

function onTipPointerOut({ relatedTarget, pointerType }) {
  if (!relatedTarget && pointerType !== 'touch') pointTip(null);
}

function onTipFocusIn({ target }) {
  if (target.matches?.(tipControl) && target.matches(':focus-visible')) showTip(target);
}

function onTipFocusOut({ target }) {
  if (target === tip.control) hideTip();
}

// A control that is used has said what it does. The pointer is still on it, so the hint waits for the next visit.
// The use of a control that neither shows a hint nor is pointed at changes nothing: the timer is not its own.
function onTipUse({ target }) {
  const control = target.closest?.(tipControl);
  if (control && (control === tip.control || control === tip.pointed)) hideTip();
}

// The browser closed the hint: Esc, a press elsewhere, or a popover that opened.
function onTipToggle({ target }) {
  if (target !== tip.hint || target.matches(':popover-open')) return;
  clearTimeout(tip.timer);
  tip.control = tip.hint = null;
}

// After a change of the page: the control under the pointer may be gone, which is the pointer leaving it, and the
// control whose hint shows may be gone, disabled, or naming another hint or none.
function syncTip() {
  if (tip.pointed && !tip.pointed.isConnected) pointTip(null);
  if (tip.control && tipOf(tip.control) !== tip.hint) hideTip();
}

// A dialog or a popover that closes takes the hints inside it out of sight at once, but a hint that the browser showed
// itself stays open in it, and would show again when the layer next opens. So a layer that closes closes its hints.
function onTipLayerToggle({ target }) {
  if (!target.matches?.(overlay) || isOpen(target)) return;
  for (const hint of target.querySelectorAll(`${tooltip}:popover-open`)) hint.hidePopover();
}

// A navigation that keeps the document leaves no hint behind, whoever showed it.
function closeTips() {
  hideTip();
  tip.pointed = null;
  for (const hint of document.querySelectorAll(`${tooltip}:popover-open`)) hint.hidePopover();
}

function apply(element, changedPanels) {
  if (element.matches(crumb) && !element.getAttribute(crumbState)) {
    element.setAttribute(crumbState, 'collapsed');
    // The button must agree with the hidden ancestors, also when only the state was reset.
    element.querySelector(crumbMore)?.setAttribute('aria-expanded', 'false');
  }
  if (element.matches(`${appShell}, ${shellMenu}`)) shellObserver.observe(element);
  if (element.matches(controlledDisclosure)) openRequest(element);
  if (element.matches(tableSelector)) {
    syncTableRows(element);
    syncTableSelection(element);
  }
  if (element.matches(grid)) syncGrid(element);
  if (supports.mixed && element.matches(checkbox)) element.indeterminate = element.hasAttribute(mixedAttribute);
  if (supports.steps && element.matches(numberBox)) syncSteps(element);
  if (supports.popover && element.matches(panel)) changedPanels?.add(element.id);
  if (supports.popover && element.matches(invoker)) {
    const target = element.popoverTargetElement;
    if (target?.matches(panel)) element.setAttribute('aria-expanded', String(target.matches(':popover-open')));
  }
}

function visit(root, selector, action) {
  if (!(root instanceof Element)) return;
  if (root.matches(selector)) action(root);
  if (root.firstElementChild) {
    for (const element of root.querySelectorAll(selector)) action(element);
  }
}

function onMutations(records) {
  const changedPanels = new Set();
  const changedTabsets = new Set();
  let changedOpen;
  let changedShells;
  let changedTables;
  let changedTableModels;
  let changedGrids;
  let recoverTable;
  let changedCombos;
  let movedSortDrag = false;
  let movedSortFocus = false;
  for (const { type, target, addedNodes, removedNodes, attributeName } of records) {
    if (type === 'attributes') {
      if (attributeName === 'data-fl-tabs') {
        // The set itself, never a set around it: tabs in a panel may become pages on their own.
        if (target.matches(tabset)) changedTabsets.add(target);
        else if (target.matches('.fl-tabs')) unmakeTabs(target);
      } else if (tabsAttributes.has(attributeName)) {
        const root = target.closest(tabset);
        if (root) changedTabsets.add(root);
      } else if (attributeName === mixedAttribute || attributeName === crumbState || attributeName === 'popovertarget') apply(target);
      else if (attributeName === disclosureState || attributeName === overlayState) (changedOpen ??= new Set()).add(target);
      else if (attributeName === tableSelection || attributeName === tableChecked) {
        const table = target.closest(tableSelector);
        if (table) (changedTableModels ??= new Set()).add(table);
      } else if (attributeName === gridVersion || attributeName === gridChecked) {
        const table = target.closest(grid);
        if (table) (changedGrids ??= new Set()).add(table);
      } else if (attributeName === comboQuery || target.matches?.(comboInput)) (changedCombos ??= new Set()).add(target.closest(`${combo}, ${palette}`));
      else if (attributeName === 'disabled' && sortFocus?.list.contains(target)) movedSortFocus = true;
      else if (supports.steps) syncNumber(target);
    } else {
      noteTreeChange(target, addedNodes);
      const table = target.closest?.(tableSelector);
      if (table) {
        (changedTables ??= new Set()).add(table);
        if (table === focusedTable) {
          const previous = tablePositions.get(table)?.element;
          if (previous && [...removedNodes].some(node => node.contains(previous))) recoverTable = table;
        }
      }
      if (supports.steps && target.matches?.(numberBox)) syncSteps(target);
      const changedGrid = target.closest?.(grid);
      if (changedGrid) (changedGrids ??= new Set()).add(changedGrid);
      const comboList = target.closest?.('.fl-combobox__list, .fl-command-palette__list');
      if (comboList) (changedCombos ??= new Set()).add(comboList.closest(`${combo}, ${palette}`));
      const sortList = target.closest?.(sortable);
      if (sortList && sortList === sortDrag?.list) movedSortDrag = true;
      if (sortList && sortList === sortFocus?.list) movedSortFocus = true;
      for (const node of addedNodes) {
        visit(node, needsSetup, el => apply(el, changedPanels));
        visit(node, tabset, root => changedTabsets.add(root));
        visit(node, controlledOverlay, target => (changedOpen ??= new Set()).add(target));
        if (supports.popover) visit(node, toastRegion, region => placeToastRegion(region));
      }
      if (openOverlays.size) noteRemovedOpeners(target, removedNodes);
      if (target.matches?.(appShell) && [...removedNodes].some(node => node.matches?.('.fl-app-shell__sidebar'))) {
        (changedShells ??= new Set()).add(target);
      }
      // A tab or a panel came or went.
      const root = target.closest?.(tabset);
      if (root && (target === root || target.parentElement === root)) changedTabsets.add(root);
      if (supports.popover) {
        for (const node of removedNodes) visit(node, panel, el => changedPanels.add(el.id));
      }
    }
  }
  // Before a model opens an overlay: an action of a toast may open a dialog in the render that takes the toast away,
  // and the control that focus goes back to is then the opener of that dialog.
  returnToastFocus();
  if (changedOpen) reconcileOpen(changedOpen);
  for (const target of [...openOverlays.keys()]) {
    if (!target.isConnected) returnFocus(target);
  }
  // A navigation taken out of the shell takes its drawer and the menu button with it, and no close is fired.
  for (const shell of changedShells ?? []) {
    if (shell.isConnected) recoverShellFocus(shell);
  }
  if (focusedTable && !focusedTable.isConnected) focusedTable = null;
  syncTip();
  for (const table of changedTables ?? []) {
    if (table.isConnected) {
      syncTableRows(table, table === recoverTable);
      syncTableSelection(table);
    }
  }
  for (const table of changedTableModels ?? []) {
    if (table.isConnected) syncTableSelection(table, true);
  }
  for (const table of changedGrids ?? []) {
    if (table.isConnected) syncGrid(table, true);
  }
  for (const id of changedPanels) {
    syncInvokers(id, document.getElementById(id)?.matches(`${panel}:popover-open`) ?? false);
  }
  for (const root of changedTabsets) {
    if (root.isConnected) syncTabs(root);
  }
  for (const root of changedCombos ?? []) {
    if (!root?.isConnected) continue;
    if (root.matches(palette)) syncPalette(root);
    else syncCombo(root);
  }
  if (movedSortDrag) placeSortDrag();
  if (movedSortFocus) restoreSortFocus();
  flushTrees();
  if (toastHomes.size || modalDialogs.size) syncToasts();
  if (dropFocus) recoverFileFocus();
  if (pagerFocus) recoverPagerFocus();
}

const observer = new MutationObserver(onMutations);
let started = false;
function start() {
  if (started) return;
  started = true;
  if (supports.popover) document.addEventListener('toggle', onToggle, true);
  document.addEventListener('toggle', onControlledToggle, true);
  for (const type of ['pointerdown', 'click']) document.addEventListener(type, onPress, true);
  document.addEventListener('keydown', onKeyAfterPress, true);
  document.addEventListener('beforetoggle', onOverlayOpening, true);
  document.addEventListener('toggle', onOverlayToggle, true);
  document.addEventListener('focusin', onTableFocus);
  document.addEventListener('focusout', onTableBlur);
  document.addEventListener('keydown', onTableKeys);
  // Apply the native page action before Blazor's document listener can reconcile a rejected proposal.
  window.addEventListener('change', onTableChange, true);
  window.addEventListener('change', onGridChange, true);
  document.addEventListener('click', onGridClick);
  document.addEventListener('click', onInputAction);
  document.addEventListener('click', onSecret);
  document.addEventListener('click', onCopy);
  document.addEventListener('input', onLiveInput);
  document.addEventListener('input', ({ target }) => syncSlider(target));
  document.addEventListener('compositionend', onLiveCompositionEnd);
  document.addEventListener('click', onTabClick, true);
  document.addEventListener('keydown', onTabKey);
  document.addEventListener('click', onProblemLink, true);
  document.addEventListener('invalid', onInvalid, true);
  document.addEventListener('click', onTreeClick, true);
  document.addEventListener('keydown', onTreeKey);
  document.addEventListener('focusin', onTreeFocusIn);
  document.addEventListener('focusout', onTreeFocusOut);
  window.addEventListener('click', onRailGroup);
  document.addEventListener('click', onCrumbMore);
  document.addEventListener('mousedown', onComboPress);
  document.addEventListener('click', onComboClick);
  document.addEventListener('input', onComboInput);
  document.addEventListener('keydown', onComboKey);
  document.addEventListener('focusout', onComboBlur);
  document.addEventListener('beforetoggle', onPaletteOpening, true);
  document.addEventListener('toggle', onPaletteToggle, true);
  document.addEventListener('mousedown', onPalettePress);
  document.addEventListener('click', onPaletteClick, true);
  document.addEventListener('input', onPaletteInput);
  document.addEventListener('keydown', onPaletteShortcut);
  document.addEventListener('keydown', onPaletteKey);
  document.addEventListener('focusin', onSortFocus);
  document.addEventListener('keydown', onSortKey);
  document.addEventListener('pointerdown', onSortPointerDown);
  document.addEventListener('pointermove', onSortPointerMove);
  for (const type of ['pointerup', 'pointercancel']) document.addEventListener(type, onSortPointerEnd);
  // Before Blazor's listener on the document, which would take the click that ends a drag for a press of the handle.
  window.addEventListener('click', onSortClick, true);
  if (supports.popover) {
    document.addEventListener('beforetoggle', onMenuOpening, true);
    document.addEventListener('toggle', onMenuOpened, true);
    document.addEventListener('mousedown', onMenuPress);
    document.addEventListener('keydown', onMenuKey);
    document.addEventListener('click', onMenuClick);
  }
  if (supports.popover) {
    document.addEventListener('toggle', onDialogToggle, true);
    document.addEventListener('focusin', onToastFocus);
  }
  for (const type of ['dragenter', 'dragover', 'dragleave', 'drop']) {
    document.addEventListener(type, onFileDrag);
    document.addEventListener(type, onSurfaceDrag);
    document.addEventListener(type, onPageDrag);
  }
  document.addEventListener('dragend', onPageDrag);
  window.addEventListener('click', onFileInputClick, true);
  window.addEventListener('change', onFileInputChange, true);
  document.addEventListener('click', onTriggerClick);
  document.addEventListener('paste', onFilePaste);
  document.addEventListener('focusin', onFileFocusIn);
  document.addEventListener('focusout', onFileFocusOut);
  document.addEventListener('focusin', onPagerFocusIn);
  document.addEventListener('focusout', onPagerFocusOut);
  document.addEventListener('click', onShellClick);
  document.addEventListener('click', onSkipLink);
  document.addEventListener('close', onShellClose, true);
  if (!supports.closedBy) document.addEventListener('cancel', onRequiredCancel, true);
  document.addEventListener('fl-navigation-expand', onNavigationExpand);
  document.addEventListener('reset', onReset, true);
  if (supports.popover) document.addEventListener('toggle', onTipLayerToggle, true);
  if (supports.popover && !nativeInterest) {
    document.addEventListener('pointerover', onTipPointerOver);
    document.addEventListener('pointerout', onTipPointerOut);
    document.addEventListener('focusin', onTipFocusIn);
    document.addEventListener('focusout', onTipFocusOut);
    document.addEventListener('click', onTipUse, true);
    document.addEventListener('toggle', onTipToggle, true);
  }
  if (supports.steps) {
    document.addEventListener('click', onStep);
    for (const type of ['input', 'change']) {
      document.addEventListener(type, ({ target }) => syncNumber(target));
    }
  }
  visit(document.documentElement, needsSetup, apply);
  visit(document.documentElement, tabset, root => syncTabs(root));
  visit(document.documentElement, treeSelector, syncTree);
  if (supports.popover) {
    for (const dialog of document.querySelectorAll('dialog:modal')) modalDialogs.add(dialog);
    visit(document.documentElement, toastRegion, region => placeToastRegion(region));
  }
  reconcileOpen(document.querySelectorAll(controlledOverlay));
  observer.observe(document.documentElement, {
    subtree: true, childList: true, attributes: true,
    attributeFilter: [mixedAttribute, crumbState, tableSelection, tableChecked, gridVersion, gridChecked, disclosureState, overlayState, comboQuery, 'popovertarget', 'interestfor', 'data-fl-value', 'min', 'max', 'step', 'value', 'readonly', 'disabled', ...tabsAttributes],
  });
}

let eventsRegistered = false;
function afterStarted(blazor) {
  start();
  registerTreeEvent(blazor);
  if (eventsRegistered) return;
  for (const name of [disclosureEvent, overlayEvent, sortEvent, copyEvent]) {
    blazor.registerCustomEventType(name, { createEventArgs: event => ({ value: event.detail }) });
  }
  eventsRegistered = true;
}

let enhancedLoadRegistered = false;
function afterWebStarted(blazor) {
  afterStarted(blazor);
  if (enhancedLoadRegistered) return;
  enhancedLoadRegistered = true;
  // Enhanced navigation keeps nodes and writes the server's attributes and values over them. That undoes what the script
  // set on a table, on the step buttons of a number input and on the invoker of a popover, and a value leaves no record.
  // It can also keep a node that has become a shell, and it drops the attributes the script gave the tabs; all are made
  // again from the server's markup.
  blazor.addEventListener('enhancedload', () => {
    visit(document.documentElement, afterEnhancedLoad, apply);
    for (const root of document.querySelectorAll(tabset)) syncTabs(root, true);
    for (const tree of document.querySelectorAll(treeSelector)) syncTree(tree);
    syncOverlaysAfterEnhancedLoad();
    if (supports.popover) closeTips();
    syncToasts();
  });
}

export { afterWebStarted, afterStarted };
start();
