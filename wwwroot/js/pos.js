// Sari-sari POS. The server is the source of truth for prices and stock; this file
// only builds the cart and sends product ids + quantities.
(function () {
  const dataEl = document.getElementById('pos-data');
  const grid = document.getElementById('pos-grid');
  const search = document.getElementById('pos-search');
  const clearSearch = document.getElementById('pos-clear-search');
  const emptyMsg = document.getElementById('pos-empty');
  const cartEl = document.getElementById('pos-cart');
  const cartEmpty = document.getElementById('pos-cart-empty');
  const totalEl = document.getElementById('pos-total');
  const countEl = document.getElementById('pos-item-count');
  const cashInput = document.getElementById('pos-cash');
  const changeEl = document.getElementById('pos-change');
  const roundTip = document.getElementById('pos-round-tip');
  const roundSay = document.getElementById('pos-round-say');
  const roundNote = document.getElementById('pos-round-note');
  const roundApply = document.getElementById('pos-round-apply');
  const checkoutBtn = document.getElementById('pos-checkout');
  const errorEl = document.getElementById('pos-error');
  const customerSelect = document.getElementById('pos-customer');
  const cashPanel = document.getElementById('pos-cash-panel');
  const creditPanel = document.getElementById('pos-credit-panel');
  const kupitPanel = document.getElementById('pos-kupit-panel');
  const kupitNote = document.getElementById('pos-kupit-note');
  const cartSheet = document.getElementById('pos-cart-sheet');
  const cartBackdrop = document.getElementById('pos-cart-backdrop');
  const cartClose = document.getElementById('pos-cart-close');
  const mobileBar = document.getElementById('pos-mobile-bar');
  const mobileTotal = document.getElementById('pos-mobile-total');
  const mobileCount = document.getElementById('pos-mobile-count');
  const openCartBtn = document.getElementById('pos-open-cart');
  const successBanner = document.getElementById('pos-success');
  const successDetail = document.getElementById('pos-success-detail');
  const nextSaleBtn = document.getElementById('pos-next-sale');
  const newCustomerInput = document.getElementById('pos-new-customer');
  const addCustomerBtn = document.getElementById('pos-add-customer');
  const newCustomerMsg = document.getElementById('pos-new-customer-msg');
  const customerChips = document.getElementById('pos-customer-chips');

  if (!dataEl || !grid) return;

  const products = JSON.parse(dataEl.textContent || '[]');
  const byId = new Map(products.map(function (p) { return [p.id, p]; }));

  /** @type {Map<number, number>} productId -> quantity */
  const cart = new Map();
  let activeCategory = '';
  let submitting = false;

  // The home screen can open the POS with a starting mode: cash, utang or kupit.
  const startMode = (dataEl.dataset.mode || 'cash').trim().toLowerCase();
  let payMode = startMode === 'utang' || startMode === 'credit' ? 'credit' : startMode === 'kupit' ? 'kupit' : 'cash';

  const peso = new Intl.NumberFormat('en-PH', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  function money(centavos) { return '₱' + peso.format(centavos / 100); }

  // Short form for amounts in the change tip: ₱4, not ₱4.00.
  function moneyShort(centavos) {
    const decimals = centavos % 100 === 0 ? 0 : 2;
    return '₱' + new Intl.NumberFormat('en-PH', { minimumFractionDigits: decimals, maximumFractionDigits: 2 }).format(centavos / 100);
  }

  function cartTotal() {
    let total = 0;
    cart.forEach(function (qty, id) {
      const product = byId.get(id);
      if (product) total += product.priceCentavos * qty;
    });
    return total;
  }

  function cartCount() {
    let count = 0;
    cart.forEach(function (qty) { count += qty; });
    return count;
  }

  // ---------- Phone cart sheet ----------

  function isCartOpen() {
    return cartSheet && !cartSheet.classList.contains('translate-y-full');
  }

  function openCart() {
    if (!cartSheet) return;
    cartSheet.classList.remove('translate-y-full');
    cartBackdrop?.classList.remove('hidden');
    mobileBar?.classList.add('hidden');
  }

  function closeCart() {
    if (!cartSheet) return;
    cartSheet.classList.add('translate-y-full');
    cartBackdrop?.classList.add('hidden');
    mobileBar?.classList.toggle('hidden', cart.size === 0);
  }

  function checkoutLabel() {
    if (payMode === 'credit') return 'Charge to utang';
    if (payMode === 'kupit') return 'Record kupit';
    return 'Complete sale';
  }

  function showError(message) {
    errorEl.textContent = message;
    errorEl.classList.remove('hidden');
  }

  function hideError() {
    errorEl.classList.add('hidden');
    errorEl.textContent = '';
  }

  // ---------- Product grid ----------

  function renderGrid() {
    const term = (search.value || '').trim().toLowerCase();
    let visible = 0;

    grid.querySelectorAll('.pos-product').forEach(function (tile) {
      const id = Number(tile.dataset.id);
      const product = byId.get(id);
      const inCategory = !activeCategory || product.category === activeCategory;
      const matches = !term
        || product.name.toLowerCase().indexOf(term) !== -1;
      const show = inCategory && matches;

      tile.classList.toggle('hidden', !show);
      if (show) visible++;
    });

    emptyMsg.classList.toggle('hidden', visible > 0);
    clearSearch.classList.toggle('hidden', !term);
  }

  function filterProducts() {
    const term = (search.value || '').trim().toLowerCase();
    return products.filter(function (p) {
      if (activeCategory && p.category !== activeCategory) return false;
      if (!term) return true;
      return p.name.toLowerCase().indexOf(term) !== -1;
    });
  }

  // ---------- Cart ----------

  function addToCart(id) {
    const product = byId.get(id);
    if (!product) return;
    if (product.stockOnHand <= 0) {
      showError(product.name + ' is out of stock.');
      return;
    }

    const next = (cart.get(id) || 0) + 1;
    if (next > product.stockOnHand) {
      showError('Only ' + product.stockOnHand + ' ' + product.unit + ' of ' + product.name + ' left.');
      return;
    }

    cart.set(id, next);
    hideError();
    renderCart();
  }

  function setQuantity(id, qty) {
    const product = byId.get(id);
    if (!product) return;

    if (qty <= 0) {
      cart.delete(id);
    } else if (qty > product.stockOnHand) {
      cart.set(id, product.stockOnHand);
      showError('Only ' + product.stockOnHand + ' ' + product.unit + ' left.');
    } else {
      cart.set(id, qty);
      hideError();
    }

    renderCart();
  }

  function renderCart() {
    cartEl.querySelectorAll('.pos-line').forEach(function (el) { el.remove(); });

    if (cart.size === 0) {
      cartEmpty.classList.remove('hidden');
    } else {
      cartEmpty.classList.add('hidden');

      cart.forEach(function (qty, id) {
        const product = byId.get(id);
        if (!product) return;

        const line = document.createElement('div');
        line.className = 'pos-line flex items-center gap-2 px-3 py-2.5';
        line.innerHTML =
          '<div class="min-w-0 flex-1">' +
            '<p class="truncate text-sm font-semibold"></p>' +
            '<p class="tabular text-xs text-ink-soft"></p>' +
          '</div>' +
          '<div class="flex items-center gap-1">' +
            '<button type="button" data-step="-1" class="btn-ghost h-8! w-8! px-0! py-0! text-base leading-none" aria-label="Less">&minus;</button>' +
            '<span class="tabular w-8 text-center text-sm font-bold" data-qty></span>' +
            '<button type="button" data-step="1" class="btn-ghost h-8! w-8! px-0! py-0! text-base leading-none" aria-label="More">+</button>' +
          '</div>' +
          '<div class="w-20 text-right">' +
            '<p class="tabular text-sm font-bold"></p>' +
            '<button type="button" data-remove class="text-[11px] font-semibold text-ink-soft hover:text-red-600">remove</button>' +
          '</div>';

        line.querySelector('p.font-semibold').textContent = product.name;
        line.querySelector('p.text-ink-soft').textContent = money(product.priceCentavos) + ' each';
        line.querySelector('[data-qty]').textContent = qty;
        line.querySelector('.w-20 p').textContent = money(product.priceCentavos * qty);

        line.querySelector('[data-step="-1"]').addEventListener('click', function () {
          setQuantity(id, (cart.get(id) || 0) - 1);
        });
        line.querySelector('[data-step="1"]').addEventListener('click', function () {
          setQuantity(id, (cart.get(id) || 0) + 1);
        });
        line.querySelector('[data-remove]').addEventListener('click', function () {
          setQuantity(id, 0);
        });

        cartEl.appendChild(line);
      });
    }

    const total = cartTotal();
    const count = cartCount();
    totalEl.textContent = money(total);
    countEl.textContent = count + (count === 1 ? ' item' : ' items');
    checkoutBtn.disabled = count === 0 || submitting;
    updateChange();

    // Behind the phone bar: mirror the total so it is readable without opening the cart.
    if (mobileTotal) mobileTotal.textContent = money(total);
    if (mobileCount) mobileCount.textContent = count + (count === 1 ? ' item' : ' items');
    if (mobileBar && !isCartOpen()) mobileBar.classList.toggle('hidden', count === 0);
  }

  const quickButtons = Array.from(document.querySelectorAll('.pos-quick'));
  const nextQuick = document.getElementById('pos-quick-next');
  const standardCashPills = [2000, 5000, 10000, 20000, 50000, 100000];

  // Only show cash pills above the total. Equal or smaller amounts are covered by Exact.
  // Also add one pill for the next ₱50 when the total is not a standard bill.
  function updateQuickPills(total) {
    quickButtons.forEach(function (btn) {
      if (btn === nextQuick || btn.dataset.amount === 'exact') return;
      const amount = Math.round((parseFloat(btn.dataset.amount || '0') || 0) * 100);
      btn.classList.toggle('hidden', amount <= total);
    });

    if (!nextQuick) return;
    const nextFifty = (Math.floor(total / 5000) + 1) * 5000;
    const showNext = total > 0
      && standardCashPills.indexOf(total) === -1
      && standardCashPills.indexOf(nextFifty) === -1;
    if (showNext) {
      nextQuick.dataset.amount = String(nextFifty / 100);
      nextQuick.textContent = String(nextFifty / 100);
      nextQuick.classList.remove('hidden');
    } else {
      nextQuick.dataset.amount = '';
      nextQuick.textContent = '';
      nextQuick.classList.add('hidden');
    }
  }

  let roundSuggestion = null;

  // Ask for a small extra amount so the change lands on a whole ₱10 (₱20, ₱30, ₱50...).
  function findRoundChange(change) {
    if (change <= 0) return null;
    const step = 1000; // ₱10
    if (change % step === 0) return null;
    const target = Math.ceil(change / step) * step;
    return { extra: target - change, change: target };
  }

  function updateRoundTip(total, cash) {
    if (!roundTip) return;
    roundSuggestion = total > 0 ? findRoundChange(cash - total) : null;
    if (!roundSuggestion) {
      roundTip.classList.add('hidden');
      return;
    }

    const extra = moneyShort(roundSuggestion.extra);
    const rounded = moneyShort(roundSuggestion.change);
    if (roundSay) roundSay.textContent = 'May ' + extra + ' ka? Para ' + rounded + ' na lang ang sukli.';
    if (roundNote) roundNote.textContent = 'Ask for ' + extra + ' more, then give ' + rounded + ' change.';
    if (roundApply) roundApply.textContent = 'Add ' + extra + ' to cash';
    roundTip.classList.remove('hidden');
  }

  function updateChange() {
    const total = cartTotal();
    const cash = Math.round((parseFloat(cashInput.value) || 0) * 100);
    const change = cash - total;
    changeEl.textContent = money(change > 0 ? change : 0);
    changeEl.classList.toggle('text-brand-300', change < 0);
    updateQuickPills(total);
    updateRoundTip(total, cash);
  }

  // ---------- Interaction ----------

  grid.addEventListener('click', function (event) {
    const tile = event.target.closest('.pos-product');
    if (tile) addToCart(Number(tile.dataset.id));
  });

  search.addEventListener('input', renderGrid);

  search.addEventListener('keydown', function (event) {
    if (event.key === 'Enter') {
      event.preventDefault();
      const matches = filterProducts().filter(function (p) { return p.stockOnHand > 0; });
      if (matches.length > 0) {
        addToCart(matches[0].id);
        search.select();
      } else {
        showError('No available product matches "' + search.value.trim() + '".');
      }
    } else if (event.key === 'Escape') {
      search.value = '';
      renderGrid();
    }
  });

  clearSearch.addEventListener('click', function () {
    search.value = '';
    search.focus();
    renderGrid();
  });

  document.getElementById('pos-categories').addEventListener('click', function (event) {
    const chip = event.target.closest('.pos-chip');
    if (!chip) return;

    activeCategory = chip.dataset.category || '';
    document.querySelectorAll('.pos-chip').forEach(function (el) {
      const active = el === chip;
      el.classList.toggle('bg-ink', active);
      el.classList.toggle('text-paper', active);
      el.classList.toggle('bg-white', !active);
      el.classList.toggle('text-ink-soft', !active);
      el.classList.toggle('ring-1', !active);
      el.classList.toggle('ring-paper-dark', !active);
    });
    renderGrid();
  });

  document.getElementById('pos-clear-cart').addEventListener('click', function () {
    cart.clear();
    hideError();
    renderCart();
  });

  openCartBtn?.addEventListener('click', openCart);
  cartClose?.addEventListener('click', closeCart);
  cartBackdrop?.addEventListener('click', closeCart);

  document.addEventListener('keydown', function (event) {
    if (event.key === 'Escape') closeCart();
  });

  cashInput.addEventListener('input', updateChange);

  roundApply?.addEventListener('click', function () {
    if (!roundSuggestion) return;
    const cash = Math.round((parseFloat(cashInput.value) || 0) * 100);
    cashInput.value = ((cash + roundSuggestion.extra) / 100).toFixed(2);
    updateChange();
  });

  document.querySelectorAll('.pos-quick').forEach(function (btn) {
    btn.addEventListener('click', function () {
      if (btn.dataset.amount === 'exact') {
        cashInput.value = (cartTotal() / 100).toFixed(2);
      } else {
        cashInput.value = btn.dataset.amount;
      }
      updateChange();
    });
  });

  function setPayMode(mode) {
    payMode = mode;
    document.querySelectorAll('.pos-paymode').forEach(function (el) {
      const active = el.dataset.paymode === mode;
      el.classList.toggle('bg-ink', active);
      el.classList.toggle('text-paper', active);
      el.classList.toggle('shadow-sm', active);
      el.classList.toggle('text-ink-soft', !active);
      el.classList.toggle('hover:text-ink', !active);
    });
    cashPanel.classList.toggle('hidden', payMode !== 'cash');
    creditPanel.classList.toggle('hidden', payMode !== 'credit');
    kupitPanel.classList.toggle('hidden', payMode !== 'kupit');
    checkoutBtn.textContent = checkoutLabel();
  }

  document.querySelectorAll('.pos-paymode').forEach(function (btn) {
    btn.addEventListener('click', function () {
      setPayMode(btn.dataset.paymode);
      hideError();
    });
  });

  // ---------- Frequent customer chips ----------

  function setActiveChip(customerId) {
    document.querySelectorAll('.pos-customer-chip').forEach(function (chip) {
      const active = !!customerId && chip.dataset.customerId === String(customerId);
      chip.classList.toggle('bg-ink', active);
      chip.classList.toggle('text-paper', active);
      chip.classList.toggle('border-ink', active);
      chip.classList.toggle('bg-white', !active);
      chip.classList.toggle('text-ink', !active);
      chip.classList.toggle('border-paper-dark', !active);
    });
  }

  customerChips?.addEventListener('click', function (event) {
    const chip = event.target.closest('.pos-customer-chip');
    if (!chip || !customerSelect) return;
    customerSelect.value = chip.dataset.customerId || '';
    setActiveChip(customerSelect.value);
    hideError();
  });

  customerSelect?.addEventListener('change', function () {
    setActiveChip(customerSelect.value);
    hideError();
  });

  // ---------- Add a customer without leaving the sale ----------

  function showCustomerMsg(text, ok) {
    if (!newCustomerMsg) return;
    newCustomerMsg.textContent = text;
    newCustomerMsg.className = 'mt-1.5 text-xs font-semibold ' + (ok ? 'text-leaf-700' : 'text-chili-600');
  }

  async function addCustomer() {
    if (!newCustomerInput || !customerSelect) return;
    const name = (newCustomerInput.value || '').trim();
    if (!name) {
      showCustomerMsg("Enter the customer's name.", false);
      newCustomerInput.focus();
      return;
    }

    const token = document.querySelector('input[name="__RequestVerificationToken"]');
    if (addCustomerBtn) addCustomerBtn.disabled = true;

    try {
      const body = new FormData();
      body.append('name', name);
      const response = await fetch('?handler=AddCustomer', {
        method: 'POST',
        headers: {
          'RequestVerificationToken': token ? token.value : ''
        },
        body: body
      });

      if (!response.ok) {
        throw new Error('Could not add the customer (HTTP ' + response.status + ').');
      }

      const result = await response.json();
      if (!result.success) {
        showCustomerMsg(result.error || 'Could not add the customer.', false);
        return;
      }

      const option = document.createElement('option');
      option.value = result.id;
      option.textContent = result.name;
      customerSelect.appendChild(option);
      customerSelect.value = String(result.id);
      setActiveChip(null);
      newCustomerInput.value = '';
      showCustomerMsg(result.name + ' added and selected.', true);
      hideError();
    } catch (error) {
      showCustomerMsg(error.message || 'Could not add the customer.', false);
    } finally {
      if (addCustomerBtn) addCustomerBtn.disabled = false;
    }
  }

  addCustomerBtn?.addEventListener('click', addCustomer);
  newCustomerInput?.addEventListener('keydown', function (event) {
    if (event.key === 'Enter') {
      event.preventDefault();
      addCustomer();
    }
  });

  // ---------- Checkout ----------

  // Stay on the POS after a sale so the next customer is one tap away.
  function finishSale(result, total, lines) {
    lines.forEach(function (line) {
      const product = byId.get(line.productId);
      if (!product) return;
      product.stockOnHand = Math.max(0, product.stockOnHand - line.quantity);

      const tile = grid.querySelector('.pos-product[data-id="' + line.productId + '"]');
      if (!tile) return;
      const label = tile.querySelector('[data-stock-label]');
      if (label) label.textContent = product.stockOnHand + ' ' + product.unit + ' left';
      tile.disabled = product.stockOnHand <= 0;
    });

    cart.clear();
    if (cashInput) cashInput.value = '';
    hideError();
    renderCart();
    updateChange();

    if (successBanner) {
      successDetail.textContent =
        (result.reference ? result.reference + ' · ' : '') + money(total) + ' saved.';
      successBanner.classList.remove('hidden');
      window.scrollTo(0, 0);
    }
  }

  nextSaleBtn?.addEventListener('click', function () {
    successBanner?.classList.add('hidden');
    search.focus();
  });

  checkoutBtn.addEventListener('click', async function () {
    if (submitting || cart.size === 0) return;

    const total = cartTotal();
    const lines = Array.from(cart, function (entry) {
      return { productId: entry[0], quantity: entry[1] };
    });

    const payload = {
      lines: lines,
      cashTenderedCentavos: 0,
      customerId: null,
      method: payMode === 'credit' ? 'utang' : payMode === 'kupit' ? 'kupit' : 'cash',
      note: null
    };

    if (payMode === 'credit') {
      const customerId = customerSelect.value;
      if (!customerId) {
        showError('Choose which customer owes this sale.');
        customerSelect.focus();
        return;
      }
      payload.customerId = Number(customerId);
    } else if (payMode === 'kupit') {
      // Optional: who in the household took it, so stock has a name attached.
      const note = (kupitNote.value || '').trim();
      payload.note = note || null;
    } else {
      const cash = Math.round((parseFloat(cashInput.value) || 0) * 100);
      if (cash < total) {
        showError('Cash received is less than the total.');
        cashInput.focus();
        return;
      }
      payload.cashTenderedCentavos = cash;
    }

    const token = document.querySelector('input[name="__RequestVerificationToken"]');
    submitting = true;
    checkoutBtn.disabled = true;
    checkoutBtn.textContent = 'Saving…';
    hideError();

    try {
      const response = await fetch('?handler=Checkout', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'RequestVerificationToken': token ? token.value : ''
        },
        body: JSON.stringify(payload)
      });

      if (!response.ok) {
        throw new Error('The server rejected the sale (HTTP ' + response.status + ').');
      }

      const result = await response.json();
      if (!result.success) {
        showError(result.error || 'Could not save the sale.');
        return;
      }

      finishSale(result, total, lines);
    } catch (error) {
      showError(error.message || 'Network problem — the sale was not saved.');
    } finally {
      submitting = false;
      checkoutBtn.disabled = cart.size === 0;
      checkoutBtn.textContent = checkoutLabel();
    }
  });

  setPayMode(payMode);
  setActiveChip(customerSelect ? customerSelect.value : '');
  renderGrid();
  renderCart();
})();
