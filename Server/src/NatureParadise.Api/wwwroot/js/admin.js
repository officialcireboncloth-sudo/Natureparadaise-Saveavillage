// Admin pages (role === "Admin"). Every endpoint lives under /api/admin and answers 403 for others.
import * as api from './api.js';
import {
  h, mount, loading, note, errorNote, empty, pageHead, stat, table, toast, openDialog, confirmDialog,
  fmtGold, fmtNum, goldSpan, signedGold, fmtDateTime, reasonLabel, field, formError, showFieldErrors, clearFieldErrors,
  setFieldError, busy, hashFor, go, roleBadge, ROLE_LABELS,
} from './ui.js';
import { categoryLabel, getCatalog, rulesBox } from './player.js';
import { muteDialog } from './forum.js';

// [path, label, who, icon] — who: 'staff' (Owner, Admin or Moderator), 'admin' (Owner or Admin), 'owner'.
// The panel at /admin/ (js/panel.js) draws these in its sidebar.
export const SECTIONS = [
  ['Ringkasan', [
    ['/', 'Dasbor', 'staff', 'home'],
    ['/tim', 'Tim Pengurus', 'admin', 'users'],
    ['/audit', 'Log Audit', 'admin', 'scroll'],
    ['/keamanan', 'Keamanan Akun', 'staff', 'shield'],
  ]],
  ['Pengurus Desa', [
    ['/pengurus/laporan', 'Laporan Forum', 'staff', 'flag'],
    ['/pengurus/artikel', 'Artikel', 'staff', 'news'],
    ['/pengurus/media', 'Media', 'staff', 'image'],
    ['/pengurus/galeri', 'Galeri', 'staff', 'gallery'],
    ['/pengurus/log', 'Log Moderasi', 'staff', 'book'],
  ]],
  ['Ekonomi & Pemain', [
    ['/admin', 'Statistik', 'admin', 'chart'],
    ['/admin/pemain', 'Pemain', 'admin', 'user'],
    ['/admin/tanda', 'Tanda Curang', 'admin', 'alert'],
    ['/admin/pengaturan', 'Pengaturan Ekonomi', 'admin', 'sliders'],
    ['/admin/katalog', 'Katalog Harga', 'admin', 'tag'],
    ['/admin/kas', 'Kas Desa', 'admin', 'coins'],
  ]],
  ['Portal', [
    ['/admin/kategori', 'Kategori Forum', 'admin', 'folder'],
    ['/admin/rilis', 'Rilis Game', 'admin', 'rocket'],
    ['/admin/portal', 'Pengaturan Portal', 'admin', 'gear'],
  ]],
];

/** Landing page of the panel for the current account. */
export function panelHome() { return '/admin/#/'; }

/** Page frame inside the panel: heading plus a body to fill. Navigation lives in the panel sidebar. */
export function shell(view, ctx, title, subtitle, ...right) {
  const body = h('div', { class: 'pnl-page-body' }, loading());
  mount(view, pageHead(title, subtitle, ...right), body);
  return body;
}

// ---------- Re-confirmation (password + two-step code) for sensitive actions ----------
function reauthDialog() {
  const pw = h('input', { type: 'password', name: 'password', autocomplete: 'current-password', autofocus: true });
  const code = h('input', { type: 'text', name: 'code', autocomplete: 'one-time-code', inputmode: 'numeric', maxlength: 20, placeholder: '123456' });
  const err = formError();
  const form = h('form', { class: 'form', novalidate: true },
    h('p', null, 'Tindakan ini sensitif. Konfirmasi dengan kata sandi dan kode verifikasi 2 langkah Anda. Konfirmasi berlaku 5 menit.'),
    err.el, field('Kata sandi', pw), field('Kode verifikasi', code, 'Kode 6 angka dari aplikasi autentikator, atau kode cadangan.'));
  return openDialog('Konfirmasi identitas', (close) => {
    const ok = h('button', { class: 'btn', type: 'button' }, 'Konfirmasi');
    const run = async () => {
      err.hide(); clearFieldErrors(form);
      if (!pw.value) return setFieldError(form, 'password', 'Isi kata sandi.');
      try {
        const token = await busy(ok, () => api.reauth(pw.value, code.value.replace(/\s+/g, '')), 'Memeriksa…');
        close(token);
      } catch (ex) { const rest = showFieldErrors(form, ex); err.show(ex, rest); code.value = ''; }
    };
    ok.addEventListener('click', run);
    form.addEventListener('submit', (e) => { e.preventDefault(); run(); });
    return { body: form, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), ok] };
  });
}

