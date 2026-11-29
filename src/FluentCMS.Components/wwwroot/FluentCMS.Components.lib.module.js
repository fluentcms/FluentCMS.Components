const supports = {
  popover: 'popover' in HTMLElement.prototype,
  mixed: 'indeterminate' in HTMLInputElement.prototype,
  steps: 'stepUp' in HTMLInputElement.prototype && 'stepDown' in HTMLInputElement.prototype,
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
const controlledDisclosure = `details.fl-disclosure[${disclosureState}]`;
const disclosureEvent = 'fldisclosuretoggle';
const disclosureRequests = new WeakMap();
const tableSelector = 'table.fl-table[data-fl-table]';
const tableRow = 'tr[data-fl-table-row]';
const tableCheck = 'input[data-fl-table-check]';
const tablePageCheck = 'input[data-fl-table-page]';
const tableSelection = 'data-fl-table-selection';
const tableChecked = 'data-fl-table-checked';
const tablePositions = new WeakMap();
let focusedTable;
const crumb = 'nav.fl-breadcrumb[data-fl-breadcrumb]';
const crumbMore = 'button.fl-breadcrumb__more';
const crumbState = 'data-fl-breadcrumb';
const appShell = '.fl-app-shell';
const shellDrawer = 'dialog.fl-app-shell__drawer';
const shellMenu = '.fl-app-shell__menu';
const shellMain = '.fl-app-shell__main';
const needsSetup = `[${mixedAttribute}], ${numberBox}, ${panel}, ${invoker}, ${tableSelector}, ${controlledDisclosure}, ${crumb}, ${appShell}`;

const visibleRows = table => [...table.querySelectorAll(`:scope > tbody > ${tableRow}`)];
const rowChecks = table => [...table.querySelectorAll(`:scope > tbody > tr > .fl-table__select > .fl-checkbox > ${tableCheck}`)];

function syncTableSelection(table, reconcile = false) {
  const all = table.querySelector(`:scope > thead > tr > .fl-table__select > .fl-checkbox > ${tablePageCheck}`);
  if (!all) return;
  const inputs = rowChecks(table);
  if (reconcile) {
    for (const input of inputs) input.checked = input.getAttribute(tableChecked) === 'true';
  }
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
}

function modelIsOpen(state) {
  return state.startsWith('1:');
}

function disclosureRequest(target) {
  let request = disclosureRequests.get(target);
  if (!request) {
    const model = target.getAttribute(disclosureState);
    request = { sequence: Number(model.slice(2)), open: modelIsOpen(model) };
    disclosureRequests.set(target, request);
  }
  return request;
}

function onDisclosureToggle({ target }) {
  if (!target.matches?.(controlledDisclosure)) return;
  const request = disclosureRequest(target);
  if (target.open === request.open) return;
  request.open = target.open;
  const detail = { sequence: ++request.sequence, open: request.open };
  target.dispatchEvent(new CustomEvent(disclosureEvent, { bubbles: true, detail }));
}

function reconcileDisclosures(targets) {
  const writes = [];
  for (const target of targets) {
    if (!target.isConnected || !target.matches(controlledDisclosure)) {
      disclosureRequests.delete(target);
      continue;
    }
    const model = target.getAttribute(disclosureState);
    const request = disclosureRequests.get(target) ?? { sequence: Number(model.slice(2)), open: target.open };
    // Keep a newer request (or a native toggle whose event hasn't been delivered yet).
    if (Number(model.slice(2)) < request.sequence || target.open !== request.open) continue;
    request.open = modelIsOpen(model);
    disclosureRequests.set(target, request);
    writes.push([target, request.open]);
  }
  // One model render can change multiple group members. Record all decisions before native grouping runs.
  for (const [target, open] of writes) {
    if (target.open !== open) target.open = open;
  }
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
// The container query measures the content box of the shell, to the fraction; so does this.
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
  drawer.close();
  // The browser sends focus back to the menu button, which is hidden now; the control that had focus is still there.
  if (focused?.isConnected && focused.checkVisibility()) focused.focus({ preventScroll: true });
  else recoverShellFocus(shell);
}

const shellObserver = new ResizeObserver(entries => {
  for (const { target: shell, contentBoxSize } of entries) {
    // A node that an enhanced navigation kept may have stopped being a shell.
    if (!shell.isConnected || !shell.matches(appShell)) {
      shellObserver.unobserve(shell);
      continue;
    }
    const drawer = shell.querySelector(`:scope > .fl-app-shell__sidebar > ${shellDrawer}[open]`);
    if (drawer && shellIsWide(shell, contentBoxSize?.[0]?.inlineSize)) releaseDrawer(shell, drawer);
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
      for (const control of event.target.elements) {
        if (supports.steps) syncNumber(control);
        const table = control.matches?.(tableCheck) && control.closest(tableSelector);
        if (table) (tables ??= new Set()).add(table);
      }
      for (const table of tables ?? []) syncTableSelection(table);
    }
  }, 0);
}

