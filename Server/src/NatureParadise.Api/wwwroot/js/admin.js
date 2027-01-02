// Admin pages (role === "Admin"). Every endpoint lives under /api/admin and answers 403 for others.
import * as api from './api.js';
import {
  h, mount, loading, note, errorNote, empty, pageHead, stat, table, toast, openDialog, confirmDialog,
  fmtGold, fmtNum, goldSpan, signedGold, fmtDateTime, reasonLabel, field, formError, showFieldErrors, clearFieldErrors,
  setFieldError, busy, hashFor, go, roleBadge, ROLE_LABELS, icon,
} from './ui.js';
import { categoryLabel, getCatalog, rulesBox } from './player.js';
import { muteDialog } from './forum.js';
import { GROUPS, groupOf, isMutation, loadItemIcons, itemIconUrl, gameIconUrl } from './catalog-groups.js';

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
    ['/pengurus/laporan-stream', 'Laporan Stream & Pesan', 'staff', 'chat'],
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
  const importBtn = h('button', { class: 'btn secondary', type: 'button', title: 'Membaca ulang semua harga dari data sheet' }, 'Impor ulang semua dari CSV');
  const body = shell(view, ctx, 'Katalog Harga', 'Harga beli/jual toko dan harga jual per bintang, dikelompokkan per jenis barang.', importBtn);

  importBtn.addEventListener('click', async () => {
    const ok = await confirmDialog('Impor ulang katalog dari CSV?',
      [h('p', null, 'Katalog akan dibaca ulang dari file CSV game.'),
        note('error', h('p', null, h('strong', null, 'Perhatian: '), 'semua perubahan harga manual yang dibuat di sini akan ditimpa. ',
          'Nama, ikon, dan aturan toko tetap. Untuk menambah barang baru saja, pakai tombol "Tambah barang baru".'))],
      { confirmText: 'Ya, impor ulang', danger: true });
    if (!ok) return;
    try {
      const r = await busy(importBtn, () => withReauth(headers => api.post('/api/admin/catalog/import', {}, { headers })), 'Mengimpor…');
      toast(`Impor selesai: ${fmtNum(r.items)} barang, ${fmtNum(r.shopOverrides)} harga toko, ${fmtNum(r.cafeOffers)} menu cafe.`);
      getCatalog(true).catch(() => {});
      ctx.rerender();
    } catch (err) { if (!err.cancelled) toast(err.message, 'error'); }
  });

  let items;
  let icons, pending;
  try {
    [items, icons, pending] = await Promise.all([api.get('/api/admin/catalog'), loadItemIcons(),
      api.get('/api/admin/catalog/pending').catch(() => null)]); // a missing CSV must not hide the catalog
  } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const newItemsBox = pendingItemsBox(pending?.items || [], ctx);
  if (!items.length) { mount(body, empty('Katalog kosong', 'Tekan "Impor ulang dari CSV" untuk membaca data sheet.')); return; }

  // Rows are built once and kept, so unsaved edits survive switching groups.
  const entries = items.map(item => ({ item, group: groupOf(item), mutation: isMutation(item.itemId), row: null }));
  const fallbackOf = (e) => GROUPS.find(g => g.key === e.group).icon;
  const edit = async (e) => {
    const updated = await itemDialog(e.item, icons.has(e.item.itemId), fallbackOf(e));
    if (!updated) return;
    e.item = updated;
    e.row = null;
    drawSection();
  };
  const rowOf = (e) => (e.row ??= catalogRow(e.item, e.mutation, itemIconUrl(icons, e.item), fallbackOf(e), () => edit(e), e.group));
  const counts = Object.fromEntries(GROUPS.map(g => [g.key, entries.filter(e => e.group === g.key && !e.mutation).length]));

  const state = {
    group: GROUPS.some(g => g.key === ctx.query.get('g')) ? ctx.query.get('g') : GROUPS.find(g => counts[g.key])?.key,
    q: ctx.query.get('q') || '',
    mutations: ctx.query.get('mutasi') === '1',
  };
  const syncUrl = () => {
    const p = new URLSearchParams();
    if (state.q) p.set('q', state.q); else p.set('g', state.group);
    if (state.mutations) p.set('mutasi', '1');
    history.replaceState(null, '', '#/admin/katalog?' + p);
  };

  const tiles = h('div', { class: 'cat-groups', role: 'tablist', 'aria-label': 'Kelompok barang' });
  const search = h('input', { type: 'search', value: state.q, placeholder: 'Cari nama atau ID di semua kelompok…', 'aria-label': 'Cari barang' });
  const mutToggle = h('input', { type: 'checkbox', checked: state.mutations });
  const section = h('section', { class: 'cat-section' });

  const drawTiles = () => mount(tiles, GROUPS.filter(g => counts[g.key]).map(g => {
    const active = !state.q && g.key === state.group;
    return h('button', { type: 'button', role: 'tab', class: `cat-tile${active ? ' active' : ''}`, 'aria-selected': String(active),
      onclick: () => { state.group = g.key; state.q = ''; search.value = ''; drawAll(); } },
      h('span', { class: 'cat-tile-ico' }, icon(g.icon, { size: 22 })),
      h('span', { class: 'cat-tile-text' }, h('strong', null, g.label), h('small', null, `${fmtNum(counts[g.key])} barang`)));
  }));

  const drawSection = () => {
    const term = state.q.trim().toLowerCase();
    const list = entries.filter(e => (state.mutations || !e.mutation) &&
      (term ? (e.item.displayName.toLowerCase().includes(term) || (e.item.gameName || '').toLowerCase().includes(term) || e.item.itemId.toLowerCase().includes(term)) : e.group === state.group));
    const group = GROUPS.find(g => g.key === state.group);
    // Star prices exist only where the data sheet has them (sell_prices_by_stars); other tables hide the columns.
    const withStars = list.some(e => hasStarPrices(e.item));
    const mutationCount = entries.filter(e => e.mutation && (term ? true : e.group === state.group)).length;
    mount(section,
      h('div', { class: 'cat-section-head' },
        term
          ? h('div', null, h('h2', null, `Hasil pencarian “${state.q.trim()}”`), h('p', null, 'Dari semua kelompok.'))
          : h('div', { class: 'cat-section-title' }, h('span', { class: 'cat-tile-ico big' }, icon(group.icon, { size: 26 })),
              h('div', null, h('h2', null, group.label), h('p', null, group.hint))),
        h('span', { class: 'badge' }, `${fmtNum(list.length)} ditampilkan`)),
      list.length
        ? h('div', { class: 'table-wrap' }, h('table', { class: `cat-table${withStars ? '' : ' no-stars'}` },
            h('thead', null, h('tr', null,
              h('th', null, 'Barang'), term ? h('th', null, 'Kelompok') : null,
              h('th', { class: 'num' }, 'Beli'), h('th', { class: 'num' }, 'Jual'),
              withStars ? h('th', { class: 'num stars-head', colspan: 5 }, 'Harga jual per bintang (1★–5★)') : null,
              h('th', { class: 'num' }, 'Pasar'), h('th', null, ''))),
            h('tbody', null, list.map(e => {
              const tr = rowOf(e);
              // The group column only exists in search results.
              tr.querySelector('.cat-group-cell')?.remove();
              if (term) tr.children[0].after(h('td', { class: 'cat-group-cell' }, GROUPS.find(g => g.key === e.group).label));
              return tr;
            }))))
        : empty('Tidak ada barang', term ? 'Coba kata kunci lain.' : 'Kelompok ini kosong.'),
      !state.mutations && mutationCount ? h('p', { class: 'muted small-text mt' }, `${fmtNum(mutationCount)} barang mutasi disembunyikan. Centang "Tampilkan mutasi" untuk mengubah harganya.`) : null);
  };

  const drawAll = () => { drawTiles(); drawSection(); syncUrl(); };
  let typing;
  search.addEventListener('input', () => { clearTimeout(typing); typing = setTimeout(() => { state.q = search.value; drawAll(); }, 150); });
  mutToggle.addEventListener('change', () => { state.mutations = mutToggle.checked; drawAll(); });

  mount(body,
    newItemsBox,
    tiles,
    h('div', { class: 'cat-toolbar' },
      h('label', { class: 'cat-search' }, icon('search', { size: 18 }), search),
      h('label', { class: 'check' }, mutToggle, 'Tampilkan mutasi'),
      h('details', { class: 'cat-help' }, h('summary', null, 'Cara mengubah harga'),
        h('p', null, 'Ubah angka lalu tekan ', h('strong', null, 'Simpan'), ' di baris itu. Kolom harga bintang hanya muncul untuk barang yang punya harga bintang di data sheet (Items.csv); barang lain memakai harga jual. Barang mutasi dijual 3× harga barang asalnya. Harga acuan dan batas min/maks pasar dihitung server.'))),
    section);
  drawAll();
}

