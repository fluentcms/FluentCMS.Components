using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// Checks of WCAG 2.2 that axe-core does not make, on a page that is already open.
public static class Wcag
{
    private const int ReflowWidth = 320;

    // RECIPE §10 is stricter than WCAG 2.5.8: spacing and inline text do not excuse a small target.
    public static async Task AssertTargetSizesAsync(IPage page)
    {
        string[] findings = await page.EvaluateAsync<string[]>(TargetSizes);
        Fail(findings, "Targets under the project minimum of 24 by 24 CSS pixels");
    }

    // Success criterion 1.4.10, reflow: at 320 CSS pixels wide the page does not scroll sideways.
    // What scrolls inside a container of its own, such as a wide table, is not the page.
    public static async Task AssertNoHorizontalScrollAsync(IPage page)
    {
        PageViewportSizeResult? before = page.ViewportSize;
        await page.SetViewportSizeAsync(ReflowWidth, 640);
        try
        {
            string[] findings = await page.EvaluateAsync<string[]>(HorizontalScroll);
            Fail(findings, $"The page scrolls sideways at {ReflowWidth} CSS pixels (WCAG 2.2, 1.4.10)");
        }
        finally
        {
            if (before is not null)
            {
                await page.SetViewportSizeAsync(before.Width, before.Height);
            }
        }
    }

    // Observe the current document before, during and briefly after an optional interaction.
    public static async Task AssertNoMotionAsync(IPage page, Func<Task>? interact = null)
    {
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
        await using IJSHandle observer = await page.EvaluateHandleAsync(Motion);
        try
        {
            if (interact is not null)
            {
                await interact();
            }

            string[] findings = await observer.EvaluateAsync<string[]>("watch => watch.finish()");
            Fail(findings, "Motion under reduced motion (WCAG 2.2, 2.3.3)");
        }
        finally
        {
            await observer.EvaluateAsync("watch => watch.stop()");
        }
    }

