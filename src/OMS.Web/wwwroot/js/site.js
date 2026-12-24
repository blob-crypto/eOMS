// Auto-submit selects marked data-autosubmit (company switcher).
document.querySelectorAll('select[data-autosubmit]').forEach(s => s.addEventListener('change', () => s.form.submit()));

// Tiny dependency-free SVG charts for the dashboard.
const NS = 'http://www.w3.org/2000/svg';
function el(name, attrs, text) {
    const e = document.createElementNS(NS, name);
    for (const k in attrs) e.setAttribute(k, attrs[k]);
    if (text !== undefined) e.textContent = text;
    return e;
}
function niceMax(v) { if (v <= 0) return 1; const p = Math.pow(10, Math.floor(Math.log10(v))); return Math.ceil(v / p) * p; }

// Portal colours: keep in step with .badge-portal-* in site.css (OFFLINE and unknown stay neutral).
const PORTAL_COLORS = { LAZADA: '#0d6efd', SHOPEE: '#dc3545', TIKTOK: '#8c959d', SHOPIFY: '#ffc107', WOOCOMMERCE: '#7f54b3', ZALORA: '#343a40', OFFLINE: '#adb5bd' };
function drawBars(box, labels, values, fmt, color, empty = 'No orders yet', whole = false) {
    const W = 600, H = 260, L = 55, R = 10, T = 10, B = 40;
    const svg = el('svg', { viewBox: `0 0 ${W} ${H}`, preserveAspectRatio: 'none' });
    // Counts get a top that divides into four whole steps.
    const top = niceMax(Math.max(0, ...values));
    const max = whole ? Math.ceil(top / 4) * 4 : top, plotH = H - T - B, plotW = W - L - R;
    for (let i = 0; i <= 4; i++) {
        const y = T + plotH - (plotH * i / 4);
        svg.append(el('line', { x1: L, x2: W - R, y1: y, y2: y, stroke: '#e2e8f0' }));
        svg.append(el('text', { x: L - 6, y: y + 4, 'text-anchor': 'end', 'font-size': 11, fill: '#64748b' }, fmt(max * i / 4)));
    }
    const n = values.length, slot = plotW / Math.max(n, 1), bw = Math.min(slot * 0.7, 48);
    const step = Math.ceil(n / 8);
    values.forEach((v, i) => {
        const h = plotH * v / max, x = L + slot * i + (slot - bw) / 2;
        const r = el('rect', { x, y: T + plotH - h, width: bw, height: Math.max(h, 0), fill: Array.isArray(color) ? color[i] : color, rx: 2 });
        r.append(el('title', {}, `${labels[i]}: ${fmt(v)}`));
        svg.append(r);
        if (i % step === 0) svg.append(el('text', { x: x + bw / 2, y: H - B + 16, 'text-anchor': 'middle', 'font-size': 11, fill: '#64748b' }, labels[i]));
    });
    if (values.every(v => v === 0))
        svg.append(el('text', { x: W / 2, y: T + plotH / 2, 'text-anchor': 'middle', class: 'chart-empty' }, empty));
    box.replaceChildren(svg);
}

// Stacked bars: one column per label, one coloured segment per portal (series = [{ name, color, values }], in stacking order from the bottom).
function drawStacked(box, labels, series, fmt, empty = 'No orders yet') {
    const W = 600, H = 260, L = 55, R = 10, T = 10, B = 40;
    const svg = el('svg', { viewBox: `0 0 ${W} ${H}`, preserveAspectRatio: 'none' });
    const totals = labels.map((_, i) => series.reduce((s, x) => s + x.values[i], 0));
    const max = Math.ceil(niceMax(Math.max(0, ...totals)) / 4) * 4, plotH = H - T - B, plotW = W - L - R;
    for (let i = 0; i <= 4; i++) {
        const y = T + plotH - (plotH * i / 4);
        svg.append(el('line', { x1: L, x2: W - R, y1: y, y2: y, stroke: '#e2e8f0' }));
        svg.append(el('text', { x: L - 6, y: y + 4, 'text-anchor': 'end', 'font-size': 11, fill: '#64748b' }, fmt(max * i / 4)));
    }
    const n = labels.length, slot = plotW / Math.max(n, 1), bw = Math.min(slot * 0.7, 48), step = Math.ceil(n / 8);
    labels.forEach((label, i) => {
        const x = L + slot * i + (slot - bw) / 2;
        let y = T + plotH;
        series.forEach(s => {
            const v = s.values[i];
            if (!v) return;
            const h = plotH * v / max;
            y -= h;
            const r = el('rect', { x, y, width: bw, height: h, fill: s.color, stroke: '#fff', 'stroke-width': 0.5 });
            r.append(el('title', {}, `${label} - ${s.name}: ${fmt(v)}`));
            svg.append(r);
        });
        if (i % step === 0) svg.append(el('text', { x: x + bw / 2, y: H - B + 16, 'text-anchor': 'middle', 'font-size': 11, fill: '#64748b' }, label));
    });
    if (totals.every(v => v === 0))
        svg.append(el('text', { x: W / 2, y: T + plotH / 2, 'text-anchor': 'middle', class: 'chart-empty' }, empty));
    box.replaceChildren(svg);
    // Legend under the chart: only the portals that have orders in the range.
    if (box.nextElementSibling?.matches('.chart-legend')) box.nextElementSibling.remove();
    const used = series.filter(s => s.values.some(v => v > 0));
    if (used.length) {
        const legend = document.createElement('div');
        legend.className = 'chart-legend';
        used.forEach(s => {
            const item = document.createElement('span');
            const dot = document.createElement('i');
            dot.style.background = s.color;
            item.append(dot, s.name);
            legend.append(item);
        });
        box.after(legend);
    }
}

const dataEl = document.getElementById('dashboard-data');
if (dataEl) {
    const d = JSON.parse(dataEl.textContent);
    const fmt = v => v.toLocaleString(undefined, { maximumFractionDigits: 0 });
    // Daily orders: stacked by portal (same portals and colours as Orders by portal).
    drawStacked(document.getElementById('chart-daily'), d.daily.map(x => x.label),
        d.channels.map(c => ({ name: c.channel, color: PORTAL_COLORS[c.channel.toUpperCase()] || '#14213d', values: d.daily.map(x => (x.by || {})[c.channel] || 0) })), fmt);
    drawBars(document.getElementById('chart-channel'), d.channels.map(x => x.channel), d.channels.map(x => x.orders), fmt, d.channels.map(x => PORTAL_COLORS[(x.channel || '').toUpperCase()] || '#14213d'), 'No orders yet', true);
}

// Confirm before submitting forms marked data-confirm.
document.querySelectorAll('form[data-confirm]').forEach(f => f.addEventListener('submit', e => { if (!confirm(f.dataset.confirm)) e.preventDefault(); }));
// A Delete button the record is not allowed to use (data-blocked holds the reason) tells the user why instead of submitting.
document.querySelectorAll("[data-blocked]:not([data-blocked=\"\"])").forEach(b => b.addEventListener("click", e => { e.preventDefault(); alert(b.dataset.blocked); }));