/**
 * Runs fn(headers) with an X-Reauth-Token header, asking for password + code first when there is no fresh token.
 * Throws an Error with .cancelled = true when the person cancels.
 */
export async function withReauth(fn) {
  for (let attempt = 0; attempt < 2; attempt++) {
    let token = api.currentReauthToken();
    if (!token) token = await reauthDialog();
    if (!token) { const e = new Error('Dibatalkan: tindakan ini perlu konfirmasi kata sandi.'); e.cancelled = true; throw e; }
    try {
      return await fn({ 'X-Reauth-Token': token });
    } catch (ex) {
      if (ex.code === 'reauth_required' && attempt === 0) { api.forgetReauth(); continue; }
      throw ex;
    }
  }
  return undefined;
}

const numInput = (name, value, attrs = {}) => h('input', { type: 'number', name, value: value ?? '', step: 1, inputmode: 'numeric', ...attrs });

// ======================================================================
// Statistik
// ======================================================================
export async function stats(view, ctx) {
  const body = shell(view, ctx, 'Statistik', 'Ringkasan ekonomi dan aktivitas pemain.',
    h('button', { class: 'btn secondary small', onclick: ctx.rerender }, 'Muat ulang'));
  let s;
  try { s = await api.get('/api/admin/stats'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  mount(body,
    h('h2', null, 'Pemain'),
    h('div', { class: 'grid stats' },
      stat('Jumlah akun', fmtNum(s.accounts), { href: '#/admin/pemain' }),
      stat('Pemain aktif 24 jam', fmtNum(s.activePlayers24h)),
      stat('Tanda curang terbuka', fmtNum(s.openFlags), { cls: s.openFlags ? 'warn' : '', href: '#/admin/tanda' }),
      stat('Transaksi ditolak 24 jam', fmtNum(s.rejectedTransactions24h), { cls: s.rejectedTransactions24h ? 'warn' : '', href: '#/admin/pemain?rejected=1' })),
    h('h2', null, 'Ekonomi'),
    h('div', { class: 'grid stats' },
      stat('Gold di dompet pemain', fmtGold(s.goldInWallets), { cls: 'gold' }),
      stat('Kas Desa', fmtGold(s.treasury), { cls: 'gold', href: '#/admin/kas' }),
      stat('Jualan aktif', fmtNum(s.activeListings)),
      stat('Transaksi pasar 24 jam', fmtNum(s.trades24h)),
      stat('Volume pasar 24 jam', fmtGold(s.tradeVolume24h)),
      stat('Pajak terkumpul 24 jam', fmtGold(s.taxCollected24h))));
}

// ======================================================================
// Pengaturan Ekonomi
// ======================================================================
const SETTING_FIELDS = [
  ['startingGold', 'Modal awal (G)', 'Gold awal untuk setiap game baru.'],
  ['salesTaxPercent', 'Pajak penjualan (%)', '0–50. Masuk ke Kas Desa.'],
  ['listingFeePercent', 'Biaya pasang (%)', '0–50. Dari total harga jualan.'],
  ['minPricePercent', 'Harga minimum (% acuan)', 'Minimal 1, tidak boleh melebihi harga maksimum.'],
  ['maxPricePercent', 'Harga maksimum (% acuan)', 'Maksimal 10000.'],
  ['listingHours', 'Masa tayang (jam)', '1–720 jam.'],
  ['maxActiveListings', 'Batas jualan aktif per pemain', '1–200.'],
  ['maxEarnPerTransaction', 'Maks. pendapatan per transaksi (G)', 'Transaksi game di atas ini ditolak.'],
  ['dailyEarnSoftCap', 'Batas lunak pendapatan harian (G)', 'Melewati batas ini memunculkan tanda curang.'],
  ['farmResetCooldownHours', 'Jeda game baru (jam)', 'Waktu tunggu sebelum boleh memulai game baru lagi.'],
];

export async function settings(view, ctx) {
  const body = shell(view, ctx, 'Pengaturan Ekonomi', 'Mengubah aturan berlaku untuk semua pemain (game dan web).');
  let s;
  try { s = await api.get('/api/admin/settings'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const err = formError();
  const inputs = Object.fromEntries(SETTING_FIELDS.map(([name]) => [name, numInput(name, s[name], { required: true })]));
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Simpan pengaturan');
  const form = h('form', { class: 'form card', novalidate: true },
    err.el,
    h('div', { class: 'form-grid' }, SETTING_FIELDS.map(([name, label, hint]) => field(label, inputs[name], hint))),
    h('p', { class: 'muted small-text' }, `Versi katalog saat ini: ${s.catalogVersion}. Setiap penyimpanan menaikkan versi agar game memuat ulang aturan.`),
    h('div', { class: 'form-actions' }, submit, h('button', { class: 'btn secondary', type: 'reset' }, 'Kembalikan')));
  form.addEventListener('reset', () => setTimeout(() => { clearFieldErrors(form); err.hide(); }));
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide();
    clearFieldErrors(form);
    const update = { ...s };
    let bad = false;
    for (const [name] of SETTING_FIELDS) {
      const v = inputs[name].value.trim();
      if (v === '' || !/^-?\d+$/.test(v)) { setFieldError(form, name, 'Isi dengan bilangan bulat.'); bad = true; continue; }
      update[name] = parseInt(v, 10);
    }
    if (bad) return;
    const ok = await confirmDialog('Simpan pengaturan ekonomi?', 'Perubahan langsung berlaku untuk semua pemain.', { confirmText: 'Simpan' });
    if (!ok) return;
    try {
      const saved = await busy(submit, () => api.put('/api/admin/settings', update), 'Menyimpan…');
      s = saved || update;
      for (const [name] of SETTING_FIELDS) { inputs[name].value = s[name]; inputs[name].defaultValue = s[name]; }
      toast('Pengaturan ekonomi disimpan.');
      ctx.rerender();
    } catch (ex) {
      const rest = showFieldErrors(form, ex);
      err.show(ex, rest);
    }
  });
  mount(body, h('div', { class: 'grid two' }, form, h('div', null, h('p', { class: 'muted' }, 'Pratinjau aturan yang dilihat pemain:'), rulesBox(s))));
}

// ======================================================================
// Katalog Harga
// ======================================================================
export async function catalog(view, ctx) {
  const q = ctx.query.get('q') || '';
  const importBtn = h('button', { class: 'btn secondary', type: 'button' }, 'Impor ulang dari CSV');
  const body = shell(view, ctx, 'Katalog Harga', 'Harga beli/jual toko dan harga jual per bintang.', importBtn);

  importBtn.addEventListener('click', async () => {
    const ok = await confirmDialog('Impor ulang katalog dari CSV?',
      [h('p', null, 'Katalog akan dibaca ulang dari file CSV game.'),
        note('error', h('p', null, h('strong', null, 'Perhatian: '), 'semua perubahan harga manual yang dibuat di sini akan ditimpa.'))],
      { confirmText: 'Ya, impor ulang', danger: true });
    if (!ok) return;
    try {
      const r = await busy(importBtn, () => withReauth(headers => api.post('/api/admin/catalog/import', {}, { headers })), 'Mengimpor…');
      toast(`Impor selesai: ${fmtNum(r.items)} barang, ${fmtNum(r.shopOverrides)} harga toko, ${fmtNum(r.cafeOffers)} menu cafe.`);
      getCatalog(true).catch(() => {});
      ctx.rerender();
    } catch (err) { toast(err.message, 'error'); }
  });

  let items;
  try { items = await api.get('/api/admin/catalog' + (q ? '?q=' + encodeURIComponent(q) : '')); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const search = h('input', { type: 'search', name: 'q', value: q, placeholder: 'ID atau nama barang…', id: 'cq' });
  const searchForm = h('form', { class: 'toolbar', role: 'search' },
    h('div', { class: 'field wide' }, h('label', { for: 'cq' }, 'Cari barang'), search),
    h('button', { class: 'btn', type: 'submit' }, 'Cari'));
  searchForm.addEventListener('submit', (e) => { e.preventDefault(); go('/admin/katalog', { q: search.value.trim() }); });

  const rows = items.map(item => catalogRow(item));
  mount(body,
    searchForm,
    note('info', h('p', null, 'Ubah angka lalu tekan ', h('strong', null, 'Simpan'), ' di baris itu. Kosongkan kelima harga bintang untuk memakai harga jual dasar. Harga acuan/min/maks pasar dihitung server.')),
    items.length ? h('div', { class: 'table-wrap' }, h('table', null,
      h('thead', null, h('tr', null,
        h('th', null, 'Barang'), h('th', null, 'Kategori'),
        h('th', { class: 'num' }, 'Harga beli'), h('th', { class: 'num' }, 'Harga jual'),
        [1, 2, 3, 4, 5].map(n => h('th', { class: 'num' }, `${n}★`)),
        h('th', { class: 'num' }, 'Acuan pasar'), h('th', null, ''))),
      h('tbody', null, rows))) : empty('Tidak ada barang', q ? 'Coba kata kunci lain.' : 'Katalog kosong. Coba impor dari CSV.'),
    h('p', { class: 'muted small-text mt' }, `${fmtNum(items.length)} barang ditampilkan.`));
}

function catalogRow(item) {
  const starsArr = Array.isArray(item.sellPricesByStars) && item.sellPricesByStars.length === 5 ? item.sellPricesByStars : null;
  const buy = numInput('buyPrice', item.buyPrice, { min: 0, 'aria-label': `Harga beli ${item.displayName}` });
  const sell = numInput('sellPrice', item.sellPrice, { min: 0, 'aria-label': `Harga jual ${item.displayName}` });
  const starInputs = [0, 1, 2, 3, 4].map(i => numInput(`star${i + 1}`, starsArr ? starsArr[i] : '', { min: 0, class: 'star', 'aria-label': `Harga ${i + 1} bintang ${item.displayName}`, placeholder: '—' }));
  const saveBtn = h('button', { class: 'btn small', type: 'button', disabled: true }, 'Simpan');
  const refCell = h('td', { class: 'num small-text' });
  const drawRef = (it) => mount(refCell,
    it.tradeable ? [fmtGold(it.referencePrice), h('br'), h('span', { class: 'muted' }, `${fmtNum(it.minPrice)}–${fmtNum(it.maxPrice)}`)] : h('span', { class: 'badge gray' }, 'Tidak diperdagangkan'));
  drawRef(item);

  const all = [buy, sell, ...starInputs];
  const tr = h('tr', null,
    h('td', null, h('strong', null, item.displayName), h('br'), h('small', { class: 'muted' }, item.itemId)),
    h('td', null, categoryLabel(item.category)),
    h('td', { class: 'num' }, buy), h('td', { class: 'num' }, sell),
    starInputs.map(s => h('td', { class: 'num' }, s)),
    refCell,
    h('td', { class: 'actions' }, saveBtn));
  let original = all.map(i => i.value);
  const markDirty = () => {
    const dirty = all.some((inp, i) => inp.value !== original[i]);
    tr.classList.toggle('dirty', dirty);
    saveBtn.disabled = !dirty;
  };
  all.forEach(i => i.addEventListener('input', markDirty));

  saveBtn.addEventListener('click', async () => {
    all.forEach(i => i.classList.remove('invalid'));
    const intOf = (inp) => /^\d+$/.test(inp.value.trim()) ? parseInt(inp.value, 10) : NaN;
    const b = intOf(buy), s = intOf(sell);
    if (Number.isNaN(b)) { buy.classList.add('invalid'); toast('Harga beli harus bilangan bulat ≥ 0.', 'error'); return; }
    if (Number.isNaN(s)) { sell.classList.add('invalid'); toast('Harga jual harus bilangan bulat ≥ 0.', 'error'); return; }
    const filled = starInputs.filter(i => i.value.trim() !== '');
    let starPrices = null;
    if (filled.length) {
      if (filled.length !== 5) { starInputs.filter(i => i.value.trim() === '').forEach(i => i.classList.add('invalid')); toast('Isi kelima harga bintang, atau kosongkan semuanya.', 'error'); return; }
      starPrices = starInputs.map(intOf);
      const badIdx = starPrices.findIndex(Number.isNaN);
      if (badIdx >= 0) { starInputs[badIdx].classList.add('invalid'); toast('Harga bintang harus bilangan bulat ≥ 0.', 'error'); return; }
    }
    try {
      const saved = await busy(saveBtn, () => api.put(`/api/admin/catalog/${encodeURIComponent(item.itemId)}`, { buyPrice: b, sellPrice: s, sellPricesByStars: starPrices }), '…');
      if (saved && typeof saved === 'object' && saved.itemId) {
        buy.value = saved.buyPrice; sell.value = saved.sellPrice;
        const sp = Array.isArray(saved.sellPricesByStars) && saved.sellPricesByStars.length === 5 ? saved.sellPricesByStars : null;
        starInputs.forEach((inp, i) => { inp.value = sp ? sp[i] : ''; });
        drawRef(saved);
      }
      original = all.map(i => i.value);
      markDirty();
      toast(`Harga ${item.displayName} disimpan.`);
      getCatalog(true).catch(() => {});
    } catch (err) {
      const fieldMap = { buyPrice: [buy], buy_price: [buy], sellPrice: [sell], sell_price: [sell], sellPricesByStars: starInputs, sell_prices_by_stars: starInputs };
      for (const k of Object.keys(err.errors || {})) (fieldMap[k] || fieldMap[k.charAt(0).toLowerCase() + k.slice(1)] || []).forEach(i => i.classList.add('invalid'));
      const msgs = err.errors ? Object.values(err.errors).flat() : [];
      toast([err.message, ...msgs].join(' '), 'error');
    }
  });
  return tr;
}

// ======================================================================
// Pemain
// ======================================================================
export async function players(view, ctx) {
  const q = ctx.query.get('q') || '';
  const selectedId = ctx.query.get('akun') || '';
  const rejectedOnly = ctx.query.get('rejected') === '1';
  const body = shell(view, ctx, 'Pemain', 'Cari akun, blokir, sesuaikan Gold, dan periksa buku besar.');

  let accounts;
  try { accounts = await api.get('/api/admin/accounts' + (q ? '?q=' + encodeURIComponent(q) : '')); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const me = api.getAccount();
  const selected = accounts.find(a => a.id === selectedId) || null;

  const search = h('input', { type: 'search', name: 'q', value: q, placeholder: 'Nama pengguna atau email…', id: 'pq' });
  const searchForm = h('form', { class: 'toolbar', role: 'search' },
    h('div', { class: 'field wide' }, h('label', { for: 'pq' }, 'Cari pemain'), search),
    h('button', { class: 'btn', type: 'submit' }, 'Cari'));
  searchForm.addEventListener('submit', (e) => { e.preventDefault(); go('/admin/pemain', { q: search.value.trim() }); });

  const ledgerHolder = h('div', { class: 'card', id: 'ledger' }, loading());

  const banToggle = async (a, btn) => {
    const banning = !a.isBanned;
    const ok = await confirmDialog(banning ? `Blokir ${a.username}?` : `Buka blokir ${a.username}?`,
      banning ? 'Pemain tidak bisa masuk ke game maupun web, dan semua sesinya diakhiri.' : 'Pemain bisa masuk kembali.',
      { confirmText: banning ? 'Blokir' : 'Buka blokir', danger: banning });
    if (!ok) return;
    try {
      await busy(btn, () => api.post(`/api/admin/accounts/${a.id}/ban`, { banned: banning }), '…');
      toast(banning ? `${a.username} diblokir.` : `Blokir ${a.username} dibuka.`);
      ctx.rerender();
    } catch (err) { toast(err.message, 'error'); }
  };

  // Owner: any role except Owner. Admin: only Player <-> Moderator (the server enforces the same rules).
  const owner = api.isOwner();
  const roleSelect = (a) => {
    if (a.role === 'Owner') return roleBadge('Owner');
    const locked = a.id === me?.id || (a.role === 'Admin' && !owner);
    const sel = h('select', { class: 'role-select', 'aria-label': `Peran ${a.username}`, disabled: locked ? true : null,
      title: a.id === me?.id ? 'Tidak bisa mengubah peran sendiri' : (locked ? 'Hanya Pemilik yang bisa mengubah peran Admin' : null) },
    ['Player', 'Moderator', 'Admin'].map(r => h('option', { value: r, disabled: r === 'Admin' && !owner ? true : null }, ROLE_LABELS[r])));
    sel.value = a.role || 'Player';
    sel.addEventListener('change', async () => {
      const role = sel.value;
      const explain = role === 'Admin' ? 'Admin bisa mengubah ekonomi, peran, dan semua pengaturan.'
        : role === 'Moderator' ? 'Moderator bisa memoderasi forum dan mengelola artikel, media, dan galeri.'
          : 'Akun kembali menjadi warga biasa tanpa akses pengurus.';
      const note2 = 'Semua sesi akun ini akan diakhiri. Admin wajib memakai verifikasi 2 langkah sebelum aksesnya aktif.';
      const ok = await confirmDialog(`Ubah peran ${a.username}?`, [h('p', null, `Peran baru: ${ROLE_LABELS[role]}.`), h('p', null, explain), h('p', { class: 'muted small-text' }, note2)],
        { confirmText: 'Ubah peran', danger: role === 'Admin' });
      if (!ok) { sel.value = a.role || 'Player'; return; }
      sel.disabled = true;
      try {
        await withReauth(headers => api.post(`/api/admin/accounts/${a.id}/role`, { role }, { headers }));
        a.role = role;
        toast(`Peran ${a.username} sekarang ${ROLE_LABELS[role]}.`);
      } catch (err) {
        sel.value = a.role || 'Player';
        toast(err.message, 'error');
      } finally { sel.disabled = false; }
    });
    return sel;
  };

  const tableEl = accounts.length ? table([
    { label: 'Pemain', render: a => h('span', null, h('a', { href: `#/warga/${encodeURIComponent(a.username)}` }, h('strong', null, a.username)), ' ',
      roleBadge(a.role), ' ',
      a.isBanned ? h('span', { class: 'badge red' }, 'Diblokir') : null,
      h('br'), h('small', { class: 'muted' }, a.email)) },
    { label: 'Peran', render: a => roleSelect(a) },
    { label: 'Saldo', cls: 'num', render: a => goldSpan(a.balance) },
    { label: 'Tanda', cls: 'num', render: a => a.openFlags ? h('a', { class: 'badge red', href: '#/admin/tanda' }, fmtNum(a.openFlags)) : '0' },
    { label: 'Daftar', render: a => h('span', { class: 'small-text' }, fmtDateTime(a.createdAtUtc)) },
    { label: 'Terakhir masuk', render: a => h('span', { class: 'small-text' }, a.lastLoginAtUtc ? fmtDateTime(a.lastLoginAtUtc) : '—') },
    { label: '', cls: 'actions', render: a => {
      const banBtn = h('button', { class: `btn small ${a.isBanned ? 'secondary' : 'danger'}`, type: 'button', disabled: a.id === me?.id ? true : null, title: a.id === me?.id ? 'Tidak bisa memblokir diri sendiri' : null }, a.isBanned ? 'Buka blokir' : 'Blokir');
      banBtn.addEventListener('click', () => banToggle(a, banBtn));
      return h('span', null,
        h('a', { class: 'btn small secondary', href: hashFor('/admin/pemain', { q, akun: a.id }) }, 'Buku besar'),
        h('button', { class: 'btn small gold', type: 'button', onclick: () => adjustDialog(a, ctx) }, 'Gold'),
        a.id === me?.id ? null : h('button', { class: 'btn small secondary', type: 'button', onclick: () => muteDialog(a) }, 'Bisukan di forum'),
        banBtn);
    } },
  ], accounts, { rowClass: a => a.id === selectedId ? 'selected' : '' }) : empty('Tidak ada pemain', q ? 'Coba kata kunci lain.' : null);

  mount(body, searchForm, tableEl, h('p', { class: 'muted small-text mt' }, `${fmtNum(accounts.length)} akun ditampilkan.`), ledgerHolder);
  loadLedger(ledgerHolder, ctx, { q, selectedId, selected, rejectedOnly });
}

async function loadLedger(holder, ctx, { q, selectedId, selected, rejectedOnly }) {
  const params = new URLSearchParams({ limit: '200' });
  if (selectedId) params.set('accountId', selectedId);
  if (rejectedOnly) params.set('rejectedOnly', 'true');
  let rows;
  try { rows = await api.get('/api/admin/ledger?' + params); } catch (err) { mount(holder, errorNote(err, ctx.rerender)); return; }
  if (!ctx.alive()) return;

  const toggle = h('input', { type: 'checkbox', checked: rejectedOnly });
  toggle.addEventListener('change', () => go('/admin/pemain', { q, akun: selectedId, rejected: toggle.checked ? '1' : '' }));
  const who = selected ? selected.username : (selectedId ? (rows[0]?.username || 'akun terpilih') : null);
  mount(holder,
    h('div', { class: 'card-head' },
      h('h2', null, who ? `Buku besar: ${who}` : 'Buku besar (semua akun)'),
      h('div', { class: 'form-actions' },
        h('label', { class: 'check' }, toggle, 'Hanya yang ditolak'),
        selectedId ? h('a', { class: 'btn small secondary', href: hashFor('/admin/pemain', { q, rejected: rejectedOnly ? '1' : '' }) }, 'Tampilkan semua akun') : null)),
    rows.length ? table([
      { label: 'Waktu', render: r => h('span', { class: 'nowrap small-text' }, fmtDateTime(r.createdAtUtc)) },
      selectedId ? null : { label: 'Akun', render: r => r.username ? h('a', { href: hashFor('/admin/pemain', { q, akun: r.accountId }) }, r.username) : h('span', { class: 'badge gold' }, 'Kas Desa') },
      { label: 'Keterangan', render: r => h('span', null, reasonLabel(r.reason),
        r.itemId ? h('small', { class: 'muted' }, ` · ${r.itemId}${r.quantity ? ' × ' + fmtNum(r.quantity) : ''}`) : null,
        r.note ? h('div', { class: 'small-text muted' }, r.note) : null) },
      { label: 'Jumlah', cls: 'num', render: r => signedGold(r.amount) },
      { label: 'Saldo', cls: 'num', render: r => r.status === 'Rejected' ? '—' : fmtGold(r.balanceAfter) },
      { label: 'Status', render: r => r.status === 'Rejected'
        ? h('span', null, h('span', { class: 'badge red' }, 'Ditolak'), r.rejectCode ? h('small', { class: 'muted' }, ' ' + r.rejectCode) : null)
        : h('span', { class: 'badge green' }, 'Diterima') },
    ].filter(Boolean), rows, { rowClass: r => r.status === 'Rejected' ? 'rejected' : '' }) : empty('Tidak ada catatan', rejectedOnly ? 'Tidak ada transaksi yang ditolak.' : null));
}

function adjustDialog(a, ctx) {
  const amount = numInput('amount', '', { required: true, autofocus: true, placeholder: 'mis. 500 atau -200' });
  const noteInput = h('textarea', { name: 'note', required: true, maxlength: 200, placeholder: 'Alasan penyesuaian (wajib)' });
  const err = formError();
  const preview = h('p', { class: 'muted' });
  const form = h('form', { class: 'form', novalidate: true },
    h('p', null, `Saldo ${a.username} sekarang: `, goldSpan(a.balance)),
    err.el,
    field('Jumlah Gold (negatif untuk mengurangi)', amount),
    field('Catatan', noteInput),
    preview);
  const upd = () => {
    const n = parseInt(amount.value, 10);
    preview.textContent = Number.isFinite(n) && n !== 0 ? `Perkiraan saldo setelahnya: ${fmtGold(a.balance + n)}` : '';
  };
  // Two-step confirmation inside the dialog: "Lanjutkan" → summary → "Ya, sesuaikan".
  const confirmBox = h('div', { class: 'note info', hidden: true });
  form.appendChild(confirmBox);
  let confirming = false;
  const resetConfirm = (submit) => { confirming = false; confirmBox.hidden = true; if (submit) submit.textContent = 'Lanjutkan'; };

  return openDialog(`Sesuaikan Gold: ${a.username}`, (close) => {
    const submit = h('button', { class: 'btn gold', type: 'button' }, 'Lanjutkan');
    amount.addEventListener('input', () => { upd(); resetConfirm(submit); });
    noteInput.addEventListener('input', () => resetConfirm(submit));
    const run = async () => {
      err.hide();
      clearFieldErrors(form);
      const v = amount.value.trim();
      if (!/^-?\d+$/.test(v) || parseInt(v, 10) === 0) return setFieldError(form, 'amount', 'Isi bilangan bulat selain 0.');
      if (!noteInput.value.trim()) return setFieldError(form, 'note', 'Catatan wajib diisi.');
      const n = parseInt(v, 10);
      if (!confirming) {
        confirming = true;
        mount(confirmBox, h('div', null, h('p', null, h('strong', null, `${n > 0 ? 'Tambah' : 'Kurangi'} ${fmtGold(Math.abs(n))} ${n > 0 ? 'ke' : 'dari'} ${a.username}?`)),
          h('p', null, `Perkiraan saldo: ${fmtGold(a.balance + n)}. Tercatat di buku besar sebagai "Penyesuaian admin".`)));
        confirmBox.hidden = false;
        submit.textContent = 'Ya, sesuaikan';
        return;
      }
      try {
        const res = await busy(submit, () => withReauth(headers => api.post(`/api/admin/accounts/${a.id}/adjust`, { amount: n, note: noteInput.value.trim() }, { headers })), 'Menyimpan…');
        close(res);
      } catch (ex) {
        resetConfirm(submit);
        const rest = showFieldErrors(form, ex);
        err.show(ex, rest);
      }
    };
    submit.addEventListener('click', run);
    form.addEventListener('submit', (e) => { e.preventDefault(); run(); });
    return { body: form, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), submit] };
  }).then((res) => {
    if (!res) return;
    toast(`Saldo ${a.username} sekarang ${fmtGold(res.balance)}.`);
    ctx.rerender();
  });
}

// ======================================================================
// Tanda Curang
// ======================================================================
export async function flags(view, ctx) {
  const showResolved = ctx.query.get('status') === 'selesai';
  const body = shell(view, ctx, 'Tanda Curang', 'Aktivitas mencurigakan yang ditandai otomatis oleh server.');
  let rows;
  try { rows = await api.get('/api/admin/flags?open=' + (showResolved ? 'false' : 'true')); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const resolve = async (f, btn) => {
    const ok = await confirmDialog('Tandai selesai?', `Tanda "${f.code}" untuk ${f.username} akan ditutup.`, { confirmText: 'Selesaikan' });
    if (!ok) return;
    try {
      await busy(btn, () => api.post(`/api/admin/flags/${f.id}/resolve`, {}), '…');
      toast('Tanda ditandai selesai.');
      ctx.rerender();
    } catch (err) { toast(err.message, 'error'); }
  };

  mount(body,
    h('div', { class: 'tabs' },
      h('a', { href: '#/admin/tanda', class: showResolved ? '' : 'active' }, 'Terbuka'),
      h('a', { href: '#/admin/tanda?status=selesai', class: showResolved ? 'active' : '' }, 'Selesai')),
    rows.length ? table([
      { label: 'Waktu', render: f => h('span', { class: 'nowrap small-text' }, fmtDateTime(f.createdAtUtc)) },
      { label: 'Pemain', render: f => h('a', { href: hashFor('/admin/pemain', { q: f.username, akun: f.accountId }) }, f.username) },
      { label: 'Kode', render: f => h('span', { class: 'badge red' }, f.code) },
      { label: 'Detail', render: f => h('span', { class: 'small-text' }, f.detail) },
      showResolved
        ? { label: 'Diselesaikan', render: f => h('span', { class: 'small-text' }, fmtDateTime(f.resolvedAtUtc)) }
        : { label: '', cls: 'actions', render: f => { const b = h('button', { class: 'btn small', type: 'button' }, 'Selesaikan'); b.addEventListener('click', () => resolve(f, b)); return b; } },
    ], rows) : empty(showResolved ? 'Belum ada tanda yang diselesaikan' : 'Tidak ada tanda terbuka', showResolved ? null : 'Semua aman di desa.'));
}

// ======================================================================
// Kas Desa (admin)
// ======================================================================
export async function treasury(view, ctx) {
  const body = shell(view, ctx, 'Kas Desa', 'Belanjakan Kas Desa untuk proyek bersama.');
  let t;
  try { t = await api.get('/api/treasury', { auth: false }); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const err = formError();
  const amount = numInput('amount', '', { min: 1, required: true, placeholder: 'mis. 5000' });
  const noteInput = h('textarea', { name: 'note', required: true, maxlength: 200, placeholder: 'mis. Perbaikan jembatan desa' });
  const submit = h('button', { class: 'btn gold', type: 'submit' }, 'Belanjakan');
  const form = h('form', { class: 'form', novalidate: true },
    err.el,
    field('Jumlah (G)', amount),
    field('Proyek / catatan (wajib)', noteInput, 'Catatan tampil untuk semua pemain di halaman Kas Desa.'),
    h('div', { class: 'form-actions' }, submit));
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide();
    clearFieldErrors(form);
    const v = amount.value.trim();
    if (!/^\d+$/.test(v) || parseInt(v, 10) <= 0) return setFieldError(form, 'amount', 'Isi bilangan bulat lebih dari 0.');
    if (!noteInput.value.trim()) return setFieldError(form, 'note', 'Catatan wajib diisi.');
    const n = parseInt(v, 10);
    const ok = await confirmDialog('Belanjakan Kas Desa?',
      [h('p', null, 'Ambil ', goldSpan(n), ' dari Kas Desa untuk:'), h('p', null, h('strong', null, noteInput.value.trim())),
        h('p', { class: 'muted' }, `Saldo setelahnya: ${fmtGold(t.balance - n)}`)],
      { confirmText: 'Belanjakan', danger: true });
    if (!ok) return;
    try {
      await busy(submit, () => withReauth(headers => api.post('/api/admin/treasury/spend', { amount: n, note: noteInput.value.trim() }, { headers })), 'Memproses…');
      toast(`${fmtGold(n)} dibelanjakan dari Kas Desa.`);
      ctx.rerender();
    } catch (ex) {
      const rest = showFieldErrors(form, ex);
      err.show(ex, rest);
    }
  });

  mount(body, h('div', { class: 'grid two' },
    h('div', null,
      h('div', { class: 'card' }, h('h2', null, 'Saldo'), h('div', { class: 'big-balance' }, fmtGold(t.balance))),
      h('div', { class: 'card wood' }, h('h2', null, 'Belanjakan untuk proyek desa'), form)),
    h('div', { class: 'card' },
      h('h2', null, 'Catatan terbaru'),
      (t.recent && t.recent.length) ? table([
        { label: 'Waktu', render: r => h('span', { class: 'nowrap small-text' }, fmtDateTime(r.createdAtUtc)) },
        { label: 'Keterangan', render: r => h('span', null, reasonLabel(r.reason), r.note ? h('div', { class: 'small-text muted' }, r.note) : null) },
        { label: 'Jumlah', cls: 'num', render: r => signedGold(r.amount) },
        { label: 'Saldo', cls: 'num', render: r => fmtGold(r.balanceAfter) },
      ], t.recent) : empty('Belum ada catatan'))));
}
