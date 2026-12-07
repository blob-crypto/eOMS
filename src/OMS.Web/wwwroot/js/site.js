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

function drawBars(box, labels, values, fmt, color) {
    const W = 600, H = 260, L = 55, R = 10, T = 10, B = 40;
    const svg = el('svg', { viewBox: `0 0 ${W} ${H}`, preserveAspectRatio: 'none' });
    const max = niceMax(Math.max(0, ...values)), plotH = H - T - B, plotW = W - L - R;
    for (let i = 0; i <= 4; i++) {
        const y = T + plotH - (plotH * i / 4);
        svg.append(el('line', { x1: L, x2: W - R, y1: y, y2: y, stroke: '#e2e8f0' }));
        svg.append(el('text', { x: L - 6, y: y + 4, 'text-anchor': 'end', 'font-size': 11, fill: '#64748b' }, fmt(max * i / 4)));
    }
    const n = values.length, slot = plotW / Math.max(n, 1), bw = Math.min(slot * 0.7, 48);
    const step = Math.ceil(n / 8);
    values.forEach((v, i) => {
        const h = plotH * v / max, x = L + slot * i + (slot - bw) / 2;
        const r = el('rect', { x, y: T + plotH - h, width: bw, height: Math.max(h, 0), fill: color, rx: 2 });
        r.append(el('title', {}, `${labels[i]}: ${fmt(v)}`));
        svg.append(r);
        if (i % step === 0) svg.append(el('text', { x: x + bw / 2, y: H - B + 16, 'text-anchor': 'middle', 'font-size': 11, fill: '#64748b' }, labels[i]));
    });
    if (values.every(v => v === 0))
        svg.append(el('text', { x: W / 2, y: T + plotH / 2, 'text-anchor': 'middle', class: 'chart-empty' }, 'No sales data yet'));
    box.replaceChildren(svg);
}

function drawDonut(box, parts) {
    const total = parts.reduce((s, p) => s + p.value, 0), R = 50, r = 32, C = 60;
    const svg = el('svg', { viewBox: '0 0 120 120' });
    if (total === 0) {
        svg.append(el('circle', { cx: C, cy: C, r: (R + r) / 2, fill: 'none', stroke: '#e2e8f0', 'stroke-width': R - r }));
        svg.append(el('text', { x: C, y: C + 4, 'text-anchor': 'middle', class: 'chart-empty' }, 'No items'));
    } else {
        const mid = (R + r) / 2, len = 2 * Math.PI * mid;
        let offset = 0;
        parts.filter(p => p.value > 0).forEach(p => {
            const seg = len * p.value / total;
            const c = el('circle', { cx: C, cy: C, r: mid, fill: 'none', stroke: p.color, 'stroke-width': R - r,
                'stroke-dasharray': `${seg} ${len - seg}`, 'stroke-dashoffset': -offset, transform: `rotate(-90 ${C} ${C})` });
            c.append(el('title', {}, `${p.label}: ${p.value} (${Math.round(100 * p.value / total)}%)`));
            svg.append(c); offset += seg;
        });
    }
    box.replaceChildren(svg);
}

const dataEl = document.getElementById('dashboard-data');
if (dataEl) {
    const d = JSON.parse(dataEl.textContent);
    const fmt = v => v.toLocaleString(undefined, { maximumFractionDigits: 0 });
    drawBars(document.getElementById('chart-daily'), d.daily.map(x => x.label), d.daily.map(x => x.sales), fmt, '#3b82f6');
    drawBars(document.getElementById('chart-channel'), d.channels.map(x => x.channel), d.channels.map(x => x.sales), fmt, '#14213d');
    const ib = document.getElementById('chart-items');
    if (ib && d.items) drawDonut(ib, [{ label: 'Active', value: d.items.active, color: '#14b8a6' }, { label: 'Inactive', value: d.items.inactive, color: '#94a3b8' }]);
}

// Confirm before submitting forms marked data-confirm.
document.querySelectorAll('form[data-confirm]').forEach(f => f.addEventListener('submit', e => { if (!confirm(f.dataset.confirm)) e.preventDefault(); }));

