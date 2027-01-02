// DOM + formatting helpers. All text goes through textContent (never innerHTML) to stay XSS-safe.
import { fixUtc } from './api.js';

/** h('div', {class:'x', onclick:fn}, child, 'text', [more]) */
export function h(tag, attrs, ...children) {
  const el = document.createElement(tag);
  if (attrs) {
    for (const [k, v] of Object.entries(attrs)) {
      if (v === undefined || v === null || v === false) continue;
      if (k === 'class') el.className = v;
      else if (k === 'dataset') Object.assign(el.dataset, v);
      else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
      else if (k === 'value') el.value = v;
      else if (k === 'checked') el.checked = !!v;
      else if (v === true) el.setAttribute(k, '');
      else el.setAttribute(k, v);
    }
  }
  append(el, children);
  return el;
}

function append(el, children) {
  for (const c of children) {
    if (c === null || c === undefined || c === false) continue;
    if (Array.isArray(c)) append(el, c);
    else if (c instanceof Node) el.appendChild(c);
    else el.appendChild(document.createTextNode(String(c)));
  }
}

export function clear(el) { while (el.firstChild) el.removeChild(el.firstChild); return el; }
export function mount(el, ...children) { clear(el); append(el, children); return el; }

// ---------- Formatting ----------
const numFmt = new Intl.NumberFormat('id-ID');
export const fmtNum = (n) => (n === null || n === undefined || Number.isNaN(Number(n))) ? '—' : numFmt.format(n);
export const fmtGold = (n) => (n === null || n === undefined) ? '—' : `${numFmt.format(n)} G`;
export function goldSpan(n) { return h('span', { class: 'gold-amt' }, fmtGold(n)); }
export function signedGold(n) {
  const sign = n > 0 ? '+' : n < 0 ? '−' : '';
  return h('span', { class: n > 0 ? 'amt-plus' : n < 0 ? 'amt-minus' : '' }, `${sign}${numFmt.format(Math.abs(n))} G`);
}

