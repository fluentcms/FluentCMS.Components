export function focusCorrection(id) {
  const control = document.getElementById(id);
  if (control?.closest('#settings-form, #entry-form')) control.focus();
}
