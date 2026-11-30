// The page's save shortcut, as an application has its own: Ctrl+S or Cmd+S submits the form around the focus, or presses
// the save button of a region that is not a form. Focus stays where it is, so a field that updates on change hears nothing.
document.addEventListener('keydown', event => {
  if (!(event.ctrlKey || event.metaKey) || event.altKey || event.shiftKey || event.key.toLowerCase() !== 's') return;
  const scope = event.target.closest?.('[data-gallery-save-shortcut]');
  if (!scope) return;
  event.preventDefault();
  if (scope instanceof HTMLFormElement) scope.requestSubmit();
  else scope.querySelector('[data-gallery-save]:not(:disabled)')?.click();
});

function register(blazor) {
  blazor.registerCustomEventType('flsamplechange', {
    browserEventName: 'change',
    createEventArgs: event => ({ value: event.target.value }),
  });
}

export { register as afterWebStarted, register as afterStarted };