export function toDate(s) { return s ? new Date(fixUtc(s)) : null; }
const dtFmt = new Intl.DateTimeFormat('id-ID', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
const dFmt = new Intl.DateTimeFormat('id-ID', { day: 'numeric', month: 'long', year: 'numeric' });
export function fmtDateTime(s) { const d = toDate(s); return d && !isNaN(d) ? dtFmt.format(d) : '—'; }
export function fmtDate(s) { const d = toDate(s); return d && !isNaN(d) ? dFmt.format(d) : '—'; }

export function fmtRemaining(s) {
  const d = toDate(s);
  if (!d) return '—';
  const ms = d - Date.now();
  if (ms <= 0) return 'berakhir';
  const mins = Math.floor(ms / 60000);
  if (mins < 60) return `${mins} menit lagi`;
  const hours = Math.floor(mins / 60);
  if (hours < 48) return `${hours} jam lagi`;
  return `${Math.floor(hours / 24)} hari lagi`;
}

export function stars(q) {
  const n = Math.max(0, Math.min(5, Number(q) || 0));
  if (n === 0) return h('span', { class: 'stars none', title: 'Kualitas biasa' }, 'Biasa');
  return h('span', { class: 'stars', title: `Kualitas ${n} bintang`, 'aria-label': `${n} bintang` },
    '★'.repeat(n), h('span', { class: 'off' }, '★'.repeat(5 - n)));
}

// ---------- Labels ----------
export const REASONS = {
  starting_gold: 'Modal awal',
  farm_reset: 'Game baru',
  shop_buy: 'Beli di toko',
  sell_shop: 'Jual ke toko',
  shipping: 'Kotak pengiriman',
  sell_market_stand: 'Lapak pasar',
  quest_reward: 'Hadiah misi',
  market_listing_fee: 'Biaya pasang',
  market_purchase: 'Beli di pasar',
  market_sale: 'Penjualan pasar',
  market_sales_tax: 'Pajak penjualan',
  refund: 'Pengembalian',
  building: 'Bangunan',
  cafe: 'Cafe',
  admin_adjust: 'Penyesuaian admin',
  treasury_spend: 'Proyek desa',
  debug_grant: 'Bonus debug',
};
export const reasonLabel = (r) => REASONS[r] || r || '—';

export const LISTING_STATUS = {
  Active: ['Aktif', 'green'],
  SoldOut: ['Terjual habis', 'gold'],
  Cancelled: ['Dibatalkan', 'gray'],
  Expired: ['Kedaluwarsa', 'red'],
};
export function listingStatusBadge(s) {
  const [label, color] = LISTING_STATUS[s] || [s, 'gray'];
  return h('span', { class: `badge ${color}` }, label);
}

export const MAIL_SOURCE = {
  purchase: ['Pembelian', 'green'],
  listing_cancelled: ['Jualan dibatalkan', 'gray'],
  listing_expired: ['Jualan kedaluwarsa', 'red'],
};
export function mailSourceBadge(s) {
  const [label, color] = MAIL_SOURCE[s] || [s, 'gray'];
  return h('span', { class: `badge ${color}` }, label);
}

// ---------- Common blocks ----------
export function loading(text = 'Memuat…') { return h('p', { class: 'loading' }, text); }

export function note(kind, ...content) {
  return h('div', { class: `note ${kind}` }, h('div', null, ...content));
}

export function errorNote(err, retry) {
  return note('error',
    h('p', null, h('strong', null, 'Gagal memuat. '), err?.message || 'Terjadi kesalahan.'),
    retry ? h('p', null, h('button', { class: 'btn small secondary', onclick: retry }, 'Coba lagi')) : null);
}

export function empty(title, text, action) {
  return h('div', { class: 'empty' }, h('strong', null, title), text ? h('span', null, text) : null, action ? h('div', null, action) : null);
}

export function pageHead(title, subtitle, ...right) {
  return h('div', { class: 'page-head' },
    h('div', null, h('h1', null, title), subtitle ? h('p', null, subtitle) : null),
    right.length ? h('div', { class: 'form-actions' }, ...right) : null);
}

export function stat(label, value, { hint, cls = '', href } = {}) {
  return h('div', { class: `stat ${cls}` },
    h('div', { class: 'label' }, label),
    h('div', { class: 'value' }, value),
    hint ? h('div', { class: 'hint' }, hint) : null,
    href ? h('a', { class: 'stretched', href, 'aria-label': label }) : null);
}

/**
 * Builds a table. columns: [{label, cls, render(row) → node|string}]
 * Rows get data-label attributes so they stack into cards on phones.
 */
export function table(columns, rows, { rowClass, stack = true } = {}) {
  return h('div', { class: 'table-wrap' },
    h('table', { class: stack ? 'stack' : '' },
      h('thead', null, h('tr', null, columns.map(c => h('th', { class: c.cls || '' }, c.label)))),
      h('tbody', null, rows.map(r => h('tr', { class: rowClass ? rowClass(r) || '' : '' },
        columns.map(c => h('td', { class: c.cls || '', 'data-label': c.label }, c.render(r))))))));
}

// ---------- Toasts ----------
export function toast(message, kind = 'ok') {
  const box = document.getElementById('toasts');
  const t = h('div', { class: `toast ${kind === 'error' ? 'error' : ''}` }, message);
  box.appendChild(t);
  setTimeout(() => t.remove(), kind === 'error' ? 6500 : 4000);
}

// ---------- Dialogs ----------
/**
 * Opens a modal dialog. `build(close)` returns {body, actions} nodes.
 * Resolves with whatever value close(value) was called with (undefined on Esc / backdrop).
 */
export function openDialog(title, build) {
  return new Promise((resolve) => {
    const dlg = h('dialog', { 'aria-label': title });
    let done = false;
    const close = (value) => {
      if (done) return;
      done = true;
      dlg.close();
      dlg.remove();
      resolve(value);
    };
    const { body, actions } = build(close);
    mount(dlg,
      h('div', { class: 'dlg-head' }, h('h2', null, title)),
      h('div', { class: 'dlg-body' }, body),
      h('div', { class: 'dlg-foot' }, actions));
    dlg.addEventListener('cancel', (e) => { e.preventDefault(); close(undefined); });
    dlg.addEventListener('click', (e) => { if (e.target === dlg) close(undefined); });
    // A link inside the dialog leads to another page: the dialog belongs to the old one, so close it.
    window.addEventListener('hashchange', () => close(undefined), { once: true });
    document.body.appendChild(dlg);
    dlg.showModal();
    const focus = dlg.querySelector('[autofocus]') || dlg.querySelector('input, select, textarea');
    if (focus) focus.focus();
  });
}

export function confirmDialog(title, message, { confirmText = 'Ya, lanjutkan', danger = false, cancelText = 'Batal' } = {}) {
  return openDialog(title, (close) => ({
    body: Array.isArray(message) ? message : (message instanceof Node ? message : h('p', null, message)),
    actions: [
      h('button', { class: 'btn secondary', type: 'button', onclick: () => close(false) }, cancelText),
      h('button', { class: `btn ${danger ? 'danger' : ''}`, type: 'button', autofocus: true, onclick: () => close(true) }, confirmText),
    ],
  })).then(v => v === true);
}

export function alertDialog(title, message, okText = 'Mengerti') {
  return openDialog(title, (close) => ({
    body: Array.isArray(message) ? message : (message instanceof Node ? message : h('p', null, message)),
    actions: [h('button', { class: 'btn', type: 'button', autofocus: true, onclick: () => close(true) }, okText)],
  }));
}

// ---------- Forms ----------
/** Shows validation_failed field errors next to inputs (matched by name, case-insensitive). Returns leftover messages. */
export function showFieldErrors(form, err) {
  clearFieldErrors(form);
  const leftovers = [];
  const errors = err?.errors || {};
  for (const [field, messages] of Object.entries(errors)) {
    const msgs = Array.isArray(messages) ? messages : [String(messages)];
    const input = [...form.querySelectorAll('[name]')].find(i => i.name.toLowerCase() === field.toLowerCase());
    const slot = input && form.querySelector(`[data-error-for="${input.name}"]`);
    if (input && slot) {
      input.classList.add('invalid');
      input.setAttribute('aria-invalid', 'true');
      slot.textContent = msgs.join(' ');
    } else {
      leftovers.push(...msgs);
    }
  }
  return leftovers;
}

export function clearFieldErrors(form) {
  form.querySelectorAll('.invalid').forEach(i => { i.classList.remove('invalid'); i.removeAttribute('aria-invalid'); });
  form.querySelectorAll('[data-error-for]').forEach(s => { s.textContent = ''; });
}

export function setFieldError(form, name, message) {
  const input = form.querySelector(`[name="${name}"]`);
  const slot = form.querySelector(`[data-error-for="${name}"]`);
  if (input) { input.classList.add('invalid'); input.setAttribute('aria-invalid', 'true'); }
  if (slot) slot.textContent = message;
}

/** A labelled field: field('Nama', inputEl, 'hint') — adds an error slot for inputEl.name. */
export function field(label, input, hint) {
  const id = input.id || `f_${input.name || Math.random().toString(36).slice(2)}`;
  input.id = id;
  return h('div', { class: 'field' },
    h('label', { for: id }, label),
    input,
    hint ? h('span', { class: 'hint' }, hint) : null,
    h('span', { class: 'error', 'data-error-for': input.name || '' }));
}

/** Form-level error box: returns {el, show(err|string), hide()} */
/** How to collect mailbox items: they only reach the bag through the game. */
export function mailHowTo({ link = true, title = 'Cara mengambil barang di game' } = {}) {
  return h('div', { class: 'mail-howto' },
    h('strong', { class: 'mail-howto-title' }, title),
    h('ol', null,
      h('li', null, 'Buka game dan masuk dengan akun ini.'),
      h('li', null, 'Tekan tombol ', h('b', null, 'Pasar Online'), ' di pojok kanan atas, di bawah tombol Menu.'),
      h('li', null, 'Buka tab ', h('b', null, 'Kotak Surat'), ', pilih barangnya, lalu tekan ', h('b', null, 'Ambil ke tas'), '.')),
    h('p', { class: 'muted' }, 'Pastikan tas masih ada tempat. Setelah diambil, barang masuk ke tas dan game otomatis tersimpan.'),
    link ? h('p', null, h('a', { href: '#/kotak-surat' }, 'Lihat isi Kotak Surat →')) : null);
}

// True once the visitor moved between pages inside the portal, so "Kembali" can use the browser history.
let navigatedInApp = false;
window.addEventListener('hashchange', () => { navigatedInApp = true; });

/** "‹ Kembali" button: back to the previous portal page, or to <fallback> when the page was opened directly. */
export function backButton(fallback, label = 'Kembali') {
  return h('button', { type: 'button', class: 'btn secondary back-btn', onclick: () => {
    if (navigatedInApp && history.length > 1) history.back();
    else location.hash = fallback;
  } }, h('span', { 'aria-hidden': 'true' }, '←'), label);
}

export function formError() {
  const el = h('div', { class: 'note error', hidden: true, role: 'alert' });
  return {
    el,
    show(msg, extra = []) {
      const lines = [typeof msg === 'string' ? msg : (msg?.message || 'Terjadi kesalahan.'), ...extra];
      mount(el, h('div', null, lines.map(l => h('p', null, l))));
      el.hidden = false;
    },
    hide() { el.hidden = true; clear(el); },
  };
}

/** Disables a button while an async action runs. */
export async function busy(btn, fn, busyText) {
  const old = btn.textContent;
  btn.disabled = true;
  if (busyText) btn.textContent = busyText;
  try { return await fn(); } finally { btn.disabled = false; btn.textContent = old; }
}

// ---------- Hash routing helpers ----------
/** Builds '#/path?x=y' skipping empty values. */
export function hashFor(path, params = {}) {
  const qs = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== null && v !== '') qs.set(k, v);
  const s = qs.toString();
  return `#${path}${s ? '?' + s : ''}`;
}

