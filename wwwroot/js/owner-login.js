// PIN fields on the login and settings pages: digits only, up to 8, with show/hide eye buttons.
(function () {
  // ---------- PIN inputs: digits only, up to 8 ----------

  function cleanPin(input) {
    const cleaned = input.value.replace(/[^0-9]/g, '').slice(0, 8);
    if (cleaned !== input.value) input.value = cleaned;
  }

  document.querySelectorAll('input[data-pin]').forEach(function (input) {
    input.addEventListener('keydown', function (event) {
      if (event.ctrlKey || event.metaKey || event.altKey) return;
      if (event.key.length === 1 && !/[0-9]/.test(event.key)) event.preventDefault();
    });
    input.addEventListener('input', function () { cleanPin(input); });
    input.addEventListener('paste', function () { setTimeout(function () { cleanPin(input); }, 0); });
    input.addEventListener('drop', function () { setTimeout(function () { cleanPin(input); }, 0); });
    cleanPin(input);
  });

  // ---------- Eye buttons: show or hide the typed PIN ----------

  document.querySelectorAll('[data-pin-toggle]').forEach(function (button) {
    const input = document.getElementById(button.getAttribute('data-pin-toggle'));
    if (!input) return;

    button.addEventListener('click', function () {
      const show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      button.setAttribute('aria-label', show ? 'Hide PIN' : 'Show PIN');
      button.setAttribute('aria-pressed', show ? 'true' : 'false');
      button.querySelector('[data-eye-show]')?.toggleAttribute('hidden', show);
      button.querySelector('[data-eye-hide]')?.toggleAttribute('hidden', !show);
      input.focus();
    });
  });
})();