const hasStarPrices = (item) => Array.isArray(item.sellPricesByStars) && item.sellPricesByStars.length === 5;

function catalogRow(item, mutation = false, picture = null, fallbackIcon = 'folder', onEdit = null, groupKey = '') {
  const starsArr = hasStarPrices(item) ? item.sellPricesByStars : null;
  const buy = numInput('buyPrice', item.buyPrice, { min: 0, 'aria-label': `Harga beli ${item.displayName}` });
  const sell = numInput('sellPrice', item.sellPrice, { min: 0, 'aria-label': `Harga jual ${item.displayName}` });
  const starInputs = !starsArr ? [] : [0, 1, 2, 3, 4].map(i => numInput(`star${i + 1}`, starsArr ? starsArr[i] : '', { min: 0, class: 'star', 'aria-label': `Harga ${i + 1} bintang ${item.displayName}`, placeholder: '—' }));
  const saveBtn = h('button', { class: 'btn small', type: 'button', disabled: true }, 'Simpan');
  const refCell = h('td', { class: 'num small-text' });
  const drawRef = (it) => mount(refCell,
    it.tradeable ? [fmtGold(it.referencePrice), h('br'), h('span', { class: 'muted' }, `${fmtNum(it.minPrice)}–${fmtNum(it.maxPrice)}`)] : h('span', { class: 'badge gray' }, 'Tidak diperdagangkan'));
  drawRef(item);

  const all = [buy, sell, ...starInputs];
  const tr = h('tr', null,
    h('td', { class: 'cat-name' }, h('button', { type: 'button', class: 'cat-item', title: 'Atur nama, ikon, dan toko', onclick: () => onEdit?.() },
      h('span', { class: `cat-thumb${picture ? '' : ' none'}${mutation ? ' mut' : ''}`, title: picture ? null : 'Belum ada ikon di game' },
        picture ? h('img', { src: picture, alt: '', loading: 'lazy', width: 40, height: 40 }) : icon(fallbackIcon, { size: 20 }),
        h('span', { class: 'cat-edit-dot', 'aria-hidden': 'true' }, icon('gear', { size: 12 }))),
      h('span', { class: 'cat-item-text' },
        h('strong', null, item.displayName), mutation ? h('span', { class: 'badge blue' }, 'Mutasi') : null,
        h('small', { class: 'muted' }, item.itemId),
        itemFlags(item)))),
    h('td', { class: 'num' }, buy), h('td', { class: 'num' }, sell),
    starsArr
      ? starInputs.map(s => h('td', { class: 'num star-cell' }, s))
      : h('td', { class: 'star-cell star-none', colspan: 5 },
          mutation ? `3× harga ${item.displayName.replace(/\s*mutasi$/i, '')}` : groupKey === 'hewan' ? 'Tidak pakai bintang' : 'Tanpa harga bintang'),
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
    let starPrices = null;
    if (starInputs.length) {
      // Items with star prices in the sheet keep all five; there is no field to remove them.
      const missing = starInputs.filter(i => i.value.trim() === '');
      if (missing.length) { missing.forEach(i => i.classList.add('invalid')); toast('Isi kelima harga bintang.', 'error'); return; }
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

/** Items exported from Unity into the data sheet that the catalog does not have yet. */
function pendingItemsBox(list, ctx) {
  if (!list.length) return null;
  const shown = list.slice(0, 12);
  const addBtn = h('button', { class: 'btn', type: 'button' }, icon('sprout', { size: 18 }), ` Tambah ${fmtNum(list.length)} barang baru`);
  addBtn.addEventListener('click', async () => {
    try {
      const r = await busy(addBtn, () => api.post('/api/admin/catalog/add-new', {}), 'Menambahkan…');
      toast(r.added.length ? `${fmtNum(r.added.length)} barang baru masuk katalog. Harga barang lain tidak berubah.` : 'Tidak ada barang baru.');
      getCatalog(true).catch(() => {});
      ctx.rerender();
    } catch (err) { toast(err.message, 'error'); }
  });
  return h('section', { class: 'cat-new', role: 'status' },
    h('span', { class: 'cat-new-ico', 'aria-hidden': 'true' }, icon('sprout', { size: 26 })),
    h('div', { class: 'cat-new-text' },
      h('strong', null, `${fmtNum(list.length)} barang baru di data sheet belum masuk katalog`),
      h('p', null, 'Tim menambahkannya di Unity dan mengekspor Items.csv. Tambahkan supaya harganya bisa diatur di sini dan barangnya bisa dijual di Pasar Online. Harga barang lain tidak berubah.'),
      h('div', { class: 'cat-new-list' },
        shown.map(i => h('span', { class: 'cat-new-chip', title: `${i.itemId} · beli ${fmtNum(i.buyPrice)} G · jual ${fmtNum(i.sellPrice)} G` },
          h('strong', null, i.displayName || i.itemId), ' ', h('small', null, GROUPS.find(g => g.key === groupOf(i))?.label || categoryLabel(i.category)))),
        list.length > shown.length ? h('span', { class: 'cat-new-chip more' }, `+${fmtNum(list.length - shown.length)} lainnya`) : null)),
    h('div', { class: 'cat-new-action' }, addBtn));
}

/** Small badges for what the admin changed, shown under the item name. */
function itemFlags(item) {
  const changed = [item.nameOverride && 'nama', item.descriptionOverride && 'deskripsi', item.iconVersion > 0 && 'ikon'].filter(Boolean);
  const flags = [
    item.shopHidden ? h('span', { class: 'badge red' }, 'Tidak dijual') : null,
    item.shopDailyLimit > 0 ? h('span', { class: 'badge gold', title: 'Batas beli per pemain per hari' }, `${fmtNum(item.shopDailyLimit)}/hari`) : null,
    changed.length ? h('span', { class: 'badge green', title: `Diubah di panel: ${changed.join(', ')}` }, 'Diubah') : null,
  ].filter(Boolean);
  return flags.length ? h('span', { class: 'cat-flags' }, flags) : null;
}

const ICON_SIZE = 128;

/** Draws any picture the browser can open onto a transparent 128×128 PNG, keeping its shape. */
async function toIconPng(file) {
  const bitmap = await createImageBitmap(file);
  const canvas = Object.assign(document.createElement('canvas'), { width: ICON_SIZE, height: ICON_SIZE });
  const scale = Math.min(ICON_SIZE / bitmap.width, ICON_SIZE / bitmap.height);
  const w = Math.round(bitmap.width * scale), hgt = Math.round(bitmap.height * scale);
  const g = canvas.getContext('2d');
  g.imageSmoothingQuality = 'high';
  g.drawImage(bitmap, Math.round((ICON_SIZE - w) / 2), Math.round((ICON_SIZE - hgt) / 2), w, hgt);
  bitmap.close?.();
  return new Promise((resolve, reject) => canvas.toBlob(b => (b ? resolve(b) : reject(new Error('Gambar tidak bisa dibaca.'))), 'image/png'));
}

/** Name, description, icon and shop rules of one item. Resolves with the saved item, or undefined when cancelled. */
function itemDialog(item, hasGameIcon, fallbackIcon) {
  const gameIcon = hasGameIcon ? gameIconUrl(item.itemId) : null;
  let pendingIcon = null;   // Blob to upload
  let resetIcon = false;    // go back to the game's icon
  const currentUrl = () => pendingIcon ? URL.createObjectURL(pendingIcon)
    : !resetIcon && item.iconVersion > 0 ? `/api/catalog/${encodeURIComponent(item.itemId)}/icon?v=${item.iconVersion}` : gameIcon;

  const preview = h('div', { class: 'item-preview' });
  const iconNote = h('p', { class: 'hint' });
  const fileInput = h('input', { type: 'file', accept: 'image/png,image/jpeg,image/webp', hidden: true });
  const pickBtn = h('button', { type: 'button', class: 'btn small secondary' }, icon('image', { size: 16 }), ' Ganti ikon…');
  const resetBtn = h('button', { type: 'button', class: 'btn small secondary' }, 'Pakai ikon game');
  const drawIcon = () => {
    const url = currentUrl();
    mount(preview, url ? h('img', { src: url, alt: `Ikon ${item.displayName}`, width: 96, height: 96 }) : icon(fallbackIcon, { size: 44 }));
    preview.classList.toggle('none', !url);
    resetBtn.hidden = !(pendingIcon || (item.iconVersion > 0 && !resetIcon));
    iconNote.textContent = pendingIcon ? 'Ikon baru disimpan saat kamu menekan Simpan.'
      : resetIcon ? 'Ikon kembali ke ikon bawaan game saat kamu menekan Simpan.'
      : item.iconVersion > 0 ? 'Memakai ikon yang diunggah pengurus.'
      : hasGameIcon ? 'Memakai ikon bawaan game.' : 'Barang ini belum punya ikon di game. Unggah ikon untuk mengisinya.';
  };
  pickBtn.addEventListener('click', () => fileInput.click());
  fileInput.addEventListener('change', async () => {
    const file = fileInput.files?.[0];
    fileInput.value = '';
    if (!file) return;
    if (file.size > 5 * 1024 * 1024) { toast('Gambar maksimal 5 MB.', 'error'); return; }
    try { pendingIcon = await toIconPng(file); resetIcon = false; drawIcon(); }
    catch { toast('Gambar tidak bisa dibaca. Pakai PNG, JPG, atau WebP.', 'error'); }
  });
  resetBtn.addEventListener('click', () => { pendingIcon = null; resetIcon = item.iconVersion > 0; drawIcon(); });
  drawIcon();

  const name = h('input', { type: 'text', name: 'name', maxlength: 60, value: item.nameOverride || '', placeholder: item.gameName || item.displayName });
  const description = h('textarea', { name: 'description', maxlength: 500, rows: 3, placeholder: 'Kosongkan untuk memakai deskripsi dari game.' }, item.descriptionOverride || '');
  const forSale = h('input', { type: 'checkbox', checked: !item.shopHidden });
  const limit = h('input', { type: 'number', name: 'shopDailyLimit', min: 0, max: 9999, step: 1, value: item.shopDailyLimit || 0 });
  const errors = formError();
  const form = h('div', { class: 'item-form' },
    h('div', { class: 'item-icon-box' }, preview,
      h('div', null, h('div', { class: 'btn-row' }, pickBtn, resetBtn), iconNote, fileInput)),
    field('Nama di game', name, `Kosongkan untuk memakai nama dari game: “${item.gameName || item.displayName}”.`),
    field('Deskripsi di game', description, 'Muncul di detail barang di toko dan tas.'),
    h('fieldset', { class: 'item-shop' }, h('legend', null, 'Toko di game'),
      h('label', { class: 'check' }, forSale, 'Dijual di toko'),
      field('Batas beli per pemain per hari', limit, '0 = tanpa batas. Hitungan mulai lagi tiap tengah malam WIB.')),
    note('info', h('p', null, 'Perubahan sampai ke pemain dalam ±1 menit, atau saat mereka membuka toko.')),
    errors.el);

  return openDialog(`Atur barang — ${item.displayName}`, (close) => {
    const saveBtn = h('button', { class: 'btn', type: 'button' }, 'Simpan');
    saveBtn.addEventListener('click', async () => {
      errors.hide();
      clearFieldErrors(form);
      const limitValue = limit.value.trim() === '' ? 0 : Number(limit.value);
      if (!Number.isInteger(limitValue) || limitValue < 0 || limitValue > 9999) {
        setFieldError(form, 'shopDailyLimit', 'Isi bilangan bulat 0–9999.');
        return;
      }
      try {
        const saved = await busy(saveBtn, async () => {
          let result = await api.put(`/api/admin/catalog/${encodeURIComponent(item.itemId)}/details`, {
            name: name.value, description: description.value, shopHidden: !forSale.checked, shopDailyLimit: limitValue,
          });
          if (pendingIcon) {
            const data = new FormData();
            data.append('icon', pendingIcon, `${item.itemId}.png`);
            result = await api.api('PUT', `/api/admin/catalog/${encodeURIComponent(item.itemId)}/icon`, data);
          } else if (resetIcon) {
            result = await api.del(`/api/admin/catalog/${encodeURIComponent(item.itemId)}/icon`);
          }
          return result;
        }, 'Menyimpan…');
        toast(`${saved.displayName} disimpan.`);
        getCatalog(true).catch(() => {});
        close(saved);
      } catch (err) {
        const leftover = showFieldErrors(form, err);
        errors.show(err, leftover || []);
      }
    });
    return {
      body: form,
      actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), saveBtn],
    };
  });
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