    private static void Fail(string[] findings, string title)
    {
        if (findings.Length > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, [title + ":", .. findings.Select(finding => "  " + finding)]));
        }
    }

    private const string Describe = """
        const describe = el => {
          let text = '';
          const label = (el.getAttribute('aria-label') || el.textContent || '').replace(/\s+/g, ' ').trim();
          if (label) text = ` "${label.slice(0, 30)}"`;
          const name = el.id ? `#${el.id}` : el.classList.length ? '.' + [...el.classList].slice(0, 3).join('.') : '';
          return el.localName + name + text;
        };
        """;

    private const string TargetSizes = "() => {" + Describe + """
        const SELECTOR = 'a[href], button, input:not([type=hidden]), select, textarea, summary, ' +
          '[role=button], [role=link], [role=checkbox], [role=radio], [role=switch], [role=tab], ' +
          '[role=menuitem], [role=menuitemcheckbox], [role=menuitemradio], [role=option], [role=slider], [role=combobox], ' +
          '[role=treeitem], [contenteditable]:not([contenteditable=false]), [tabindex]:not([tabindex="-1"])';
        const MIN = 24;
        // An expanded tree item holds the group of its children; its own target is its row.
        const parts = el => el.matches('[role=treeitem]') ? [...el.children].filter(child => !child.matches('[role=group]')) : [el];
        const owns = (el, node) => !!node && el.contains(node) && !(el.matches('[role=treeitem]') && node.closest('[role=group]')?.closest('[role=treeitem]') === el);
        // What a pointer can reach of a box: an ancestor that clips its overflow cuts it, also when it scrolls. Only the
        // ancestors that contain the box clip it: a box in the top layer escapes them all, a fixed one too, and an
        // absolute one escapes those that are not positioned.
        const clip = (el, r) => {
          let { left, top, right, bottom } = r;
          for (let node = el; node.parentElement && node.parentElement !== document.documentElement;) {
            if (node.matches(':modal, :popover-open')) break;
            const position = getComputedStyle(node).position;
            if (position === 'fixed') break;
            let a = node.parentElement;
            if (position === 'absolute') {
              while (a && a !== document.documentElement && getComputedStyle(a).position === 'static' && getComputedStyle(a).transform === 'none') a = a.parentElement;
              if (!a || a === document.documentElement) break;
            }
            const style = getComputedStyle(a);
            // An element with display: contents has no box, so it clips nothing.
            if (style.display !== 'contents' && (style.overflowX !== 'visible' || style.overflowY !== 'visible')) {
              const box = a.getBoundingClientRect();
              left = Math.max(left, box.left + a.clientLeft);
              top = Math.max(top, box.top + a.clientTop);
              right = Math.min(right, box.left + a.clientLeft + a.clientWidth);
              bottom = Math.min(bottom, box.top + a.clientTop + a.clientHeight);
            }
            node = a;
          }
          return { left, top, width: Math.max(0, right - left), height: Math.max(0, bottom - top) };
        };
        // Drawn at all: not hidden, not in a closed details element, not without pointer events.
        const rendered = el => !el.closest('[inert]') && el.checkVisibility({ visibilityProperty: true })
          && getComputedStyle(el).pointerEvents !== 'none';
        const hitRects = el => rendered(el) ? parts(el).flatMap(part => [...part.getClientRects()].map(r => clip(part, r))).filter(r => r.width > 0 && r.height > 0) : [];
        // Where the box is too small, the target is what a pointer hits, as when a pseudo-element widens it: every point
        // of a grid over the smallest allowed square, centred on the element, must reach it or its label.
        const hitSquare = (el, labels) => {
          const box = el.getBoundingClientRect();
          const x = box.left + box.width / 2, y = box.top + box.height / 2, half = MIN / 2 - 0.5;
          for (let i = 0; i < 5; i++) {
            for (let j = 0; j < 5; j++) {
              const hit = document.elementFromPoint(x - half + i * half / 2, y - half + j * half / 2);
              if (!owns(el, hit) && !labels.some(label => label.contains(hit))) return false;
            }
          }
          return true;
        };
        const scrolled = [document.scrollingElement, ...document.querySelectorAll('*')]
          .filter(el => el && (el.scrollHeight > el.clientHeight || el.scrollWidth > el.clientWidth))
          .map(el => [el, el.scrollLeft, el.scrollTop]);
        const findings = [];
        for (const el of document.querySelectorAll(SELECTOR)) {
          if (el.matches(':disabled') || el.closest('[inert]') || !rendered(el) || el.getClientRects().length === 0) continue;
          // In view, so that what clips it is what a person would meet after scrolling to it.
          el.scrollIntoView({ block: 'center', inline: 'center' });
          const rects = hitRects(el);
          const labels = el.matches('input[type=checkbox], input[type=radio]') ? [...el.labels].filter(rendered) : [];
          for (const label of labels) rects.push(...hitRects(label));
          if (rects.some(r => r.width >= MIN && r.height >= MIN) || hitSquare(el, labels)) continue;
          const sizes = rects.length ? rects.map(r => `${r.width.toFixed(1)} by ${r.height.toFixed(1)} px`) : ['no visible box'];
          findings.push(`${describe(el)}: ${sizes.join('; ')}`);
        }
        for (const [el, left, top] of scrolled) el.scrollTo(left, top);
        return findings;
        }
        """;

    private const string HorizontalScroll = "() => {" + Describe + """
        const root = document.documentElement;
        if (root.scrollWidth <= root.clientWidth) return [];
        const scrollsInside = el => {
          for (let node = el.parentElement; node && node !== root; node = node.parentElement) {
            const overflow = getComputedStyle(node).overflowX;
            if (overflow !== 'visible' && overflow !== 'clip') return true;
          }
          return false;
        };
        const outside = new Set([...document.body.querySelectorAll('*')].filter(el => {
          const box = el.getBoundingClientRect();
          return box.width > 0 && (box.right > root.clientWidth + 0.5 || box.left < -0.5) && !scrollsInside(el);
        }));
        const outermost = [...outside].filter(el => !outside.has(el.parentElement));
        return [
          `The page is ${root.scrollWidth} px wide in a viewport of ${root.clientWidth} px. Reaching beyond it:`,
          ...outermost.slice(0, 5).map(el => `${describe(el)}, ${Math.round(el.getBoundingClientRect().width)} px wide`),
        ];
        }
        """;

    private const string Motion = "() => {" + Describe + """
        const findings = [];
        if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
          findings.push('The browser does not report reduced motion.');
        }
        if (getComputedStyle(document.documentElement).scrollBehavior === 'smooth') {
          findings.push('The page scrolls smoothly.');
        }
        const moved = new Set();
        // An animation or a transition of a property that moves or resizes, on an element or a pseudo-element: what
        // the boxes do not show (a pseudo-element, a background that travels, a step between frames that look the same)
        // still runs here. One of colour or opacity alone is not motion.
        const MOVING = /^(transform|translate|rotate|scale|offset|inset|top|right|bottom|left|margin|width|height|inline-size|block-size|min-|max-|grid-template|background-position|mask-position|object-position)/;
        const animated = new Map();
        const properties = animation => animation instanceof CSSTransition ? [animation.transitionProperty]
          : (animation.effect?.getKeyframes() ?? []).flatMap(frame => Object.keys(frame)).filter(key => !['offset', 'easing', 'composite', 'computedOffset'].includes(key))
            .map(key => key.replace(/[A-Z]/g, letter => '-' + letter.toLowerCase()));
        const watchAnimations = () => {
          for (const animation of document.getAnimations()) {
            if (animation.playState !== 'running' || !(animation.effect?.getComputedTiming().activeDuration > 0)) continue;
            const moving = properties(animation).filter(property => MOVING.test(property));
            if (!moving.length) continue;
            const target = animation.effect.target;
            const name = target ? describe(target) + (animation.effect.pseudoElement ?? '') : 'an animation';
            animated.set(name, `${name} animates ${[...new Set(moving)].join(', ')} (${animation.animationName ?? 'a transition'})`);
          }
        };
        let last = new Map();
        let frame;
        const sample = () => {
          const current = new Map();
          for (const el of document.body.querySelectorAll('*')) {
            const box = el.getBoundingClientRect();
            if (!box.width && !box.height) continue;
            const style = getComputedStyle(el);
            const geometry = [box.x, box.y, box.width, box.height, style.transform, style.rotate, style.scale, style.translate].join('|');
            const previous = last.get(el);
            const changed = previous && geometry !== previous.geometry;
            // An instant open or reflow jumps once; motion passes through intermediate frames.
            if (changed && previous.changed) moved.add(el);
            current.set(el, { geometry, changed });
          }
          last = current;
          watchAnimations();
          frame = requestAnimationFrame(sample);
        };
        sample();
        return {
          stop: () => cancelAnimationFrame(frame),
          finish: async () => {
            await new Promise(resolve => setTimeout(resolve, 400));
            // A transition that waits for its delay is running already, so one that starts after the window is seen too.
            watchAnimations();
            const outermost = [...moved].filter(el => !moved.has(el.parentElement));
            return findings.concat(outermost.slice(0, 5).map(el => `${describe(el)} changes geometry across frames`), [...animated.values()].slice(0, 5));
          }
        };
        }
        """;
}