// Tick boxes in a list: data-check-all="name" ticks every box of that name; data-check-count="name" shows how many are ticked.
// The ticked values are remembered (sessionStorage, per screen, company and box name) so they survive a processing run, a refresh,
// paging and filtering; on submit, remembered values not on the current page are posted as hidden inputs.
// data-check-select="name" buttons tick every box on the page; data-check-clear="name" buttons clear the whole remembered selection.
document.querySelectorAll('input[data-check-all]').forEach(all => {
    const name = all.dataset.checkAll, boxes = [...document.querySelectorAll(`input[type="checkbox"][name="${name}"]`)];
    const count = document.querySelector(`[data-check-count="${name}"]`);
    const form = all.closest('form');
    const company = form?.querySelector('input[name="companyId"]')?.value || '';
    const key = `oms.sel.${location.pathname}.${company}.${name}`;
    let saved = new Set();
    try { saved = new Set(JSON.parse(sessionStorage.getItem(key) || '[]')); } catch { }
    boxes.forEach(b => { if (saved.has(b.value)) b.checked = true; });
    const store = () => {
        boxes.forEach(b => b.checked ? saved.add(b.value) : saved.delete(b.value));
        try { sessionStorage.setItem(key, JSON.stringify([...saved])); } catch { }
    };
    const refresh = () => {
        store();
        const n = boxes.filter(b => b.checked).length;
        all.checked = n > 0 && n === boxes.length;
        all.indeterminate = n > 0 && n < boxes.length;
        if (count) count.textContent = saved.size > n ? `${saved.size} selected (${n} on this page)` : `${n} selected`;
    };
    all.addEventListener('change', () => { boxes.forEach(b => b.checked = all.checked); refresh(); });
    boxes.forEach(b => b.addEventListener('change', refresh));
    document.querySelectorAll(`[data-check-select="${name}"]`).forEach(btn => btn.addEventListener('click', () => { boxes.forEach(b => b.checked = true); refresh(); }));
    document.querySelectorAll(`[data-check-clear="${name}"]`).forEach(btn => btn.addEventListener('click', () => { boxes.forEach(b => b.checked = false); saved.clear(); refresh(); }));
    form?.addEventListener('submit', () => {
        store();
        const onPage = new Set(boxes.map(b => b.value));
        form.querySelectorAll('input[data-check-extra]').forEach(h => h.remove());
        saved.forEach(v => {
            if (onPage.has(v)) return;
            const h = document.createElement('input');
            h.type = 'hidden'; h.name = name; h.value = v; h.setAttribute('data-check-extra', '');
            form.appendChild(h);
        });
    });
    refresh();
});

// "Clear" next to a file input: empties the chooser and, when the form has a "clear current image" checkbox, ticks it.
document.querySelectorAll('[data-clear-file]').forEach(b => b.addEventListener('click', () => {
    const form = b.closest('form');
    form.querySelector('input[type=file]').value = '';
    const box = form.querySelector('input[name=RemoveImage][type=checkbox]');
    if (box) box.checked = true;
}));

// Sidebar: groups remember open/closed (localStorage); the whole sidebar collapses to icons (cookie, so the server renders it without a flash).
const shell = document.getElementById('oms-shell');
const groups = [...document.querySelectorAll('details.oms-group')];
function restoreGroups() {
    groups.forEach(d => {
        const saved = localStorage.getItem('oms.nav.' + d.dataset.group);
        if (d.querySelector('.nav-link.active') || saved === 'open') d.open = true;
        else if (saved === 'closed') d.open = false;
    });
}
if (shell && !shell.classList.contains('collapsed')) restoreGroups();
groups.forEach(d => d.addEventListener('toggle', () => {
    if (!shell.classList.contains('collapsed')) localStorage.setItem('oms.nav.' + d.dataset.group, d.open ? 'open' : 'closed');
}));
document.querySelectorAll('[data-nav-toggle]').forEach(b => b.addEventListener('click', () => {
    const c = shell.classList.toggle('collapsed');
    document.cookie = 'oms_nav=' + (c ? 'c' : 'e') + '; path=/; max-age=31536000; samesite=lax; secure';
    if (c) groups.forEach(d => { d.open = true; });   // icon-only mode shows every entry
    else { groups.forEach(d => { d.open = false; }); restoreGroups(); }
}));

// Country select: show the chosen country's code (data-code of the option) in the disabled input whose id is in data-country-select.
// With data-currency-target, picking a country also shows the option's data-currency in that (disabled) input.
document.querySelectorAll('select[data-country-select]').forEach(s => {
    const out = document.getElementById(s.dataset.countrySelect);
    const sync = () => { if (out) out.value = s.selectedOptions[0]?.dataset.code || ''; };
    s.addEventListener('change', () => {
        sync();
        const money = document.getElementById(s.dataset.currencyTarget), code = s.selectedOptions[0]?.dataset.currency;
        if (money) money.value = code || money.defaultValue;   // no currency for the country: the stored one stays
    });
});

