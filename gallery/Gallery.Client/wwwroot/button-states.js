// Keep each twin in the original rule's layer and nesting, without touching live controls.
const sheetLink = 'link[data-gallery-button-states]';
const processed = new WeakSet();

// The button, card and text area matrices force states on the element itself. The input matrix puts the
// attribute on the native control, since the host's other attributes go there, and the box reads it through :has().
const blocks = {
  '.fl-button': {
    pattern: /^&:(hover|active|focus-visible)$/,
    // The split button matrix forces its action through the button, and its toggle through the group around it.
    twin: state => `&[data-force~="${state}"]:where(:is(#button-matrix, #split-button-states) .gallery-matrix button), &:where(#split-button-states .gallery-matrix [data-force~="${state}"] > .fl-split-button__toggle)`,
  },
  // The item is a part of the menu; the matrix forces the one item of each menu.
  '.fl-menu': {
    part: '& .fl-menu__item',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#menu-states .gallery-matrix .fl-menu__item)`,
  },
  // The close button of an alert is the part the matrix forces; the attribute is on the button itself.
  '.fl-alert': {
    part: '& > .fl-alert__close',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#alert-states .gallery-matrix button)`,
  },
  '.fl-card': {
    pattern: /^&\.fl-card--link:(hover|active|focus-visible)$/,
    twin: state => `&.fl-card--link[data-force~="${state}"]:where(#card-states .gallery-matrix a)`,
  },
  '.fl-disclosure': {
    part: '& > .fl-disclosure__summary',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&:where(#disclosure-states .gallery-matrix [data-force~="${state}"] > summary)`,
  },
  '.fl-input': {
    pattern: /^&(?::(hover)|:has\(> \.fl-input__control:(focus-visible)\))$/,
    twin: state => `&:has(> .fl-input__control[data-force~="${state}"]):where(:is(#input-matrix, #number-matrix) .gallery-matrix .fl-input)`,
  },
  // The combobox matrix puts the attribute on the input, where the host's attributes go; the box shows the state.
  '.fl-combobox': {
    pattern: /^& > \.fl-combobox__box(?::(hover)|:has\(\.fl-combobox__input:(focus-visible)\))$/,
    twin: state => `& > .fl-combobox__box:has(.fl-combobox__input[data-force~="${state}"]):where(#combobox-matrix .gallery-matrix .fl-combobox__box)`,
  },
  // The file drop zone matrix puts the attribute on the input, where the host's attributes go; the area shows the state.
  '.fl-file-drop-zone': [
    {
      part: '& > .fl-file-drop-zone__area',
      pattern: /^&(?::(hover)|:has\(> \.fl-file-drop-zone__input:(focus-visible)\))$/,
      twin: state => `&:has(> .fl-file-drop-zone__input[data-force~="${state}"]):where(#file-drop-zone-states .gallery-matrix .fl-file-drop-zone__area)`,
    },
    // The plain input of static rendering carries the attribute itself.
    {
      part: '& > .fl-file-drop-zone__input',
      pattern: /^&:(hover|active|focus-visible)$/,
      twin: state => `&[data-force~="${state}"]:where(#file-drop-zone-states .gallery-matrix input)`,
    },
  ],
  '.fl-slider': {
    part: '& > .fl-slider__control',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#slider-matrix .gallery-matrix input)`,
  },
  '.fl-textarea': {
    pattern: /^&:(hover|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#textarea-matrix .gallery-matrix textarea)`,
  },
  // The segmented matrix puts the attribute on the group, since the component owns its items, and the state
  // shows on the group's last item, as on the design system page.
  '.fl-segmented': {
    part: '& > .fl-segmented__item',
    pattern: /^&(?::(hover|active)|:has\(> \.fl-segmented__control:(focus-visible)\))$/,
    twin: state => `&:where(#segmented-matrix .gallery-matrix [data-force~="${state}"] > :last-child)`,
  },
  // The sortable list matrix puts the attribute on the list, since the component owns its items, and the state shows
  // on the handle of its one item.
  '.fl-sortable-list': {
    part: '& > .fl-sortable-list__item > .fl-sortable-list__handle',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&:where(#sortable-states .gallery-matrix [data-force~="${state}"] .fl-sortable-list__handle)`,
  },
  // The tab is a part of the tabs; the matrix forces each tab of its own list.
  '.fl-tabs': {
    part: '& .fl-tabs__tab',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#tabs-matrix .gallery-matrix a)`,
  },
  // The tile grid matrix puts the attribute on the action, and the tile around it shows hover and pressed.
  '.fl-tile-grid': [
    {
      pattern: /^& > \.fl-tile-grid__tile:has\(> \.fl-tile-grid__title > \.fl-tile-grid__action:(hover|active)\)$/,
      twin: state => `& > .fl-tile-grid__tile:has(> .fl-tile-grid__title > .fl-tile-grid__action[data-force~="${state}"]):where(#tile-grid .gallery-matrix li)`,
    },
    {
      pattern: /^& > \.fl-tile-grid__tile > \.fl-tile-grid__title > \.fl-tile-grid__action:(focus-visible)::after$/,
      twin: state => `& > .fl-tile-grid__tile > .fl-tile-grid__title > .fl-tile-grid__action[data-force~="${state}"]:where(#tile-grid .gallery-matrix .fl-tile-grid__action)::after`,
    },
  ],
  // A link carries the attribute itself. A group carries it on its <details>, which is what the host's other
  // attributes reach, and the state shows on its summary.
  '.fl-navigation': {
    part: '& .fl-navigation__link',
    pattern: /^&:(hover|active|focus-visible)$/,
    twin: state => `&[data-force~="${state}"]:where(#navigation-states .gallery-matrix a), &:where(#navigation-states .gallery-matrix [data-force~="${state}"] > summary)`,
  },
};

function addTwins(parent) {
  for (const rule of parent.cssRules) {
    const found = blocks[rule.selectorText];
    if (found) {
      for (const block of [found].flat()) {
        const target = block.part ? [...rule.cssRules].find(child => child.selectorText === block.part) : rule;
        for (let i = 0; target && i < target.cssRules.length; i++) {
          const state = target.cssRules[i];
          const match = block.pattern.exec(state.selectorText);
          if (match) {
            target.insertRule(`${block.twin(match[1] ?? match[2])} { ${state.style.cssText} }`, ++i);
          }
        }
      }
    } else if (rule.selectorText === '.fl-tag') {
      // The remove button is nested one level further than a button's own states.
      for (const part of rule.cssRules) {
        if (part.selectorText !== '& > .fl-tag__remove') continue;
        for (let i = 0; i < part.cssRules.length; i++) {
          const state = part.cssRules[i];
          const match = /^&:(hover|active|focus-visible)$/.exec(state.selectorText);
          if (match) {
            const selector = `&[data-force~="${match[1]}"]:where(#tag-states .gallery-matrix button)`;
            part.insertRule(`${selector} { ${state.style.cssText} }`, ++i);
          }
        }
      }
    } else if (rule.selectorText === '.fl-checkbox') {
      // The tile grid matrix forces focus on the check of a tile: the ring of the box, and the system's in forced colours.
      const controls = [...rule.cssRules].flatMap(part => part.selectorText === '& > .fl-checkbox__control' ? [part]
        : !part.selectorText && part.cssRules ? [...part.cssRules].filter(inner => inner.selectorText === '& > .fl-checkbox__control') : []);
      for (const part of controls) {
        for (let i = 0; i < part.cssRules.length; i++) {
          const state = part.cssRules[i];
          const match = /^&:focus-visible(::before)?$/.exec(state.selectorText);
          if (match) {
            part.insertRule(`&[data-force~="focus-visible"]:where(#tile-grid .gallery-matrix input)${match[1] ?? ''} { ${state.style.cssText} }`, ++i);
          }
        }
      }
    } else if (rule.selectorText === '.fl-breadcrumb') {
      // The matrix puts the attribute on the trail, or on the box around a lone button, and the state shows on the part inside.
      for (const part of rule.cssRules) {
        const inner = part.selectorText === '& .fl-breadcrumb__link' ? '.fl-breadcrumb__link' : part.selectorText === '& .fl-breadcrumb__more' ? '.fl-breadcrumb__more' : null;
        for (let i = 0; inner && i < part.cssRules.length; i++) {
          const state = part.cssRules[i];
          const match = /^&:(hover|active|focus-visible)$/.exec(state.selectorText);
          if (match) {
            part.insertRule(`&:where(#breadcrumb-states .gallery-matrix [data-force~="${match[1]}"] ${inner}) { ${state.style.cssText} }`, ++i);
          }
        }
      }
    } else if (rule.selectorText === '.fl-tree') {
      // The matrix puts the attribute on the tree, since the component owns its items, and the state shows on the row
      // of its one item. The hover of a selected or current row is nested in the rule of that state.
      const forced = state => `#tree-states .gallery-matrix [data-force~="${state}"]`;
      for (let i = 0; i < rule.cssRules.length; i++) {
        const part = rule.cssRules[i];
        const text = part.selectorText ?? '';
        const state = /^& \.fl-tree__row:(hover|active)$/.exec(text)?.[1] ?? (text.includes('.fl-tree__row:focus-visible') ? 'focus-visible' : null);
        if (state) {
          rule.insertRule(`&:where(${forced(state)}) .fl-tree__row { ${part.style.cssText} }`, ++i);
        } else if (text.includes('[aria-selected="true"]')) {
          const hover = [...part.cssRules].findIndex(child => child.selectorText === '&:hover');
          if (hover >= 0) part.insertRule(`:where(${forced('hover')}) & { ${part.cssRules[hover].style.cssText} }`, hover + 1);
        }
      }
    } else if (!rule.selectorText && rule.cssRules) {
      addTwins(rule);
    }
  }
}

function prepare(link) {
  const sheet = link.sheet;
  if (!sheet?.cssRules.length || processed.has(sheet)) return;
  addTwins(sheet);
  processed.add(sheet);
}

// No selector tells a drag, so a twin cannot show files held over a drop zone. The matrix sets the attribute that the
// script of the library sets, again whenever a render or a navigation made its area anew.
const heldOver = '#file-drop-zone-states .fl-file-drop-zone__area:not([data-fl-dragover]):has(> [data-force~="dragover"])';
const holdOver = () => document.querySelectorAll(heldOver).forEach(area => area.setAttribute('data-fl-dragover', ''));
new MutationObserver(holdOver).observe(document.documentElement, { subtree: true, childList: true, attributeFilter: ['data-fl-dragover'] });
holdOver();

// Selectors survive the interactive render; a replaced stylesheet gets its own twins on load.
document.addEventListener('load', event => {
  if (event.target.matches?.(sheetLink)) prepare(event.target);
}, true);
document.querySelectorAll(sheetLink).forEach(prepare);
