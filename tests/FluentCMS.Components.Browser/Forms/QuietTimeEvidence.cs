using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Forms;

internal static class QuietTimeEvidence
{
    internal static Task StartAsync(IPage page, bool traceWrites) => page.EvaluateAsync("""
        traceWrites => {
          if (matchMedia('(scripting: none)').matches) return;
          const field = document.querySelector('#integration-quiet');
          const form = field.form;
          const outputIds = ['integration-change-count', 'integration-last-change', 'integration-model-quiet'];
          const outputs = () => outputIds.map(id => document.getElementById(id).textContent.trim());
          const descriptor = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
          const read = () => {
            const el = document.getElementById(field.id);
            return {sameNode: el === field, type: el.type, value: descriptor.get.call(el), defaultValue: el.defaultValue,
              valid: el.validity.valid, badInput: el.validity.badInput, invalid: el.matches(':invalid'),
              active: document.activeElement?.id, model: outputs()};
          };
          const steps = [];
          const record = (at, details) => {
            if (steps.length < 60) steps.push({t: Math.round(performance.now()), at, ...read(), details});
          };
          for (const kind of ['keydown', 'keyup', 'input', 'change', 'focusin', 'focusout', 'invalid', 'submit']) {
            form.addEventListener(kind, e => {
              if (e.target.id === field.id || (kind === 'submit' && e.target === form))
                record(kind, {key: e.key, inputType: e.inputType, trusted: e.isTrusted, target: e.target.id});
            }, true);
          }
          let previous = JSON.stringify(outputs());
          new MutationObserver(changes => {
            const latest = JSON.stringify(outputs());
            const fieldAttributes = changes.filter(m => m.target === field && m.type === 'attributes').map(m => m.attributeName);
            if (previous !== latest || fieldAttributes.length || !field.isConnected) record('DOM render observed', fieldAttributes);
            previous = latest;
          }).observe(form, {subtree: true, childList: true, characterData: true, attributes: true});
          if (traceWrites) {
            // In the independent witness only; record the genuine setter before and after the original call.
            Object.defineProperty(field, 'value', {configurable: true,
              get() { return descriptor.get.call(this); },
              set(value) {
                record('author value write before', {assigned: value, caller: new Error().stack?.split('\n').slice(1, 5)});
                descriptor.set.call(this, value);
                record('author value write after', {assigned: value});
              }
            });
          }
          window.integrationQuietTrace = {steps, read};
          record('before label');
        }
        """, traceWrites);

    internal static Task<string> ReadAsync(IPage page, bool compact = false) => page.EvaluateAsync<string>("""
        compact => {
          const all = window.integrationQuietTrace?.steps ?? [];
          const lastClear = [...all].reverse().find(step => step.at === 'keyup' && step.details?.key === 'Backspace');
          return JSON.stringify({
            steps: compact ? all.filter(step => step === lastClear || step.at === 'before label' || step.at === 'change'
              || step.at === 'focusout' || step.at === 'DOM render observed' || step.at.startsWith('author value write')) : all,
            end: window.integrationQuietTrace?.read() ?? null,
            nativeBlockers: [...document.querySelectorAll('#integration-form :invalid')].map(el => el.id)
          });
        }
        """, compact).WaitAsync(TimeSpan.FromSeconds(5));
}
