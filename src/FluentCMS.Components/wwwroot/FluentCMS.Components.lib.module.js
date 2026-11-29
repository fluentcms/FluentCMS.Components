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
const tableSelector = 'table.fl-table[data-fl-table]';
const tableRow = 'tr[data-fl-table-row]';
const tableCheck = 'input[data-fl-table-check]';
const tablePageCheck = 'input[data-fl-table-page]';
const tableSelection = 'data-fl-table-selection';
const tableChecked = 'data-fl-table-checked';
const tablePositions = new WeakMap();
let focusedTable;
const needsSetup = `${checkbox}[${mixedAttribute}], ${numberBox}, ${panel}, ${invoker}, ${tableSelector}`;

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

function syncTableRows(table) {
  const rows = visibleRows(table);
  const position = tablePositions.get(table) ?? { index: 0 };
  const match = rows.findIndex(row => row.getAttribute('data-fl-table-row') === position.id);
  const index = match < 0 ? Math.min(position.index, rows.length - 1) : match;
  const next = rows[index];
  if (match >= 0) position.index = match;
  for (const row of rows) row.tabIndex = row === next ? 0 : -1;

  if (focusedTable === table && document.activeElement === document.body) {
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

function onReset(event) {
  if (!(event.target instanceof HTMLFormElement)) return;
  // The cancelable reset event precedes the browser's restoration of the form values.
  setTimeout(() => {
    if (!event.defaultPrevented) {
      for (const control of event.target.elements) syncNumber(control);
    }
  }, 0);
}

function apply(element, changedPanels) {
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
  let changedTables;
  let changedTableModels;
  for (const { type, target, addedNodes, removedNodes, attributeName } of records) {
    if (type === 'attributes') {
      if (attributeName === mixedAttribute) apply(target);
      else if (attributeName === tableSelection || attributeName === tableChecked) {
        const table = target.closest(tableSelector);
        if (table) (changedTableModels ??= new Set()).add(table);
      } else if (supports.steps) syncNumber(target);
    } else {
      const table = target.closest?.(tableSelector);
      if (table) (changedTables ??= new Set()).add(table);
      if (supports.steps && target.matches?.(numberBox)) syncSteps(target);
      for (const node of addedNodes) {
        visit(node, needsSetup, el => apply(el, changedPanels));
      }
      if (supports.popover) {
        for (const node of removedNodes) visit(node, panel, el => changedPanels.add(el.id));
      }
    }
  }
  if (focusedTable && !focusedTable.isConnected) focusedTable = null;
  for (const table of changedTables ?? []) {
    if (table.isConnected) {
      syncTableRows(table);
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

let started = false;
function start() {
  if (started) return;
  started = true;
  if (supports.popover) document.addEventListener('toggle', onToggle, true);
  document.addEventListener('focusin', onTableFocus);
  document.addEventListener('keydown', onTableKeys);
  // Apply the native page action before Blazor's document listener can reconcile a rejected proposal.
  window.addEventListener('change', onTableChange, true);
  document.addEventListener('click', onInputAction);
  if (supports.steps) {
    document.addEventListener('click', onStep);
    document.addEventListener('reset', onReset, true);
    for (const type of ['input', 'change']) {
      document.addEventListener(type, ({ target }) => syncNumber(target));
    }
  }
  visit(document.documentElement, needsSetup, apply);
  new MutationObserver(onMutations).observe(document.documentElement, {
    subtree: true, childList: true, attributes: true,
    attributeFilter: [mixedAttribute, tableSelection, tableChecked, 'data-fl-value', 'min', 'max', 'step', 'value', 'readonly', 'disabled'],
  });
}

export { start as afterWebStarted, start as afterStarted };
start();