// Tick boxes in a list: data-check-all="name" ticks every box of that name; data-check-count="name" shows how many are ticked.
document.querySelectorAll('input[data-check-all]').forEach(all => {
    const name = all.dataset.checkAll, boxes = [...document.querySelectorAll(`input[type="checkbox"][name="${name}"]`)];
    const count = document.querySelector(`[data-check-count="${name}"]`);
    const refresh = () => {
        const n = boxes.filter(b => b.checked).length;
        all.checked = n > 0 && n === boxes.length;
        all.indeterminate = n > 0 && n < boxes.length;
        if (count) count.textContent = `${n} selected`;
    };
    all.addEventListener('change', () => { boxes.forEach(b => b.checked = all.checked); refresh(); });
    boxes.forEach(b => b.addEventListener('change', refresh));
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

// Sales order entry: item rows with available quantity, price and amount.
(function () {
    const form = document.querySelector('form[data-so-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('so-data').textContent);
    const byId = new Map(data.items.map(i => [i.id.toUpperCase(), i]));
    const body = form.querySelector('[data-so-lines]'), totalEl = form.querySelector('[data-so-total]');
    const fmt = (n, d) => n.toLocaleString(undefined, { minimumFractionDigits: d, maximumFractionDigits: d });

    const itemOf = tr => byId.get(tr.querySelector('.so-item').value.trim().toUpperCase());
    const factorOf = (it, tr) => it?.uoms.find(u => u.uom === tr.querySelector('.so-uom').value)?.factor ?? 1;
    // Offer the picked item's own units; keep the current choice if it is still one of them.
    function fillUoms(tr, wanted) {
        const sel = tr.querySelector('.so-uom'), it = itemOf(tr);
        const keep = wanted || sel.value;
        sel.replaceChildren(...(it ? it.uoms : []).map(u => new Option(u.factor === 1 ? u.uom : `${u.uom} (${u.factor})`, u.uom)));
        if (it && it.uoms.some(u => u.uom === keep)) sel.value = keep;
        else if (it && wanted) { sel.append(new Option(`${wanted} (not defined)`, wanted)); sel.value = wanted; }
    }
    // Default price = RSP (per base unit) x factor; a price typed by the user is left alone.
    function defaultPrice(tr) {
        const it = itemOf(tr), price = tr.querySelector('.so-price');
        if (!it || (price.value !== '' && price.value !== tr.dataset.auto)) return;
        price.value = tr.dataset.auto = (it.price * factorOf(it, tr)).toFixed(2);
    }
    function recalc() {
        let total = 0;
        body.querySelectorAll('tr').forEach(tr => {
            const it = byId.get(tr.querySelector('.so-item').value.trim().toUpperCase());
            const qty = parseInt(tr.querySelector('.so-qty').value, 10) || 0, price = parseFloat(tr.querySelector('.so-price').value) || 0;
            const base = qty * factorOf(it, tr);
            tr.querySelector('.so-base').textContent = it && qty ? `${fmt(base, 0)} ${it.uom}` : '';
            tr.querySelector('.so-name').textContent = it ? it.name : (tr.querySelector('.so-item').value.trim() ? 'Not an active item of this company' : '');
            tr.querySelector('.so-name').classList.toggle('text-danger', !it && tr.querySelector('.so-item').value.trim() !== '');
            const av = tr.querySelector('.so-avail');
            av.textContent = it ? `${fmt(it.available, 0)} ${it.uom}` : '';
            av.classList.toggle('text-danger', !!it && base > it.available);
            av.title = it && base > it.available ? `Ordering ${fmt(base - it.available, 0)} ${it.uom} more than available` : '';
            const amt = qty * price; total += amt;
            tr.querySelector('.so-amt').textContent = it || qty ? fmt(amt, 2) : '';
        });
        totalEl.textContent = fmt(total, 2);
    }
    function reindex() {
        body.querySelectorAll('tr').forEach((tr, i) => {
            tr.querySelector('.so-item').name = `Lines[${i}].ItemId`;
            tr.querySelector('.so-qty').name = `Lines[${i}].Quantity`;
            tr.querySelector('.so-uom').name = `Lines[${i}].UOM`;
            tr.querySelector('.so-price').name = `Lines[${i}].UnitPrice`;
        });
    }
    function addRow(line) {
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input class="form-control form-control-sm so-item" list="so-items" autocomplete="off" /></td>' +
            '<td class="so-name small"></td><td class="text-end so-avail small"></td>' +
            '<td><input type="number" min="1" step="1" class="form-control form-control-sm so-qty" /></td>' +
            '<td><select class="form-select form-select-sm so-uom"></select></td><td class="text-end so-base small"></td>' +
            '<td><input type="number" min="0" step="0.01" class="form-control form-control-sm so-price" /></td>' +
            '<td class="text-end so-amt"></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger so-del" title="Remove">&times;</button></td>';
        if (line) {
            tr.querySelector('.so-item').value = line.itemId || '';
            if (line.quantity != null) tr.querySelector('.so-qty').value = line.quantity;
            if (line.unitPrice != null) tr.querySelector('.so-price').value = line.unitPrice;
        }
        fillUoms(tr, line?.uom);
        // A saved price that is still the default keeps following the unit; any other price is left as typed.
        const it = itemOf(tr), price = tr.querySelector('.so-price');
        if (it && price.value !== '' && Number(price.value) === Number((it.price * factorOf(it, tr)).toFixed(2))) tr.dataset.auto = price.value;
        body.append(tr); reindex(); recalc();
        return tr;
    }
    body.addEventListener('input', e => {
        const tr = e.target.closest('tr');
        if (e.target.classList.contains('so-item')) {
            // Picking an item offers its units and fills the default price and a quantity of 1.
            fillUoms(tr);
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
        addr.forEach(f => { f.readOnly = !manual; });
        if (!manual && fill) {
            const s = shipTos.get(shipSel.value);
            addr.forEach(f => { f.value = s ? (s[f.dataset.soAddr] || '') : ''; });
        }
    }
    shipSel.addEventListener('change', () => syncCustomer(true));
    adhoc.addEventListener('change', () => syncCustomer(false));
    syncCustomer(true);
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
(function () {
    const form = document.querySelector('form[data-adj-form]');
    if (!form) return;
    const data = JSON.parse(document.getElementById('adj-data').textContent);
    const upper = s => (s || '').trim().toUpperCase();
    const items = new Map(data.items.map(i => [upper(i.id), i]));
    const body = form.querySelector('[data-adj-lines]'), status = form.querySelector('[data-adj-status]');
    document.getElementById('adj-items').append(...data.items.map(i => { const o = new Option('', i.id); o.label = i.name; return o; }));

    const $ = (tr, c) => tr.querySelector(c);
    const key = s => JSON.stringify([s.locationId, s.binCode, s.lotNo || '']);

    function read(tr) {
        const dir = $(tr, '.adj-dir').value;
        const place = $(tr, '.adj-place').value ? JSON.parse($(tr, '.adj-place').value) : ['', '', ''];
        const qty = parseInt($(tr, '.adj-qty').value, 10);
        return {
            itemId: $(tr, '.adj-item').value.trim(), direction: dir, locationId: place[0], binCode: place[1],
            lotNo: dir === '-' ? place[2] : $(tr, '.adj-lot').value.trim(),
            quantity: Number.isFinite(qty) ? qty : null, expirationDate: $(tr, '.adj-exp').value || null,
            customerLotRef: $(tr, '.adj-ref').value.trim(), remarks: $(tr, '.adj-remarks').value.trim()
        };
    }
    const allLines = () => [...body.children].map(read).filter(l => l.itemId || l.quantity != null);

    // Decrease picks an existing stock row; increase picks an active bin and (optionally) a lot number.
    function sync(tr, wanted) {
        const dir = $(tr, '.adj-dir').value, it = items.get(upper($(tr, '.adj-item').value));
        const sel = $(tr, '.adj-place');
        const keep = wanted ? key(wanted) : sel.value;
        const stock = it ? data.stock.filter(s => upper(s.itemId) === upper(it.id)) : [];
        const options = dir === '-'
            ? stock.map(s => new Option(`${s.locationId} / ${s.binCode} / ${s.lotNo} (${s.quantity} on hand)`, key(s)))
            : data.bins.map(b => new Option(`${b.locationId} / ${b.binCode}`, key(b)));
        sel.replaceChildren(new Option(options.length ? '(choose)' : (dir === '-' ? 'No stock for this item' : 'No active bins'), ''), ...options);
        if ([...sel.options].some(o => o.value === keep)) sel.value = keep;
        else if (wanted && wanted.locationId) {   // saved choice no longer offered: keep it visible, posting will explain
            sel.append(new Option(`${wanted.locationId} / ${wanted.binCode}${wanted.lotNo ? ' / ' + wanted.lotNo : ''}`, keep));
            sel.value = keep;
        }
        $(tr, '.adj-lot').hidden = dir === '-';
        const chosen = dir === '-' && sel.value ? stock.find(s => key(s) === sel.value) : null;
        const exp = $(tr, '.adj-exp'), ref = $(tr, '.adj-ref');
        if (dir === '-') { exp.value = chosen ? chosen.expiry : ''; ref.value = chosen ? chosen.customerLotRef : ''; tr.dataset.fromStock = '1'; }
        else {
            // Leaving Decrease: drop the values copied from the stock row.
            if (tr.dataset.fromStock) { exp.value = ''; ref.value = ''; delete tr.dataset.fromStock; }
            if (it && !it.expiry) exp.value = '';
        }
        exp.disabled = dir === '-' || !!(it && !it.expiry);
        exp.parentElement.classList.toggle('oms-req', dir === '+' && !!it?.expiry);
        ref.readOnly = dir === '-';
        $(tr, '.adj-uom').textContent = it ? it.uom : '';
        $(tr, '.adj-name').textContent = it ? it.name : ($(tr, '.adj-item').value.trim() ? 'Not an item of this company' : '');
        $(tr, '.adj-name').classList.toggle('text-danger', !it);
    }

    function addRow(line) {
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input class="form-control form-control-sm adj-item" list="adj-items" autocomplete="off" /><div class="small adj-name"></div></td>' +
            '<td><select class="form-select form-select-sm adj-dir"><option value="+">Increase</option><option value="-">Decrease</option></select></td>' +
            '<td><select class="form-select form-select-sm adj-place"></select><input class="form-control form-control-sm mt-1 adj-lot" maxlength="50" placeholder="Lot no (blank = new lot)" /></td>' +
            '<td><div class="d-flex align-items-center gap-1"><input type="date" class="form-control form-control-sm adj-exp" /></div></td>' +
            '<td><input class="form-control form-control-sm adj-ref" maxlength="50" /></td>' +
            '<td><div class="input-group input-group-sm"><input type="number" min="1" step="1" class="form-control adj-qty" /><span class="input-group-text adj-uom"></span></div></td>' +
            '<td><input class="form-control form-control-sm adj-remarks" maxlength="50" /></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger adj-del" title="Remove">&times;</button></td>';
        if (line) {
            $(tr, '.adj-item').value = line.itemId || '';
            $(tr, '.adj-dir').value = line.direction === '-' ? '-' : '+';
            $(tr, '.adj-lot').value = line.direction === '-' ? '' : (line.lotNo || '');
            $(tr, '.adj-exp').value = (line.expirationDate || '').slice(0, 10);
            $(tr, '.adj-ref').value = line.customerLotRef || '';
            if (line.quantity != null) $(tr, '.adj-qty').value = line.quantity;
            $(tr, '.adj-remarks').value = line.remarks || '';
        }
        body.append(tr);
        // For an increase the lot is typed separately, so the bin choice is keyed without it.
        sync(tr, line ? { locationId: line.locationId, binCode: line.binCode, lotNo: line.direction === '-' ? line.lotNo : '' } : null);
        return tr;
    }

    const changed = omsDraftForm(form, document.getElementById('adj-discard'), status, allLines);

    body.addEventListener('input', e => {
        if (e.target.matches('.adj-item, .adj-dir, .adj-place')) sync(e.target.closest('tr'));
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
    // Option values are JSON, so a blank lot number stays distinct from "nothing chosen" (undefined).
    const val = sel => sel.value ? JSON.parse(sel.value) : undefined;
    const unique = list => [...new Set(list)];

    function read(tr) {
        const get = c => val($(tr, c)) || '';
        const qty = parseInt($(tr, '.trf-qty').value, 10);
        return {
            itemId: $(tr, '.trf-item').value.trim(), locationId: get('.trf-loc'), binCode: get('.trf-bin'), lotNo: get('.trf-lot'),
            toLocationId: get('.trf-toloc'), toBinCode: get('.trf-tobin'), quantity: Number.isFinite(qty) ? qty : null, remarks: $(tr, '.trf-remarks').value.trim()
        };
    }
    const allLines = () => [...body.children].map(read).filter(l => l.itemId || l.quantity != null);

    // Fills a select and re-selects the wanted value. A restored draft keeps a value that is no longer offered visible (posting will explain).
    function fill(sel, values, placeholder, wanted, restoring, text = v => v) {
        sel.replaceChildren(new Option(placeholder, ''), ...values.map(v => new Option(text(v), JSON.stringify(v))));
        if (wanted !== undefined && restoring && !values.includes(wanted)) sel.append(new Option(wanted, JSON.stringify(wanted)));
        const key = JSON.stringify(wanted);
        if ([...sel.options].some(o => o.value === key)) sel.value = key;
        sel.disabled = sel.options.length === 1;
    }

    // From: location, then bin, then lot of the item's stock. To: location, then bin; the lot stays the same.
    function sync(tr, line) {
        const it = items.get(upper($(tr, '.trf-item').value));
        const stock = it ? data.stock.filter(s => upper(s.itemId) === upper(it.id)) : [];
        const pick = (c, prop) => line ? line[prop] || undefined : val($(tr, c));
        const show = (c, prop, values, placeholder, text) => {
            fill($(tr, c), values, placeholder, pick(c, prop), !!line, text);
            return val($(tr, c));
        };

        const loc = show('.trf-loc', 'locationId', unique(stock.map(s => s.locationId)),
            it && !stock.length ? 'No stock for this item' : 'Location');
        const inLoc = stock.filter(s => s.locationId === loc);
        const bin = show('.trf-bin', 'binCode', unique(inLoc.map(s => s.binCode)), 'Bin');
        const inBin = inLoc.filter(s => s.binCode === bin);
        const lot = show('.trf-lot', 'lotNo', inBin.map(s => s.lotNo), 'Lot', v => {
            const s = inBin.find(x => x.lotNo === v);
            return `${v || '(no lot)'} (${s.quantity} on hand${s.expiry ? ', exp ' + s.expiry : ''})`;
        });
        const chosen = inBin.find(s => s.lotNo === lot);

        // Destinations: the locations of the company's stores and all their bins; never the source bin.
        const toLoc = show('.trf-toloc', 'toLocationId', data.locations, 'Location');
        show('.trf-tobin', 'toBinCode', data.bins.filter(b => b.locationId === toLoc && !(toLoc === loc && b.binCode === bin)).map(b => b.binCode), 'Bin');

        $(tr, '.trf-qty').max = chosen ? chosen.quantity : '';
        $(tr, '.trf-uom').textContent = it ? it.uom : '';
        $(tr, '.trf-name').textContent = it ? it.name : ($(tr, '.trf-item').value.trim() ? 'Not an item of this company' : '');
        $(tr, '.trf-name').classList.toggle('text-danger', !it);
    }

    // Changing a field empties the ones that depend on it.
    const dependents = { 'trf-item': ['.trf-loc', '.trf-bin', '.trf-lot'], 'trf-loc': ['.trf-bin', '.trf-lot'], 'trf-bin': ['.trf-lot'], 'trf-lot': [], 'trf-toloc': ['.trf-tobin'] };
    const select = (name, label) => `<select class="form-select form-select-sm mb-1 ${name}" aria-label="${label}"></select>`;

    function addRow(line) {
        const tr = document.createElement('tr');
        tr.className = 'align-top';
        tr.innerHTML = '<td><input class="form-control form-control-sm trf-item" list="trf-items" autocomplete="off" /><div class="small trf-name"></div></td>' +
            '<td>' + select('trf-loc', 'From location') + select('trf-bin', 'From bin') + select('trf-lot', 'From lot') + '</td>' +
            '<td>' + select('trf-toloc', 'To location') + select('trf-tobin', 'To bin') + '</td>' +
            '<td><div class="input-group input-group-sm"><input type="number" min="1" step="1" class="form-control trf-qty" /><span class="input-group-text trf-uom"></span></div></td>' +
            '<td><input class="form-control form-control-sm trf-remarks" maxlength="50" /></td>' +
            '<td><button type="button" class="btn btn-sm btn-outline-danger trf-del" title="Remove">&times;</button></td>';
        if (line) {
            $(tr, '.trf-item').value = line.itemId || '';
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