export function go(path, params) { location.hash = hashFor(path, params); }

// ---------- Portal helpers ----------
const SVG_NS = 'http://www.w3.org/2000/svg';
/** Like h() but for SVG elements: svg('path', {d:'…'}). */
export function svg(tag, attrs, ...children) {
  const el = document.createElementNS(SVG_NS, tag);
  if (attrs) for (const [k, v] of Object.entries(attrs)) if (v !== undefined && v !== null && v !== false) el.setAttribute(k, v);
  for (const c of children.flat()) {
    if (c === null || c === undefined || c === false) continue;
    el.appendChild(c instanceof Node ? c : document.createTextNode(String(c)));
  }
  return el;
}

/** Line icons (24×24, stroke = currentColor). */
const ICONS = {
  book: ['M3 5.5C5.5 4 8.5 4 12 6c3.5-2 6.5-2 9-.5V19c-2.5-1.5-5.5-1.5-9 .5-3.5-2-6.5-2-9-.5z', 'M12 6v13.5'],
  megaphone: ['M3 10v4a1 1 0 0 0 1 1h2l5 4V5L6 9H4a1 1 0 0 0-1 1z', 'M15 8.5a4.5 4.5 0 0 1 0 7', 'M18 6a8 8 0 0 1 0 12', 'M7 15l1.5 5h2.5'],
  fish: ['M2.5 12c3-4.5 8-6 12.5-3.5L20 5v14l-5-3.5C10.5 18 5.5 16.5 2.5 12z', 'M7.5 11.2v.1'],
  chat: ['M4 5h16v11H9l-5 4z', 'M8 9.5h8', 'M8 12.5h5'],
  download: ['M12 3v12', 'M7 10l5 5 5-5', 'M4 19h16'],
  store: ['M4 9l1.5-5h13L20 9', 'M4 9h16v2a3 3 0 0 1-5.3 1.9A3 3 0 0 1 12 14a3 3 0 0 1-2.7-1.1A3 3 0 0 1 4 11z', 'M5.5 13.5V20h13v-6.5', 'M10 20v-4h4v4'],
  leaf: ['M5 19c0-8 5-13 15-14-1 10-6 15-14 15', 'M5 19c3-4 6-6 9-8'],
  heart: ['M12 20s-7-4.4-7-10a4 4 0 0 1 7-2.6A4 4 0 0 1 19 10c0 5.6-7 10-7 10z'],
  flag: ['M5 21V4', 'M5 4h11l-2 4 2 4H5'],
  pin: ['M9 3h6l-1 6 4 3H6l4-3z', 'M12 12v9'],
  lock: ['M6 11h12v9H6z', 'M8.5 11V8a3.5 3.5 0 0 1 7 0v3'],
  copy: ['M8 8h11v12H8z', 'M5 16V4h11'],
  // Staff panel
  home: ['M3 11l9-7 9 7', 'M5 10v10h14V10', 'M10 20v-6h4v6'],
  users: ['M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z', 'M2.5 20a6.5 6.5 0 0 1 13 0', 'M16 4.5a3.5 3.5 0 0 1 0 6.5', 'M18 14a6 6 0 0 1 3.5 6'],
  scroll: ['M7 4h11a2 2 0 0 1 2 2v1h-4', 'M16 7v11a2 2 0 0 1-4 0v-1H4v1a2 2 0 0 0 2 2h8', 'M7 4a2 2 0 0 0-2 2v11', 'M9 9h4', 'M9 12h4'],
  shield: ['M12 3l8 3v6c0 4.5-3.4 8.2-8 9-4.6-.8-8-4.5-8-9V6z', 'M8.5 12l2.5 2.5 4.5-5'],
  alert: ['M12 3l10 18H2z', 'M12 10v5', 'M12 18v.1'],
  news: ['M4 5h13v14H6a2 2 0 0 1-2-2z', 'M17 9h3v8a2 2 0 0 1-2 2', 'M7 9h7', 'M7 12h7', 'M7 15h4'],
  image: ['M3 5h18v14H3z', 'M3 16l5-5 4 4 3-3 6 6', 'M15.5 9.2v.1'],
  gallery: ['M7 7h14v12H7z', 'M4 4h14', 'M4 4v12', 'M7 16l4-4 3 3 2-2 5 5'],
  chart: ['M4 20V4', 'M4 20h16', 'M8 16v-5', 'M12 16V8', 'M16 16v-3'],
  user: ['M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8z', 'M4 21a8 8 0 0 1 16 0'],
  sliders: ['M4 6h10', 'M18 6h2', 'M4 12h4', 'M12 12h8', 'M4 18h12', 'M20 18h0', 'M16 4v4', 'M10 10v4', 'M18 16v4'],
  tag: ['M3 12V4h8l10 10-8 8z', 'M7.5 7.5v.1'],
  coins: ['M8 9c3.3 0 6-1.1 6-2.5S11.3 4 8 4 2 5.1 2 6.5 4.7 9 8 9z', 'M2 6.5v4C2 11.9 4.7 13 8 13s6-1.1 6-2.5v-4', 'M10 15.8c.9.1 1.9.2 3 .2 3.3 0 6-1.1 6-2.5v-4c0-1.4-2.7-2.5-6-2.5', 'M2 10.5v4C2 15.9 4.7 17 8 17c1 0 2-.1 2.8-.3'],
  folder: ['M3 6h6l2 2h10v11H3z'],
  rocket: ['M14 4c3-1 5-1 6 0 1 1 1 3 0 6l-6 6-6-6z', 'M8 10l-4 1 2 3', 'M14 16l-1 4-3-2', 'M7 17l-3 3', 'M15.5 8.5v.1'],
  gear: ['M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z', 'M12 2.5v3', 'M12 18.5v3', 'M2.5 12h3', 'M18.5 12h3', 'M5.3 5.3l2.1 2.1', 'M16.6 16.6l2.1 2.1', 'M5.3 18.7l2.1-2.1', 'M16.6 7.4l2.1-2.1'],
  logout: ['M10 4H5v16h5', 'M15 8l4 4-4 4', 'M19 12H9'],
  menu: ['M4 6h16', 'M4 12h16', 'M4 18h16'],
  close: ['M6 6l12 12', 'M18 6L6 18'],
  external: ['M14 4h6v6', 'M20 4l-9 9', 'M18 14v6H4V6h6'],
  // Catalog groups
  apple: ['M12 7c-2-1.5-7-1.5-7 4.5S8.5 21 12 19c3.5 2 7-1.5 7-7.5S14 5.5 12 7z', 'M12 7c0-2 1-3.5 3-4', 'M12 7c-1-1.5-2.5-2-4-2'],
  flower: ['M12 14a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z', 'M12 9c-2-3 0-6 0-6s2 3 0 6', 'M14.4 10.3c2.4-2.6 6-1.8 6-1.8s-1 3.5-4.5 3.7', 'M9.6 10.3C7.2 7.7 3.6 8.5 3.6 8.5s1 3.5 4.5 3.7', 'M12 14v7', 'M12 18c2 0 4-1.5 4-3'],
  paw: ['M7 9.5a1.7 2.2 0 1 0 0-.1', 'M10.5 6.5a1.7 2.2 0 1 0 0-.1', 'M14.5 6.5a1.7 2.2 0 1 0 0-.1', 'M18 9.5a1.7 2.2 0 1 0 0-.1', 'M12.5 12c-3 0-5.5 3.5-5.5 5.5 0 1.5 1.2 2.5 2.7 2.5 1.2 0 1.8-.7 2.8-.7s1.6.7 2.8.7c1.5 0 2.7-1 2.7-2.5 0-2-2.5-5.5-5.5-5.5z'],
  bowl: ['M3 11h18a9 9 0 0 1-18 0z', 'M8 20h8', 'M9 7c0-1.5 1-1.5 1-3', 'M13 7c0-1.5 1-1.5 1-3'],
  sprout: ['M12 21v-9', 'M12 12C12 8 9 6 5 6c0 4 3 6 7 6z', 'M12 14c0-4 3-6 7-6 0 4-3 6-7 6z', 'M7 21h10'],
  flask: ['M9 3h6', 'M10 3v6L4.5 18.5A1.7 1.7 0 0 0 6 21h12a1.7 1.7 0 0 0 1.5-2.5L14 9V3', 'M7 15h10'],
  wrench: ['M14.5 6.5a4 4 0 0 0 5 5l-9 9a2.1 2.1 0 0 1-3-3l9-9a4 4 0 0 0-2-2z', 'M17 3.5l-2.5 3 3 3 3-2.5'],
  search: ['M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14z', 'M20 20l-4-4'],
  chevron: ['M6 9l6 6 6-6'],
  bell: ['M6 16v-5a6 6 0 0 1 12 0v5l1.5 2.5h-15z', 'M10 21a2.2 2.2 0 0 0 4 0'],
  bookmark: ['M7 3.5h10v17l-5-3.8-5 3.8z'],
  share: ['M14 4.5l6.5 6-6.5 6', 'M20 10.5h-8.5A7.5 7.5 0 0 0 4 18v1.5'],
  forum: ['M4 4.5h16v11.5H9.5L4 20.5z', 'M8 8.5h8', 'M8 12h5'],
  bubble: ['M12 4c4.7 0 8.5 3.1 8.5 7s-3.8 7-8.5 7c-1 0-2-.1-2.9-.4L4.5 19.5l1.3-3.6A6.6 6.6 0 0 1 3.5 11c0-3.9 3.8-7 8.5-7z'],
  trophy: ['M8 4h8v5.5a4 4 0 0 1-8 0z', 'M8 6H5.2a3 3 0 0 0 3 4.3', 'M16 6h2.8a3 3 0 0 1-3 4.3', 'M12 13.5V17', 'M8 20.5h8', 'M9.5 17h5v3.5h-5z'],
  gem: ['M6.5 4h11l3.5 5-9 11.5L3 9z', 'M3 9h18', 'M9.5 4L12 9l2.5-5', 'M12 20.5L9 9', 'M12 20.5L15 9'],
  can: ['M4.5 10h10v9.5h-10z', 'M14.5 12.5l5.5-4.5 1 1.5', 'M7 10V8a2.5 2.5 0 0 1 5 0v2', 'M4.5 13.5H2.5'],
  plant: ['M12 21v-9', 'M12 12C12 7 8.5 4.5 4 4.5 4 9 7 12 12 12z', 'M12 14c0-4 3-6.5 8-6.5 0 4-3 6.5-8 6.5z'],
  dots: ['M5 12h.01', 'M12 12h.01', 'M19 12h.01'],
  play: ['M8 5.5v13l10.5-6.5z'],
  mail: ['M4 9l8-5 8 5v10H4z', 'M4 9l8 5.5L20 9', 'M9 18h6'],
};
export function icon(name, { size = 24, cls = 'ico-svg', label } = {}) {
  return svg('svg', { viewBox: '0 0 24 24', width: size, height: size, fill: 'none', stroke: 'currentColor', 'stroke-width': 1.7,
    'stroke-linecap': 'round', 'stroke-linejoin': 'round', class: cls, 'aria-hidden': label ? null : 'true', role: label ? 'img' : null, 'aria-label': label || null },
  (ICONS[name] || []).map(d => svg('path', { d })));
}

