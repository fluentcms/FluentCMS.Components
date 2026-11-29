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
const needsSetup = `${checkbox}[${mixedAttribute}], ${numberBox}, ${panel}, ${invoker}`;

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

function apply(element, changedPanels) {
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
  for (const { type, target, addedNodes, removedNodes, attributeName } of records) {
    if (type === 'attributes') {
      if (tabsAttributes.has(attributeName)) {
        const root = target.closest(tabset);
        if (root) changedTabsets.add(root);
        else if (attributeName === 'data-fl-tabs' && target.matches('.fl-tabs')) unmakeTabs(target);
      } else if (attributeName === mixedAttribute) apply(target);
      else if (supports.steps) syncNumber(target);
    } else {
      if (supports.steps && target.matches?.(numberBox)) syncSteps(target);
      for (const node of addedNodes) {
        visit(node, needsSetup, el => apply(el, changedPanels));
        visit(node, tabset, root => changedTabsets.add(root));
      }
      // A tab or a panel came or went.
      const root = target.closest?.(tabset);
      if (root && (target === root || target.parentElement === root)) changedTabsets.add(root);
      if (supports.popover) {
        for (const node of removedNodes) visit(node, panel, el => changedPanels.add(el.id));
      }
    }
  }
  for (const id of changedPanels) {
    syncInvokers(id, document.getElementById(id)?.matches(`${panel}:popover-open`) ?? false);
  }
  for (const root of changedTabsets) {
    if (root.isConnected) syncTabs(root);
  }
}

let started = false;
function start() {
  if (started) return;
  started = true;
  if (supports.popover) document.addEventListener('toggle', onToggle, true);
  document.addEventListener('click', onInputAction);
  document.addEventListener('click', onTabClick, true);
  document.addEventListener('keydown', onTabKey);
  if (supports.steps) {
    document.addEventListener('click', onStep);
    document.addEventListener('reset', onReset, true);
    for (const type of ['input', 'change']) {
      document.addEventListener(type, ({ target }) => syncNumber(target));
    }
  }
  visit(document.documentElement, needsSetup, apply);
  visit(document.documentElement, tabset, root => syncTabs(root));
  new MutationObserver(onMutations).observe(document.documentElement, {
    subtree: true, childList: true, attributes: true,
    attributeFilter: [mixedAttribute, 'data-fl-value', 'min', 'max', 'step', 'value', 'readonly', 'disabled', ...tabsAttributes],
  });
}

// Enhanced navigation merges the new page into this one and drops the attributes the script added.
let enhancedLoadHooked = false;
function afterWebStarted(blazor) {
  start();
  if (enhancedLoadHooked || !blazor?.addEventListener) return;
  enhancedLoadHooked = true;
  blazor.addEventListener('enhancedload', () => {
    for (const root of document.querySelectorAll(tabset)) syncTabs(root, true);
  });
}

export { afterWebStarted, start as afterStarted };
start();
