// Keep typed and pasted text inside the characters each field really needs.
(function () {
  const PRODUCT = new RegExp("^[\\p{L}\\p{M}\\p{N} .'()\\-/&]$", "u");
  const ALLOWED = {
    store: new RegExp("^[\\p{L}\\p{M}\\p{N} .'&-]$", "u"),
    product: PRODUCT,
    person: /^[\p{L}\p{M}\p{N} .'-]$/u,
    unit: /^[\p{L}\p{M}\p{N} ]$/u,
    phone: /^[0-9 +]$/,
    note: new RegExp("^[\\p{L}\\p{M}\\p{N} .,'()\\-/&]$", "u"),
    'search-product': PRODUCT,
    'search-customer': /^[\p{L}\p{M}\p{N} .'+-]$/u,
    int: /^[0-9]$/,
    money: /^[0-9.]$/
  };

  function filterValue(raw, kind) {
    const text = String(raw == null ? '' : raw);

    if (kind === 'int') {
      return text.replace(/[^0-9]/g, '');
    }

    if (kind === 'money') {
      let value = text.replace(/[^0-9.]/g, '');
      const dot = value.indexOf('.');
      if (dot !== -1) {
        value = value.slice(0, dot + 1) + value.slice(dot + 1).replace(/\./g, '').slice(0, 2);
      }
      if (value.startsWith('.')) value = '0' + value;
      return value;
    }

    const check = ALLOWED[kind] || ALLOWED.unit;
    let out = '';
    for (const ch of text) {
      if (check.test(ch)) out += ch;
    }
    return out;
  }

  function shorten(text, input) {
    if (input.maxLength > 0 && text.length > input.maxLength) {
      return text.slice(0, input.maxLength);
    }
    return text;
  }

  function cleanInput(input, kind) {
    const cleaned = shorten(filterValue(input.value, kind), input);
    if (cleaned !== input.value) input.value = cleaned;
  }

  function insertAtCaret(input, text, kind) {
    const start = typeof input.selectionStart === 'number' ? input.selectionStart : input.value.length;
    const end = typeof input.selectionEnd === 'number' ? input.selectionEnd : input.value.length;
    const next = input.value.slice(0, start) + text + input.value.slice(end);
    const cleaned = shorten(filterValue(next, kind), input);
    input.value = cleaned;
    const caret = Math.min(cleaned.length, start + text.length);
    try {
      input.setSelectionRange(caret, caret);
    } catch (error) {
      // Some input types do not support caret selection.
    }
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  document.querySelectorAll('input[data-input]').forEach(function (input) {
    const kind = input.getAttribute('data-input');
    if (!kind) return;

    input.addEventListener('keydown', function (event) {
      if (event.ctrlKey || event.metaKey || event.altKey) return;
      if (event.isComposing || event.key === 'Process' || event.key.length !== 1) return;

      const ch = event.key;
      if (kind === 'int') {
        if (!/[0-9]/.test(ch)) event.preventDefault();
        return;
      }
      if (kind === 'money') {
        if (!/[0-9.]/.test(ch)) {
          event.preventDefault();
          return;
        }
        if (ch === '.' && input.value.indexOf('.') !== -1) event.preventDefault();
        return;
      }

      const check = ALLOWED[kind] || ALLOWED.unit;
      if (!check.test(ch)) event.preventDefault();
    });

    input.addEventListener('input', function (event) {
      if (event.isComposing) return;
      cleanInput(input, kind);
    });

    input.addEventListener('compositionend', function () {
      cleanInput(input, kind);
    });

    input.addEventListener('paste', function (event) {
      const data = event.clipboardData || window.clipboardData;
      if (!data) return;
      event.preventDefault();
      const cleaned = filterValue(data.getData('text'), kind);
      if (cleaned) insertAtCaret(input, cleaned, kind);
    });

    input.addEventListener('drop', function () {
      setTimeout(function () { cleanInput(input, kind); }, 0);
    });
  });
})();