export const ROLE_LABELS = { Owner: 'Pemilik', Admin: 'Admin', Moderator: 'Moderator', Player: 'Warga' };
/** Badge for staff roles (nothing for players). */
export function roleBadge(role) {
  if (role === 'Owner') return h('span', { class: 'badge gold role' }, 'Pemilik');
  if (role === 'Admin') return h('span', { class: 'badge gold role' }, 'Admin');
  if (role === 'Moderator') return h('span', { class: 'badge blue role' }, 'Moderator');
  return null;
}
/** Author name linking to the profile page, plus a role badge for staff. */
export function authorLink(author, { badge = true } = {}) {
  if (!author) return h('span', { class: 'muted' }, 'Anonim');
  const name = typeof author === 'string' ? author : author.username;
  return h('span', { class: 'author' },
    h('a', { href: `#/warga/${encodeURIComponent(name)}` }, name),
    badge && author.role ? [' ', roleBadge(author.role)] : null);
}

const relFmt = new Intl.RelativeTimeFormat('id-ID', { numeric: 'auto' });
/** "5 menit yang lalu", falling back to a date for older timestamps. */
export function fmtRelative(s) {
  const d = toDate(s);
  if (!d || isNaN(d)) return '—';
  const sec = Math.round((d - Date.now()) / 1000);
  const abs = Math.abs(sec);
  if (abs < 60) return 'baru saja';
  if (abs < 3600) return relFmt.format(Math.round(sec / 60), 'minute');
  if (abs < 86400) return relFmt.format(Math.round(sec / 3600), 'hour');
  if (abs < 86400 * 7) return relFmt.format(Math.round(sec / 86400), 'day');
  return fmtDate(s);
}
export function timeEl(s, { relative = true } = {}) {
  return h('time', { datetime: toDate(s)?.toISOString?.() || null, title: fmtDateTime(s) }, relative ? fmtRelative(s) : fmtDateTime(s));
}

