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
document.querySelectorAll('select[data-country-select]').forEach(s => {
    const out = document.getElementById(s.dataset.countrySelect);
    const sync = () => { if (out) out.value = s.selectedOptions[0]?.dataset.code || ''; };
    s.addEventListener('change', sync);
});