// The server renders every ancestor as a link. A trail with a button starts shortened, and the button shows the levels
// in place. The state lives in the markup, so a page that is updated in place and writes the server's value back
// is shortened again by the attribute observer.
function onCrumbMore({ target }) {
  const button = target.closest?.(crumbMore);
  const nav = button?.closest(crumb);
  if (!nav || nav.getAttribute(crumbState) !== 'collapsed') return;
  nav.setAttribute(crumbState, 'expanded');
  button.setAttribute('aria-expanded', 'true');
  nav.querySelector('[data-fl-overflow] a.fl-breadcrumb__link')?.focus();
}

function apply(element, changedPanels) {
  if (element.matches(crumb) && !element.getAttribute(crumbState)) {
    element.setAttribute(crumbState, 'collapsed');
    // The button must agree with the hidden ancestors, also when only the state was reset.
    element.querySelector(crumbMore)?.setAttribute('aria-expanded', 'false');
  }
  if (element.matches(appShell)) shellObserver.observe(element);
  if (element.matches(controlledDisclosure)) disclosureRequest(element);
  if (element.matches(tableSelector)) {
    syncTableRows(element);
    syncTableSelection(element);
  }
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
  let changedDisclosures;
  let changedTables;
  let changedTableModels;
  let recoverTable;
  for (const { type, target, addedNodes, removedNodes, attributeName } of records) {
    if (type === 'attributes') {
      if (attributeName === mixedAttribute || attributeName === crumbState) apply(target);
      else if (attributeName === disclosureState) (changedDisclosures ??= new Set()).add(target);
      else if (attributeName === tableSelection || attributeName === tableChecked) {
        const table = target.closest(tableSelector);
        if (table) (changedTableModels ??= new Set()).add(table);
      } else if (supports.steps) syncNumber(target);
    } else {
      const table = target.closest?.(tableSelector);
      if (table) {
        (changedTables ??= new Set()).add(table);
        if (table === focusedTable) {
          const previous = tablePositions.get(table)?.element;
          if (previous && [...removedNodes].some(node => node.contains(previous))) recoverTable = table;
        }
      }
      if (supports.steps && target.matches?.(numberBox)) syncSteps(target);
      for (const node of addedNodes) {
        visit(node, needsSetup, el => apply(el, changedPanels));
      }
      if (supports.popover) {
        for (const node of removedNodes) visit(node, panel, el => changedPanels.add(el.id));
      }
    }
  }
  if (changedDisclosures) reconcileDisclosures(changedDisclosures);
  if (focusedTable && !focusedTable.isConnected) focusedTable = null;
  for (const table of changedTables ?? []) {
    if (table.isConnected) {
      syncTableRows(table, table === recoverTable);
      syncTableSelection(table);
    }
  }
  for (const table of changedTableModels ?? []) {
    if (table.isConnected) syncTableSelection(table, true);
  }
  for (const id of changedPanels) {
    syncInvokers(id, document.getElementById(id)?.matches(`${panel}:popover-open`) ?? false);
  }
}

const observer = new MutationObserver(onMutations);
let started = false;
function start() {
  if (started) return;
  started = true;
  if (supports.popover) document.addEventListener('toggle', onToggle, true);
  document.addEventListener('toggle', onDisclosureToggle, true);
  document.addEventListener('focusin', onTableFocus);
  document.addEventListener('focusout', onTableBlur);
  document.addEventListener('keydown', onTableKeys);
  // Apply the native page action before Blazor's document listener can reconcile a rejected proposal.
  window.addEventListener('change', onTableChange, true);
  document.addEventListener('click', onInputAction);
  window.addEventListener('click', onRailGroup);
  document.addEventListener('click', onCrumbMore);
  document.addEventListener('click', onShellClick);
  document.addEventListener('click', onSkipLink);
  document.addEventListener('close', onShellClose, true);
  document.addEventListener('fl-navigation-expand', onNavigationExpand);
  document.addEventListener('reset', onReset, true);
  if (supports.steps) {
    document.addEventListener('click', onStep);
    for (const type of ['input', 'change']) {
      document.addEventListener(type, ({ target }) => syncNumber(target));
    }
  }
  visit(document.documentElement, needsSetup, apply);
  observer.observe(document.documentElement, {
    subtree: true, childList: true, attributes: true,
    attributeFilter: [mixedAttribute, crumbState, tableSelection, tableChecked, disclosureState, 'data-fl-value', 'min', 'max', 'step', 'value', 'readonly', 'disabled'],
  });
}

let disclosureRegistered = false;
function afterStarted(blazor) {
  start();
  if (disclosureRegistered) return;
  blazor.registerCustomEventType(disclosureEvent, { createEventArgs: event => ({ value: event.detail }) });
  disclosureRegistered = true;
}

let enhancedLoadRegistered = false;
function afterWebStarted(blazor) {
  afterStarted(blazor);
  if (enhancedLoadRegistered) return;
  enhancedLoadRegistered = true;
  // Enhanced navigation can keep the table nodes and change only their SSR attributes.
  blazor.addEventListener('enhancedload', () => visit(document.documentElement, `${tableSelector}, ${appShell}`, apply));
}

export { afterWebStarted, afterStarted };
start();