export function fmtBytes(n) {
  if (n === null || n === undefined || isNaN(n)) return '—';
  if (n < 1024) return `${fmtNum(n)} B`;
  if (n < 1024 * 1024) return `${new Intl.NumberFormat('id-ID', { maximumFractionDigits: 0 }).format(n / 1024)} KB`;
  return `${new Intl.NumberFormat('id-ID', { maximumFractionDigits: 1 }).format(n / (1024 * 1024))} MB`;
}

/** Page navigation for zero-based paged lists. hrefFor(page) builds the link. */
export function pager(page, total, pageSize, hrefFor) {
  const pages = Math.max(1, Math.ceil((total || 0) / pageSize));
  if (pages <= 1) return null;
  return h('nav', { class: 'pager', 'aria-label': 'Halaman' },
    h('a', { class: 'btn secondary small', href: hrefFor(page - 1), style: page <= 0 ? 'visibility:hidden' : null }, '‹ Sebelumnya'),
    h('span', null, `Halaman ${fmtNum(page + 1)} dari ${fmtNum(pages)}`),
    h('a', { class: 'btn secondary small', href: hrefFor(page + 1), style: page >= pages - 1 ? 'visibility:hidden' : null }, 'Berikutnya ›'));
}

/** <img> that only accepts same-origin paths or https URLs. */
export function safeImg(url, attrs = {}) {
  const u = String(url || '');
  if (!(u.startsWith('/') && !u.startsWith('//')) && !/^https:\/\//i.test(u)) return null;
  return h('img', { src: u, loading: 'lazy', decoding: 'async', alt: '', ...attrs });
}