// Order entry: item rows with available quantity; sales orders also have price and amount (purchase orders have no prices).
(function () {
    const form = document.querySelector('form[data-so-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('so-data').textContent);
    const byId = new Map(data.items.map(i => [i.id.toUpperCase(), i]));
    const body = form.querySelector('[data-so-lines]'), totalEl = form.querySelector('[data-so-total]');
    const fmt = (n, d) => n.toLocaleString(undefined, { minimumFractionDigits: d, maximumFractionDigits: d });
    const priced = !data.incoming;

    // Bundles of the chosen web store come before the items, except on a saved sales line that still names its own item.
    const storeSel = form.querySelector('#Input_WebStoreId');
    const bundles = new Map((data.bundles || []).map(b => [`${b.store}|${b.item.id}`.toUpperCase(), b.item]));
    const itemOf = tr => {
        const typed = tr.querySelector('.so-item').value.trim().toUpperCase();
        const bundle = storeSel && typed !== tr.dataset.saved && bundles.get(`${storeSel.value}|${typed}`.toUpperCase());
        return bundle || byId.get(typed);
    };
    // The item list also offers the web store's bundle numbers that are not items.
    function fillBundleOptions() {
        const list = form.querySelector('#so-items');
        if (!list || !storeSel) return;
        list.querySelectorAll('[data-bundle]').forEach(o => o.remove());
        (data.bundles || []).filter(b => b.store.toUpperCase() === storeSel.value.toUpperCase() && !byId.has(b.item.id.toUpperCase())).forEach(b => {
            const o = new Option(b.item.name, b.item.id);
            o.dataset.bundle = '';
            list.append(o);
        });
    }
    const factorOf = (it, tr) => it?.uoms.find(u => u.uom === tr.querySelector('.so-uom').value)?.factor ?? 1;
    // Offer the picked item's own units; keep the current choice if it is still one of them.
    function fillUoms(tr, wanted) {
        const sel = tr.querySelector('.so-uom'), it = itemOf(tr);
        const keep = wanted || sel.value;
        sel.replaceChildren(...(it ? it.uoms : []).map(u => new Option(u.factor === 1 ? u.uom : `${u.uom} (${u.factor})`, u.uom)));
        if (it && it.uoms.some(u => u.uom === keep)) sel.value = keep;
        else if (it && wanted) { sel.append(new Option(`${wanted} (not defined)`, wanted)); sel.value = wanted; }
    }
    // Draft sales orders: offer the customer lot refs the picked item has in stock (optional); a saved one that is gone stays selectable.
    function fillLots(tr, wanted) {
        const sel = tr.querySelector('.so-lot'), it = itemOf(tr);
        if (!sel) return;
        const keep = wanted || sel.value, refs = it?.lotRefs ?? [];
        sel.replaceChildren(new Option('(none)', ''), ...refs.map(r => new Option(r, r)));
        if (refs.includes(keep)) sel.value = keep;
        else if (wanted) { sel.append(new Option(`${wanted} (not in stock)`, wanted)); sel.value = wanted; }
    }
    // Draft sales orders: offer the expiration dates the picked item has in stock (optional); a saved one that is gone stays selectable.
    function fillExpiry(tr, wanted) {
        const sel = tr.querySelector('.so-exp'), it = itemOf(tr);
        if (!sel) return;
        const keep = wanted || sel.value, dates = it?.expiries ?? [];
        sel.replaceChildren(new Option('(none)', ''), ...dates.map(d => new Option(d, d)));
        if (dates.includes(keep)) sel.value = keep;
        else if (wanted) { sel.append(new Option(`${wanted} (not in stock)`, wanted)); sel.value = wanted; }
    }
    // Default price = RSP (per base unit) x factor; a price typed by the user is left alone.
    function defaultPrice(tr) {
        const it = itemOf(tr), price = tr.querySelector('.so-price');
        if (!priced || !it || (price.value !== '' && price.value !== tr.dataset.auto)) return;
        price.value = tr.dataset.auto = (it.price * factorOf(it, tr)).toFixed(2);
    }
    function recalc() {
        let total = 0;
        body.querySelectorAll('tr').forEach(tr => {
            const it = itemOf(tr);
            const qty = parseInt(tr.querySelector('.so-qty').value, 10) || 0;
            const base = qty * factorOf(it, tr);
            tr.querySelector('.so-base').textContent = it && qty ? `${fmt(base, 0)} ${it.uom}` : '';
            tr.querySelector('.so-name').textContent = it ? it.name : (tr.querySelector('.so-item').value.trim() ? 'Not an active item of this company' : '');
            tr.querySelector('.so-name').classList.toggle('text-danger', !it && tr.querySelector('.so-item').value.trim() !== '');
            const av = tr.querySelector('.so-avail');
            av.textContent = it ? `${fmt(it.available, 0)} ${it.uom}` : '';
            const short = !data.incoming && !!it && base > it.available;   // incoming orders add stock, so there is nothing to run short of
            av.classList.toggle('text-danger', short);
            av.title = short ? `Ordering ${fmt(base - it.available, 0)} ${it.uom} more than available` : '';
            if (!priced) return;
            const amt = qty * (parseFloat(tr.querySelector('.so-price').value) || 0); total += amt;
            tr.querySelector('.so-amt').textContent = it || qty ? fmt(amt, 2) : '';
        });
        if (priced) totalEl.textContent = fmt(total, 2);
    }
    function reindex() {
        body.querySelectorAll('tr').forEach((tr, i) => {
            tr.querySelector('.so-item').name = `Lines[${i}].ItemNo`;
            tr.querySelector('.so-source').name = `Lines[${i}].SourceLineNo`;
            tr.querySelector('.so-qty').name = `Lines[${i}].Quantity`;
            tr.querySelector('.so-uom').name = `Lines[${i}].UOM`;
            if (data.lotRefs) tr.querySelector('.so-lot').name = `Lines[${i}].CustomerLotRef`;
            if (data.lotRefs) tr.querySelector('.so-exp').name = `Lines[${i}].ExpirationDate`;
            if (priced) tr.querySelector('.so-price').name = `Lines[${i}].UnitPrice`;
        });
    }
    function addRow(line) {
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input type="hidden" class="so-source" /><input class="form-control form-control-sm so-item" list="so-items" autocomplete="off" /></td>' +
            '<td class="so-name small"></td><td class="text-end so-avail small"></td>' +
            '<td><input type="number" min="1" step="1" class="form-control form-control-sm so-qty" /></td>' +
            '<td><select class="form-select form-select-sm so-uom"></select></td><td class="text-end so-base small"></td>' +
            (data.lotRefs ? '<td><select class="form-select form-select-sm so-lot" aria-label="Customer lot ref"></select></td>' : '') +
            (data.lotRefs ? '<td><select class="form-select form-select-sm so-exp" aria-label="Expiration date"></select></td>' : '') +
            (priced ? '<td><input type="number" min="0" step="0.01" class="form-control form-control-sm so-price" /></td><td class="text-end so-amt"></td>' : '') +
            '<td><button type="button" class="btn btn-sm btn-outline-danger so-del" title="Remove">&times;</button></td>';
        if (line) {
            tr.querySelector('.so-item').value = line.itemNo || '';
            if (!data.lotRefs && line.sourceLineNo != null) tr.dataset.saved = (line.itemNo || '').toUpperCase();
            tr.querySelector('.so-source').value = line.sourceLineNo ?? '';
            if (line.quantity != null) tr.querySelector('.so-qty').value = line.quantity;
            if (priced && line.unitPrice != null) tr.querySelector('.so-price').value = line.unitPrice;
        }
        fillUoms(tr, line?.uom);
        fillLots(tr, line?.customerLotRef);
        fillExpiry(tr, line?.expirationDate);
        // A saved price that is still the default keeps following the unit; any other price is left as typed.
        const it = itemOf(tr), price = tr.querySelector('.so-price');
        if (priced && it && price.value !== '' && Number(price.value) === Number((it.price * factorOf(it, tr)).toFixed(2))) tr.dataset.auto = price.value;
        body.append(tr); reindex(); recalc();
        return tr;
    }
    body.addEventListener('input', e => {
        const tr = e.target.closest('tr');
        if (e.target.classList.contains('so-item')) {
            // Picking an item offers its units and fills a quantity of 1 (and, on sales orders, the default price).
            fillUoms(tr);
            fillLots(tr);
            fillExpiry(tr);
            defaultPrice(tr);
            const qty = tr.querySelector('.so-qty');
            if (itemOf(tr) && qty.value === '') qty.value = 1;
        }
        if (e.target.classList.contains('so-uom')) defaultPrice(tr);
        recalc();
    });
    body.addEventListener('click', e => {
        if (!e.target.classList.contains('so-del')) return;
        e.target.closest('tr').remove();
        if (!body.children.length) addRow();
        reindex(); recalc();
    });
    form.querySelector('[data-so-add]').addEventListener('click', () => addRow().querySelector('.so-item').focus());
    form.addEventListener('submit', reindex);
    // Customer: a Ship-To fills the (read-only) address fields; "Ad hoc" unlocks them for manual entry.
    const shipSel = form.querySelector('[data-so-shipto]'), adhoc = form.querySelector('[data-so-adhoc]');
    const shipTos = new Map((data.shipTos || []).map(s => [s.id, s]));
    const addr = [...form.querySelectorAll('[data-so-addr]')];
    function syncCustomer(fill) {
        const manual = adhoc.checked;
        form.querySelector('[data-so-shipto-label]').classList.toggle('oms-req', !manual);   // not needed for an ad hoc address
        shipSel.disabled = manual;
        addr.forEach(f => { if (f.tagName === 'SELECT') f.disabled = !manual; else f.readOnly = !manual; });   // a select has no read-only
        if (!manual && fill) {
            const s = shipTos.get(shipSel.value);
            addr.forEach(f => { f.value = s ? (s[f.dataset.soAddr] || '') : ''; });
        }
    }
    if (shipSel && adhoc) {   // drafts have neither: their address is always typed in
        shipSel.addEventListener('change', () => syncCustomer(true));
        adhoc.addEventListener('change', () => syncCustomer(false));
        syncCustomer(true);
    }
    storeSel?.addEventListener('change', () => {
        fillBundleOptions();
        body.querySelectorAll('tr').forEach(tr => { fillUoms(tr); defaultPrice(tr); });
        recalc();
    });
    fillBundleOptions();
    (data.lines.length ? data.lines : [null]).forEach(addRow);
})();

// Draft autosave and posting, shared by the adjustment and transfer screens. Returns the function to call after any change.
function omsDraftForm(form, discardForm, status, allLines) {
    const payload = form.querySelector('input[name="payload"]');
    let timer = null, saving = Promise.resolve(), posting = false;
    function draftData() {
        const fd = new FormData();
        fd.append('__RequestVerificationToken', form.querySelector('input[name="__RequestVerificationToken"]').value);
        fd.append('companyId', form.querySelector('input[name="companyId"]').value);
        fd.append('payload', JSON.stringify(allLines()));
        return fd;
    }
    function save() {
        timer = null;
        const fd = draftData();
        saving = saving.then(() => fetch(form.dataset.saveUrl, { method: 'POST', body: fd }))
            .then(r => { status.textContent = r.ok && !r.redirected ? `Draft saved ${new Date().toLocaleTimeString()}` : 'Draft not saved. Reload the page.'; })
            .catch(() => { status.textContent = 'Draft not saved (no connection).'; });
    }
    function stopSaving() { posting = true; clearTimeout(timer); timer = null; }
    // Leaving the page: flush a pending save.
    window.addEventListener('pagehide', () => { if (timer && !posting) navigator.sendBeacon(form.dataset.saveUrl, draftData()); });
    discardForm.addEventListener('submit', e => { if (!e.defaultPrevented) stopSaving(); });
    // Runs after the data-confirm handler. Waits for any save in flight so it cannot re-create the draft after posting.
    form.addEventListener('submit', e => {
        if (e.defaultPrevented) return;
        e.preventDefault();
        if (posting) return;
        stopSaving();
        form.querySelectorAll('button').forEach(b => b.disabled = true);
        payload.value = JSON.stringify(allLines());
        saving.finally(() => form.submit());
    });
    return function changed() { if (posting) return; clearTimeout(timer); timer = setTimeout(save, 600); status.textContent = 'Saving draft…'; };
}

// Inventory adjustment entry, autosaved as a draft on the server.
// Each line picks Location, then Bin, then Lot: the lots that have stock in that bin and, when increasing, "New Lot" (numbered by the server when posted).
(function () {
    const form = document.querySelector('form[data-adj-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('adj-data').textContent);
    const upper = s => (s || '').trim().toUpperCase();
    const items = new Map(data.items.map(i => [upper(i.id), i]));
    const body = form.querySelector('[data-adj-lines]'), status = form.querySelector('[data-adj-status]');
    document.getElementById('adj-items').append(...data.items.map(i => { const o = new Option('', i.id); o.label = i.name; return o; }));

    const NEW = 'NEW';
    const $ = (tr, c) => tr.querySelector(c);
    const lotKey = s => JSON.stringify([s.lotNo || '', s.customerLotRef || '']);
    const uniq = a => [...new Set(a)].sort();

    function read(tr) {
        const qty = parseInt($(tr, '.adj-qty').value, 10);
        const lotVal = $(tr, '.adj-lot').value, isNew = lotVal === NEW;
        const lot = lotVal && !isNew ? JSON.parse(lotVal) : ['', ''];
        return {
            itemNo: $(tr, '.adj-item').value.trim(), direction: $(tr, '.adj-dir').value,
            locationId: $(tr, '.adj-loc').value, binCode: $(tr, '.adj-bin').value,
            lotNo: lot[0], newLot: isNew, customerLotRef: isNew ? $(tr, '.adj-ref').value.trim() : lot[1],
            expirationDate: isNew ? $(tr, '.adj-exp').value : '',
            quantity: Number.isFinite(qty) ? qty : null, remarks: $(tr, '.adj-remarks').value.trim()
        };
    }
    const allLines = () => [...body.children].map(read).filter(l => l.itemNo || l.quantity != null);

    function fill(sel, options, want, placeholder) {
        sel.replaceChildren(new Option(placeholder, ''), ...options);
        sel.value = [...sel.options].some(o => o.value === want) ? want : '';
    }

    // Location -> Bin -> Lot. Existing lots come from the stock; an increase may also use any bin of the company's stores and create a New Lot.
    function sync(tr, wanted) {
        const it = items.get(upper($(tr, '.adj-item').value));
        const inc = $(tr, '.adj-dir').value === '+';
        const loc = $(tr, '.adj-loc'), bin = $(tr, '.adj-bin'), lot = $(tr, '.adj-lot'), exp = $(tr, '.adj-exp'), ref = $(tr, '.adj-ref');
        const stock = it ? data.stock.filter(s => upper(s.itemNo) === upper(it.id)) : [];
        const binsAll = it && inc ? data.bins : [];
        const wantLoc = wanted ? wanted.locationId : loc.value;
        const wantBin = wanted ? wanted.binCode : bin.value;
        const wantLot = wanted ? (wanted.newLot ? NEW : lotKey(wanted)) : lot.value;

        const locs = uniq([...stock.map(s => s.locationId), ...binsAll.map(b => b.locationId)]);
        fill(loc, locs.map(l => new Option(l, l)), wantLoc, it && !locs.length ? 'No stock for this item' : '(choose)');
        const bins = uniq([...stock.filter(s => s.locationId === loc.value).map(s => s.binCode), ...binsAll.filter(b => b.locationId === loc.value).map(b => b.binCode)]);
        fill(bin, bins.map(b => new Option(b, b)), wantBin, '(choose)');
        const here = stock.filter(s => s.locationId === loc.value && s.binCode === bin.value);
        const lots = here.map(s => new Option(`${s.lotNo}${s.customerLotRef ? ' / ref ' + s.customerLotRef : ''} (${s.quantity} on hand)`, lotKey(s)));
        if (inc && bin.value) lots.push(new Option('New Lot', NEW));
        fill(lot, lots, wantLot, '(choose)');

        const isNew = lot.value === NEW;
        const chosen = lot.value && !isNew ? here.find(s => lotKey(s) === lot.value) : null;
        if (isNew) {
            // A new lot takes the expiry date (items that can expire) and customer lot ref typed here.
            exp.disabled = !(it && it.expiry); ref.readOnly = false;
            if (wanted && wanted.newLot) { exp.value = wanted.expirationDate || ''; ref.value = wanted.customerLotRef || ''; }
            else if (tr.dataset.mode !== 'new') { exp.value = ''; ref.value = ''; }
            if (exp.disabled) exp.value = '';
        } else {
            exp.disabled = true; ref.readOnly = true;
            exp.value = chosen ? chosen.expiry : ''; ref.value = chosen ? chosen.customerLotRef : '';
        }
        tr.dataset.mode = isNew ? 'new' : '';
        $(tr, '.adj-uom').textContent = it ? it.uom : '';
        $(tr, '.adj-name').textContent = it ? it.name : ($(tr, '.adj-item').value.trim() ? 'Not an item of this company' : '');
        $(tr, '.adj-name').classList.toggle('text-danger', !it);
    }

    function addRow(line) {
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input class="form-control form-control-sm adj-item" list="adj-items" autocomplete="off" /><div class="small adj-name"></div></td>' +
            '<td><select class="form-select form-select-sm adj-dir"><option value="+">Increase</option><option value="-">Decrease</option></select></td>' +
            '<td><select class="form-select form-select-sm adj-loc"></select></td>' +
            '<td><select class="form-select form-select-sm adj-bin"></select></td>' +
            '<td><select class="form-select form-select-sm adj-lot"></select></td>' +
            '<td><input type="date" class="form-control form-control-sm adj-exp" disabled /></td>' +
            '<td><input class="form-control form-control-sm adj-ref" maxlength="50" readonly /></td>' +
            '<td><div class="input-group input-group-sm"><input type="number" min="1" step="1" class="form-control adj-qty" /><span class="input-group-text adj-uom"></span></div></td>' +
            '<td><input class="form-control form-control-sm adj-remarks" maxlength="50" /></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger adj-del" title="Remove">&times;</button></td>';
        if (line) {
            $(tr, '.adj-item').value = line.itemNo || '';
            $(tr, '.adj-dir').value = line.direction === '-' ? '-' : '+';
            if (line.quantity != null) $(tr, '.adj-qty').value = line.quantity;
            $(tr, '.adj-remarks').value = line.remarks || '';
        }
        body.append(tr);
        sync(tr, line);
        return tr;
    }

    const changed = omsDraftForm(form, document.getElementById('adj-discard'), status, allLines);

    body.addEventListener('input', e => {
        if (e.target.matches('.adj-item, .adj-dir, .adj-loc, .adj-bin, .adj-lot')) sync(e.target.closest('tr'));
        changed();
    });
    body.addEventListener('click', e => {
        if (!e.target.classList.contains('adj-del')) return;
        e.target.closest('tr').remove();
        if (!body.children.length) addRow();
        changed();
    });
    form.querySelector('[data-adj-add]').addEventListener('click', () => addRow().querySelector('.adj-item').focus());

    (data.lines.length ? data.lines : [null]).forEach(addRow);
})();

// Inventory transfer entry: pick existing stock and a destination bin.
(function () {
    const form = document.querySelector('form[data-trf-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('trf-data').textContent);
    const upper = s => (s || '').trim().toUpperCase();
    const items = new Map(data.items.map(i => [upper(i.id), i]));
    const body = form.querySelector('[data-trf-lines]');
    document.getElementById('trf-items').append(...data.items.map(i => { const o = new Option('', i.id); o.label = i.name; return o; }));

    const $ = (tr, c) => tr.querySelector(c);
    // Option values are JSON, so "nothing chosen" (undefined) stays distinct from any real value.
    const key = s => JSON.stringify([s.locationId, s.binCode, s.lotNo || '', s.customerLotRef || '']);
    const val = sel => sel.value ? JSON.parse(sel.value) : undefined;

    function read(tr) {
        const get = c => val($(tr, c)) || '';
        const qty = parseInt($(tr, '.trf-qty').value, 10);
        const from = val($(tr, '.trf-from')) || ['', '', '', ''];
        return {
            itemNo: $(tr, '.trf-item').value.trim(), locationId: from[0], binCode: from[1], lotNo: from[2], customerLotRef: from[3],
            toLocationId: get('.trf-toloc'), toBinCode: get('.trf-tobin'), quantity: Number.isFinite(qty) ? qty : null, remarks: $(tr, '.trf-remarks').value.trim()
        };
    }
    const allLines = () => [...body.children].map(read).filter(l => l.itemNo || l.quantity != null);

    // Fills a select and re-selects the wanted value. A restored draft keeps a value that is no longer offered visible (posting will explain).
    function fill(sel, values, placeholder, wanted, restoring) {
        sel.replaceChildren(new Option(placeholder, ''), ...values.map(v => new Option(v, JSON.stringify(v))));
        if (wanted !== undefined && restoring && !values.includes(wanted)) sel.append(new Option(wanted, JSON.stringify(wanted)));
        const key = JSON.stringify(wanted);
        if ([...sel.options].some(o => o.value === key)) sel.value = key;
        sel.disabled = sel.options.length === 1;
    }

    // From: one list of the item's stock (location / bin / lot), as on Adjustments. To: location, then bin; the lot stays the same.
    function sync(tr, line) {
        const it = items.get(upper($(tr, '.trf-item').value));
        const stock = it ? data.stock.filter(s => upper(s.itemNo) === upper(it.id)) : [];
        const pick = (c, prop) => line ? line[prop] || undefined : val($(tr, c));
        const show = (c, prop, values, placeholder) => {
            fill($(tr, c), values, placeholder, pick(c, prop), !!line);
            return val($(tr, c));
        };

        // Only lots with stock are listed: a saved choice that no longer has any falls back to "(choose)".
        const from = $(tr, '.trf-from'), keep = line ? key(line) : from.value;
        from.replaceChildren(new Option(stock.length ? '(choose)' : 'No stock for this item', ''),
            ...stock.map(s => new Option(`${s.locationId} / ${s.binCode} / ${s.lotNo || '(no lot)'}${s.customerLotRef ? ' / ref ' + s.customerLotRef : ''} (${s.quantity} on hand${s.expiry ? ', exp ' + s.expiry : ''})`, key(s))));
        if ([...from.options].some(o => o.value === keep)) from.value = keep;
        from.disabled = !stock.length;
        const chosen = from.value ? stock.find(s => key(s) === from.value) : null;

        // Destinations: the locations of the company's stores and all their bins; never the source bin.
        const toLoc = show('.trf-toloc', 'toLocationId', data.locations, 'Location');
        show('.trf-tobin', 'toBinCode', data.bins.filter(b => b.locationId === toLoc && !(toLoc === chosen?.locationId && b.binCode === chosen?.binCode)).map(b => b.binCode), 'Bin');

        $(tr, '.trf-qty').max = chosen ? chosen.quantity : '';
        $(tr, '.trf-uom').textContent = it ? it.uom : '';
        $(tr, '.trf-name').textContent = it ? it.name : ($(tr, '.trf-item').value.trim() ? 'Not an item of this company' : '');
        $(tr, '.trf-name').classList.toggle('text-danger', !it);
    }

    // Changing a field empties the ones that depend on it.
    const dependents = { 'trf-item': ['.trf-from'], 'trf-from': [], 'trf-toloc': ['.trf-tobin'] };
    const select = (name, label) => `<select class="form-select form-select-sm mb-1 ${name}" aria-label="${label}"></select>`;

    function addRow(line) {
        const tr = document.createElement('tr');
        tr.className = 'align-top';
        tr.innerHTML = '<td><input class="form-control form-control-sm trf-item" list="trf-items" autocomplete="off" /><div class="small trf-name"></div></td>' +
            '<td>' + select('trf-from', 'From location, bin and lot') + '</td>' +
            '<td>' + select('trf-toloc', 'To location') + select('trf-tobin', 'To bin') + '</td>' +
            '<td><div class="input-group input-group-sm"><input type="number" min="1" step="1" class="form-control trf-qty" /><span class="input-group-text trf-uom"></span></div></td>' +
            '<td><input class="form-control form-control-sm trf-remarks" maxlength="50" /></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger trf-del" title="Remove">&times;</button></td>';
        if (line) {
            $(tr, '.trf-item').value = line.itemNo || '';
            if (line.quantity != null) $(tr, '.trf-qty').value = line.quantity;
            $(tr, '.trf-remarks').value = line.remarks || '';
        }
        body.append(tr);
        sync(tr, line);
        return tr;
    }

    // The discard button's confirm handler is registered earlier, so a cancelled discard keeps saving.
    const changed = omsDraftForm(form, document.getElementById('trf-discard'), form.querySelector('[data-trf-status]'), allLines);
    body.addEventListener('input', e => {
        const name = Object.keys(dependents).find(c => e.target.classList.contains(c));
        if (name) {
            const tr = e.target.closest('tr');
            dependents[name].forEach(c => $(tr, c).value = '');
            sync(tr);
        }
        changed();
    });
    body.addEventListener('click', e => {
        if (!e.target.classList.contains('trf-del')) return;
        e.target.closest('tr').remove();
        if (!body.children.length) addRow();
        changed();
    });
    form.querySelector('[data-trf-add]').addEventListener('click', () => addRow().querySelector('.trf-item').focus());

    (data.lines.length ? data.lines : [null]).forEach(addRow);
})();

// Location -> bin dropdowns (purchase order Receive): the bin list (data-bin-target) follows the chosen location,
// from the location -> bin codes map in #rcv-bins.
(function () {
    const src = document.getElementById('rcv-bins');
    if (!src) return;
    const bins = JSON.parse(src.textContent);
    document.querySelectorAll('select[data-bin-target]').forEach(loc => loc.addEventListener('change', () => {
        const bin = document.getElementById(loc.dataset.binTarget);
        const list = bins[loc.value] || [];
        bin.replaceChildren(new Option(loc.value ? '(select a bin)' : '(select a location first)', ''), ...list.map(b => new Option(b, b)));
        if (list.length === 1) bin.value = list[0];
    }));
})();

// SO Scan: count item barcodes (camera via BarcodeDetector, a keyboard-style scanner, or typed) until every item of the order
// is complete, then POST. Data in #scan-data; counts are kept in localStorage per company/order/version.
(function () {
    const src = document.getElementById('scan-data');
    if (!src) return;
    const data = JSON.parse(src.textContent), items = data.items, storeKey = 'oms_scan_' + data.key;
    const $ = id => document.getElementById(id);
    const code = $('scan-code'), qty = $('scan-qty'), msg = $('scan-msg'), post = $('scan-post'), hidden = $('scan-hidden');
    let saved = {};
    try { saved = JSON.parse(localStorage.getItem(storeKey) || '{}'); } catch { }
    // Counts posted back after a failed POST win over the ones saved in this browser.
    const initial = Object.keys(data.scanned || {}).length ? data.scanned : saved;
    const counts = items.map(i => Math.min(Math.max(0, parseInt(initial[i.itemNo], 10) || 0), i.required));

    // Beeps (Web Audio, no sound files): one short high beep for a good scan, two low buzzes for a refused one.
    // Browsers only allow sound after a tap or key press, so the audio context is unlocked on the first one.
    let audio = null;
    function unlockAudio() {
        const Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) return;
        if (!audio) audio = new Ctx();
        if (audio.state === 'suspended') audio.resume();
    }
    ['pointerdown', 'keydown'].forEach(t => document.addEventListener(t, unlockAudio, { capture: true }));
    function tone(freq, start, length, type) {
        const osc = audio.createOscillator(), gain = audio.createGain(), t0 = audio.currentTime + start;
        osc.type = type; osc.frequency.value = freq;
        gain.gain.setValueAtTime(0.0001, t0);
        gain.gain.exponentialRampToValueAtTime(0.3, t0 + 0.01);
        gain.gain.exponentialRampToValueAtTime(0.0001, t0 + length);
        osc.connect(gain).connect(audio.destination);
        osc.start(t0); osc.stop(t0 + length + 0.02);
    }
    function beep(ok) {
        unlockAudio();
        if (!audio || audio.state !== 'running') return;
        if (ok) tone(1800, 0, 0.12, 'sine');
        else { tone(220, 0, 0.18, 'square'); tone(220, 0.25, 0.18, 'square'); }
    }
    function say(text, ok, sound) {
        msg.textContent = text;
        msg.className = 'alert py-2 mb-3 ' + (ok ? 'alert-success' : 'alert-danger');
        if (sound) beep(ok);
        if (navigator.vibrate) navigator.vibrate(ok ? 60 : [90, 60, 90]);
    }
    function render() {
        let done = true, total = 0, left = 0;
        items.forEach((it, i) => {
            const tr = document.querySelector(`tr[data-scan-index="${i}"]`), n = counts[i];
            tr.querySelector('.scan-count').textContent = n;
            tr.querySelector('.scan-left').textContent = it.required - n;
            tr.classList.toggle('table-success', n >= it.required);
            if (n < it.required) done = false;
            total += n; left += it.required - n;
        });
        $('scan-total').textContent = total; $('scan-total-left').textContent = left;
        hidden.replaceChildren(...items.map((it, i) => Object.assign(document.createElement('input'), { type: 'hidden', name: `scanned[${it.itemNo}]`, value: counts[i] })));
        post.disabled = !done;
        try { localStorage.setItem(storeKey, JSON.stringify(Object.fromEntries(items.map((it, i) => [it.itemNo, counts[i]])))); } catch { }
    }
    function add(barcode, n) {
        barcode = (barcode || '').trim();
        if (!barcode) return;
        const i = items.findIndex(it => it.barcode && it.barcode.toLowerCase() === barcode.toLowerCase());
        if (i < 0) return say(`Barcode ${barcode} is not on this order.`, false, true);
        if (!(n >= 1)) return say('Quantity must be 1 or more.', false, true);
        const it = items[i], left = it.required - counts[i];
        if (left === 0) return say(`${it.itemNo} is already complete (${it.required} ${it.uom}).`, false, true);
        if (n > left) return say(`Too many: only ${left} ${it.uom} of ${it.itemNo} left to scan.`, false, true);
        counts[i] += n;
        render();
        say(`+${n} ${it.itemNo} ${it.name}: ${counts[i]} of ${it.required}` + (post.disabled ? '' : '. All items scanned: press POST.'), true, true);
    }
    function addTyped() {
        add(code.value, parseInt(qty.value, 10));
        code.value = ''; qty.value = '1';
        code.focus();
    }
    [code, qty].forEach(el => el.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); addTyped(); } }));
    $('scan-add').addEventListener('click', addTyped);
    document.querySelectorAll('[data-scan-minus]').forEach(b => b.addEventListener('click', () => {
        const i = Number(b.dataset.scanMinus);
        if (counts[i] > 0) { counts[i]--; render(); say(`-1 ${items[i].itemNo}: ${counts[i]} of ${items[i].required}`, true); }
    }));
    $('scan-reset').addEventListener('click', () => {
        if (!confirm('Clear all scanned counts for this order?')) return;
        counts.fill(0); render(); say('Counts cleared.', true);
    });
    // The data-confirm handler runs first; only forget the saved counts when the POST really goes ahead.
    $('scan-form').addEventListener('submit', e => { if (!e.defaultPrevented) try { localStorage.removeItem(storeKey); } catch { } });

    // Camera scanning: BarcodeDetector (Chrome / Edge on Android, among others). Other browsers use a scanner or typing.
    const video = $('scan-video'), start = $('scan-cam-start'), stop = $('scan-cam-stop');
    let stream = null, timer = 0, last = '', lastAt = 0;
    if (!('BarcodeDetector' in window) || !(navigator.mediaDevices && navigator.mediaDevices.getUserMedia)) {
        start.disabled = true;
        $('scan-cam-note').textContent = 'This browser cannot read barcodes from the camera (for example Safari on iPhone; use Chrome on Android). Type the barcode or use a barcode scanner instead.';
    }
    function stopCamera() {
        clearTimeout(timer);
        if (stream) stream.getTracks().forEach(t => t.stop());
        stream = null; video.srcObject = null;
        video.hidden = true; stop.hidden = true; start.hidden = false;
    }
    start.addEventListener('click', async () => {
        try {
            const detector = new BarcodeDetector();
            stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' }, audio: false });
            video.srcObject = stream;
            video.hidden = false; start.hidden = true; stop.hidden = false;
            await video.play();
            const tick = async () => {
                if (!stream) return;
                try {
                    const found = await detector.detect(video);
                    if (found.length) {
                        const value = found[0].rawValue, now = Date.now();
                        // The same barcode is counted again only after it has been out of view for 1.5 s.
                        if (value !== last || now - lastAt > 1500) { add(value, parseInt(qty.value, 10) || 1); qty.value = '1'; }
                        last = value; lastAt = now;
                    }
                } catch { }
                timer = setTimeout(tick, 200);
            };
            tick();
        } catch (e) {
            stopCamera();
            say('Could not start the camera: ' + (e && e.message ? e.message : e), false);
        }
    });
    stop.addEventListener('click', stopCamera);
    window.addEventListener('pagehide', stopCamera);

    render();
})();

