using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

// Checks the document, as the browser resolves it, for any form control in a field: ids are unique,
// each label's control is the input of its own field, and every id reference finds exactly one element.
public static class FieldIdentity
{
    public static async Task AssertAsync(IPage page)
    {
        string[] findings = await page.EvaluateAsync<string[]>("""
            () => {
              const findings = [];
              const count = id => document.querySelectorAll(`[id="${CSS.escape(id)}"]`).length;
              for (const el of document.querySelectorAll('[id]')) {
                if (count(el.id) > 1) findings.push(`id "${el.id}" is used ${count(el.id)} times`);
              }
              for (const field of document.querySelectorAll('.fl-field')) {
                const label = field.querySelector(':scope > label.fl-field__label');
                const controls = [...field.querySelectorAll('input:not([type=hidden], [hidden]), select, textarea')];
                if (label) {
                  if (!label.control || !field.contains(label.control)) findings.push(`label "${label.textContent.trim()}" names ${label.control?.id ?? 'nothing'}, not its own control`);
                  for (const control of controls) {
                    if (![...control.labels].includes(label)) findings.push(`input #${control.id} is not named by "${label.textContent.trim()}"`);
                  }
                } else if (field.getAttribute('aria-labelledby') !== field.querySelector(':scope > .fl-field__label')?.id) {
                  findings.push(`group "${field.textContent.trim().slice(0, 30)}" is not named by its label`);
                }
                for (const owner of [field, ...controls]) {
                  for (const name of ['aria-describedby', 'aria-labelledby']) {
                    const tokens = (owner.getAttribute(name) ?? '').split(/[ \t\n\f\r]+/).filter(Boolean);
                    if (new Set(tokens).size !== tokens.length) findings.push(`${name} on #${owner.id || owner.className} repeats a reference`);
                    for (const token of tokens) {
                      if (count(token) !== 1) findings.push(`${name} on #${owner.id || owner.className} finds ${count(token)} elements for "${token}"`);
                    }
                  }
                }
              }
              return findings;
            }
            """);
        if (findings.Length > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, ["Fields are not wired to their own controls:", .. findings.Select(finding => "  " + finding)]));
        }
    }
}