// A select whose options depend on another select (data-options-for="<id of that select>"): only options whose data-for equals the
// other select's value are shown, and the first of them is chosen when the current one is hidden (SO Overview: Lazada Import location).
document.querySelectorAll('select[data-options-for]').forEach(sel => {
    const source = document.getElementById(sel.dataset.optionsFor);
    if (!source) return;
    const sync = () => {
        let firstShown = null;
        sel.querySelectorAll('option[data-for]').forEach(o => {
            const show = o.dataset.for === source.value;
            o.hidden = !show; o.disabled = !show;
            if (show && !firstShown) firstShown = o;
        });
        const current = sel.selectedOptions[0];
        if (!current || current.disabled) { if (firstShown) firstShown.selected = true; else sel.selectedIndex = -1; }   // not sel.value: another store's hidden option can have the same value
    };
    source.addEventListener('change', sync);
    sync();
});

// "Processing" prompt (form[data-progress] = the URL to ask): while the posted form is being worked on, shows which API is being called and
// what is happening, asked every half second under the id put into the form's progressId. The page is replaced when the answer arrives.
(() => {
    const box = document.getElementById('import-progress');
    if (!box) return;
    const part = name => box.querySelector(`[data-progress-${name}]`);
    let timer = null, id = '';
    function close() {
        clearTimeout(timer); id = ''; box.hidden = true;
        document.querySelectorAll('form[data-progress] button').forEach(b => { b.disabled = false; });
    }
    function show(steps) {
        const last = steps[steps.length - 1];
        part('api').textContent = !last ? 'Starting' : last.api || 'No API call at this moment (working inside OMS)';
        part('now').textContent = last ? last.text : 'Sending your request';
        const log = part('log');
        for (let i = log.children.length; i < steps.length; i++) {
            const li = document.createElement('li');
            li.textContent = steps[i].api ? `${steps[i].api}: ${steps[i].text}` : steps[i].text;
            log.append(li);
            log.scrollTop = log.scrollHeight;
        }
    }
    document.querySelectorAll('form[data-progress]').forEach(form => form.addEventListener('submit', e => {
        if (e.defaultPrevented) return;   // the confirm was cancelled
        if (form.dataset.progressFor && !form.dataset.progressValue.split('|').includes(document.getElementById(form.dataset.progressFor)?.value)) return;   // only for the actions that call APIs ("a|b")
        const run = id = crypto.randomUUID(), url = form.dataset.progress, started = Date.now();
        form.elements.progressId.value = run;
        part('log').textContent = '';
        part('time').textContent = '0 s';
        show([]);
        box.hidden = false;
        box.firstElementChild.focus();
        document.querySelectorAll('form[data-progress] button:not([data-check-select]):not([data-check-clear])').forEach(b => { b.disabled = true; });
        const ask = async () => {
            try {
                const r = await fetch(`${url}?id=${run}`, { cache: 'no-store' });
                if (r.ok) { const steps = await r.json(); if (id === run && steps.length) show(steps); }
            } catch { /* the next try will do */ }
            if (id !== run) return;
            part('time').textContent = `${Math.round((Date.now() - started) / 1000)} s`;
            timer = setTimeout(ask, 500);
        };
        timer = setTimeout(ask, 300);
    }));
    window.addEventListener('pageshow', e => { if (e.persisted) close(); });   // back button: not still processing
})();

// Print button (the picklist).
document.querySelectorAll('[data-print]').forEach(b => b.addEventListener('click', () => window.print()));

// Repeating rows (Item Bundles): [data-row-add] appends the [data-row-template] with __key__ replaced by a new number, [data-row-remove]
// takes its row out (the last one stays), and [data-row-item] shows the chosen item's description (from its datalist) in [data-row-text].
document.querySelectorAll('[data-rows]').forEach(box => {
    const body = box.querySelector('[data-rows-body]'), template = box.querySelector('template[data-row-template]');
    let next = Date.now();
    box.addEventListener('click', e => {
        if (e.target.closest('[data-row-add]')) {
            body.insertAdjacentHTML('beforeend', template.innerHTML.replaceAll('__key__', String(next++)));
            body.lastElementChild.querySelector('[data-row-item]').focus();
        } else if (e.target.closest('[data-row-remove]') && body.querySelectorAll('[data-row]').length > 1) {
            e.target.closest('[data-row]').remove();
        }
    });
    box.addEventListener('input', e => {
        const input = e.target.closest('[data-row-item]');
        if (!input) return;
        const typed = input.value.trim().toUpperCase();
        const option = [...input.list.options].find(o => o.value.toUpperCase() === typed);
        input.closest('[data-row]').querySelector('[data-row-text]').textContent = option ? option.textContent : '';
    });
});
// Return to vendor entry: pick the exact stock row of each item; a supplier fills the (read-only) address fields unless "Ad hoc" is ticked.
(function () {
    const form = document.querySelector('form[data-rtv-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('rtv-data').textContent);
    const upper = s => (s || '').trim().toUpperCase();
    const items = new Map(data.items.map(i => [upper(i.id), i]));
    const body = form.querySelector('[data-rtv-lines]');
    document.getElementById('rtv-items').append(...data.items.map(i => { const o = new Option('', i.id); o.label = i.name; return o; }));
    const $ = (tr, c) => tr.querySelector(c);
    const key = s => JSON.stringify([s.locationId, s.binCode, s.lotNo || '', s.customerLotRef || '']);

    // wanted = the stock row to select (a saved or posted choice); one with no stock any more falls back to "(choose)".
    function sync(tr, wanted) {
        const it = items.get(upper($(tr, '.rtv-item').value));
        const stock = it ? data.stock.filter(s => upper(s.itemNo) === upper(it.id)) : [];
        const from = $(tr, '.rtv-from'), keep = wanted ?? from.value;
        from.replaceChildren(new Option(stock.length ? '(choose)' : 'No stock for this item', ''),
            ...stock.map(s => new Option(`${s.locationId} / ${s.binCode} / ${s.lotNo || '(no lot)'}${s.customerLotRef ? ' / ref ' + s.customerLotRef : ''} (${s.quantity} on hand${s.expiry ? ', exp ' + s.expiry : ''})`, key(s))));
        // The server may write the same row with other escaping, so compare the values, not the text.
        const match = stock.find(s => { try { return key(s) === JSON.stringify(JSON.parse(keep)); } catch { return false; } });
        from.value = match ? key(match) : '';
        $(tr, '.rtv-qty').max = match ? match.quantity : '';
        $(tr, '.rtv-uom').textContent = it ? it.uom : '';
        $(tr, '.rtv-name').textContent = it ? it.name : ($(tr, '.rtv-item').value.trim() ? 'Not an item of this company' : '');
        $(tr, '.rtv-name').classList.toggle('text-danger', !it);
    }
    function reindex() {
        body.querySelectorAll('tr').forEach((tr, i) => {
            $(tr, '.rtv-item').name = `Lines[${i}].ItemNo`;
            $(tr, '.rtv-from').name = `Lines[${i}].From`;
            $(tr, '.rtv-qty').name = `Lines[${i}].Quantity`;
            $(tr, '.rtv-reason').name = `Lines[${i}].Reason`;
        });
    }
    function addRow(line) {
        const tr = document.createElement('tr');
        tr.className = 'align-top';
        tr.innerHTML = '<td><input class="form-control form-control-sm rtv-item" list="rtv-items" autocomplete="off" /><div class="small rtv-name"></div></td>' +
            '<td><select class="form-select form-select-sm rtv-from" aria-label="Stock to return"></select></td>' +
            '<td><div class="input-group input-group-sm"><input type="number" min="1" step="1" class="form-control rtv-qty" /><span class="input-group-text rtv-uom"></span></div></td>' +
            '<td><input class="form-control form-control-sm rtv-reason" maxlength="50" /></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger rtv-del" title="Remove">&times;</button></td>';
        if (line) {
            $(tr, '.rtv-item').value = line.itemNo || '';
            if (line.quantity != null) $(tr, '.rtv-qty').value = line.quantity;
            $(tr, '.rtv-reason').value = line.reason || '';
        }
        body.append(tr);
        sync(tr, line?.from || '');
        reindex();
        return tr;
    }
    body.addEventListener('input', e => {
        const tr = e.target.closest('tr');
        if (e.target.classList.contains('rtv-item')) sync(tr, '');
        else if (e.target.classList.contains('rtv-from')) sync(tr);
    });
    body.addEventListener('click', e => {
        if (!e.target.classList.contains('rtv-del')) return;
        e.target.closest('tr').remove();
        if (!body.children.length) addRow(); else reindex();
    });
    form.querySelector('[data-rtv-add]').addEventListener('click', () => addRow().querySelector('.rtv-item').focus());

    const supplierSel = form.querySelector('[data-rtv-supplier]'), adhoc = form.querySelector('[data-rtv-adhoc]');
    const suppliers = new Map(data.suppliers.map(s => [s.id, s]));
    const addr = [...form.querySelectorAll('[data-rtv-addr]')];
    function syncSupplier(fill) {
        const manual = adhoc.checked;
        form.querySelector('[data-rtv-supplier-label]').classList.toggle('oms-req', !manual);
        supplierSel.disabled = manual;
        addr.forEach(f => { if (f.tagName === 'SELECT') f.disabled = !manual; else f.readOnly = !manual; });
        if (!manual && fill) {
            const s = suppliers.get(supplierSel.value);
            addr.forEach(f => { f.value = s ? (s[f.dataset.rtvAddr] || '') : ''; });
        }
    }
    supplierSel.addEventListener('change', () => syncSupplier(true));
    adhoc.addEventListener('change', () => syncSupplier(false));
    syncSupplier(true);
    (data.lines.length ? data.lines : [null]).forEach(addRow);
})();

// Change bin / lot of a released order: live total per line, and a confirmation when a lot other than the requested one is picked.
(function () {
    const form = document.querySelector('form[data-lots-form]');
    if (!form) return;
    const qty = i => parseInt(i.value, 10) || 0;
    function totals() {
        form.querySelectorAll('[data-lots-line]').forEach(line => {
            const total = [...line.querySelectorAll('[data-lots-qty]')].reduce((s, i) => s + qty(i), 0);
            const el = line.querySelector('[data-lots-total]');
            el.textContent = total.toLocaleString();
            el.classList.toggle('text-danger', total !== Number(line.dataset.needed));
        });
    }
    form.addEventListener('input', totals);
    form.addEventListener('submit', e => {
        const off = [...form.querySelectorAll('[data-lots-qty][data-mismatch="1"]')].some(i => qty(i) > 0);
        if (!confirm((off ? 'Some stock picked is not the requested customer lot ref or expiry date.\n\n' : '') + `Change the bin / lot of ${form.dataset.doc}?`)) e.preventDefault();
    });
    totals();
})();

// A control that only applies to one choice of a select (data-show-when="<select id>" data-show-value="<option value>"): hidden and disabled
// (so it is neither required nor posted) until that option is chosen.
document.querySelectorAll('[data-show-when]').forEach(el => {
    const sel = document.getElementById(el.dataset.showWhen);
    if (!sel) return;
    const sync = () => { const on = sel.value === el.dataset.showValue; el.hidden = !on; el.disabled = !on; };
    sel.addEventListener('change', sync);
    sync();
});

// A block of fields that only applies to some choices of a select (data-show-in="<select id>" data-show-values="a b"): hidden, and its inputs
// disabled (so they are not posted), unless the select has one of the listed values.
document.querySelectorAll('[data-show-in]').forEach(box => {
    const sel = document.getElementById(box.dataset.showIn);
    if (!sel) return;
    const values = (box.dataset.showValues || '').split(/\s+/);
    const sync = () => {
        const on = values.includes(sel.value);
        box.hidden = !on;
        box.querySelectorAll('input,select,textarea').forEach(i => { i.disabled = !on; });
    };
    sel.addEventListener('change', sync);
    sync();
});
