// Player pages: Beranda, Pasar, Barang Saya, Kotak Surat, Riwayat, Kas Desa.
import * as api from './api.js';
import {
  h, mount, clear, loading, note, errorNote, empty, pageHead, stat, table, toast, openDialog, confirmDialog, alertDialog,
  fmtGold, fmtNum, goldSpan, signedGold, fmtDateTime, fmtRemaining, stars, reasonLabel, listingStatusBadge, mailSourceBadge,
  busy, hashFor, go, ROLE_LABELS, fmtRelative, toDate, mailHowTo,
} from './ui.js';
import { twoFactorCard } from './portal.js';
import { loadItemIcons, itemIconUrl } from './catalog-groups.js';

const PAGE_SIZE = 30;

// ---------- Shared data ----------
let catalogPromise = null;
export function getCatalog(force = false) {
  if (!catalogPromise || force) {
    catalogPromise = api.get('/api/catalog', { auth: false }).catch((e) => { catalogPromise = null; throw e; });
  }
  return catalogPromise;
}

const CATEGORY_LABELS = {
  crop: 'Hasil panen', crops: 'Hasil panen', seed: 'Benih', seeds: 'Benih', fish: 'Ikan', food: 'Makanan', dish: 'Masakan',
  animal: 'Hasil ternak', animal_product: 'Hasil ternak', animalproduct: 'Hasil ternak', bait: 'Umpan', general: 'Umum', product: 'Produk olahan', artisan: 'Produk olahan', fruit: 'Buah',
  flower: 'Bunga', mineral: 'Mineral', ore: 'Bijih', resource: 'Bahan', material: 'Bahan', tool: 'Alat', forage: 'Hasil hutan',
  misc: 'Lain-lain', other: 'Lain-lain',
};
export function categoryLabel(c) {
  if (!c) return 'Lain-lain';
  return CATEGORY_LABELS[c.toLowerCase().replace(/\s+/g, '_')] || c;
}

const fetchWalletSafe = () => api.isLoggedIn() ? api.get('/api/wallet').catch(() => null) : Promise.resolve(null);

// ======================================================================
// Beranda
// ======================================================================
export async function home(view, ctx) {
  if (!api.isLoggedIn()) return landing(view);
  const acc = api.getAccount();

  let wallet, mine, mail, history;
  try {
    [wallet, mine, mail, history] = await Promise.all([
      api.get('/api/wallet'),
      api.get('/api/market/listings/mine'),
      api.get('/api/mailbox'),
      api.get('/api/wallet/history?limit=8'),
    ]);
  } catch (err) {
    mount(view, pageHead(`Halo, ${acc.username}!`), errorNote(err, ctx.rerender));
    return;
  }
  const active = (mine || []).filter(l => l.status === 'Active').length;
  const mailCount = (mail || []).length;
  const mailQty = (mail || []).reduce((s, m) => s + (m.quantity || 0), 0);

  mount(view,
    pageHead(`Halo, ${acc.username}!`, 'Selamat datang kembali di Portal Desa Nature Paradise.',
      h('a', { class: 'btn', href: '#/pasar' }, 'Belanja di Pasar')),
    api.isStaff() ? h('div', { class: 'admin-banner' }, `Anda masuk sebagai ${ROLE_LABELS[acc.role] || acc.role}.`, h('a', { class: 'btn small light', href: api.isAdmin() ? '#/admin' : '#/pengurus/laporan' }, 'Buka panel pengurus')) : null,
    acc.twoFactorSetupRequired ? note('error', h('p', null, h('strong', null, 'Atur verifikasi 2 langkah. '), `Akun Anda berperan ${ROLE_LABELS[acc.accountRole] || acc.accountRole}, tetapi akses pengurus baru aktif setelah verifikasi 2 langkah diatur. `, h('a', { href: '#/akun' , onclick: (e) => { e.preventDefault(); document.getElementById('keamanan')?.scrollIntoView({ behavior: 'smooth' }); } }, 'Atur sekarang'))) : null,
    h('div', { class: 'grid stats' },
      stat('Saldo Gold', fmtGold(wallet.balance), { cls: 'gold', hint: 'Dompet akun Anda', href: '#/riwayat' }),
      stat('Kas Desa', fmtGold(wallet.treasury), { hint: 'Dari pajak pasar, untuk proyek desa', href: '#/kas-desa' }),
      stat('Barang dijual', fmtNum(active), { hint: active ? 'Sedang tayang di pasar' : 'Jual dari tas di halaman Barang Saya', href: '#/barang-saya' }),
      stat('Kotak Surat', fmtNum(mailCount), { hint: mailCount ? `${fmtNum(mailQty)} barang menunggu diambil di game` : 'Kosong', href: '#/kotak-surat', cls: mailCount ? 'gold' : '' })),
    mailCount ? note('game', h('div', null, h('p', null, h('strong', null, `Ada ${fmtNum(mailCount)} kiriman di Kotak Surat.`)), mailHowTo())) : null,
    h('div', { class: 'card' },
      h('div', { class: 'card-head' }, h('h2', null, 'Riwayat dompet terbaru'), h('a', { href: '#/riwayat' }, 'Lihat semua')),
      (history && history.length) ? walletTable(history, { compact: true }) : empty('Belum ada transaksi', 'Mainkan game untuk mulai mengumpulkan Gold.')),
    twoFactorCard(ctx),
  );
}

function landing(view) {
  mount(view,
    h('section', { class: 'hero' },
      h('h1', null, 'Selamat datang di Portal Desa'),
      h('p', null, 'Belanja hasil panen pemain lain di Pasar Online, pantau dompet dan Kotak Surat, dan lihat bagaimana Kas Desa membangun kembali desa kita.'),
      h('div', { class: 'actions' },
        h('a', { class: 'btn light', href: '#/masuk' }, 'Masuk'),
        h('a', { class: 'btn gold', href: '#/daftar' }, 'Daftar akun baru'),
        h('a', { class: 'btn outline-light', href: '#/pasar' }, 'Lihat Pasar'))),
    h('div', { class: 'grid two' },
      h('div', { class: 'card' }, h('h2', null, 'Pasar Online'),
        h('p', null, 'Jelajahi barang yang dijual pemain lain, bandingkan harga, lalu beli. Barang yang dibeli dikirim ke Kotak Surat dan diambil di dalam game.'),
        h('a', { class: 'btn secondary', href: '#/pasar' }, 'Ke Pasar')),
      h('div', { class: 'card' }, h('h2', null, 'Kas Desa'),
        h('p', null, 'Sebagian dari setiap penjualan masuk ke Kas Desa untuk membiayai proyek bersama. Lihat saldo dan aturan pasarnya.'),
        h('a', { class: 'btn secondary', href: '#/kas-desa' }, 'Lihat Kas Desa')),
      h('div', { class: 'card' }, h('h2', null, 'Satu akun'),
        h('p', null, 'Akun web sama dengan akun di dalam game. Daftar di sini atau di game — keduanya bisa dipakai di mana saja.'))));
}

// ======================================================================
// Pasar
// ======================================================================
export async function market(view, ctx) {
  const q = ctx.query;
  const filters = {
    q: q.get('q') || '',
    category: q.get('category') || '',
    itemId: q.get('itemId') || '',
    sort: ['price_asc', 'price_desc', 'newest'].includes(q.get('sort')) ? q.get('sort') : 'newest',
    page: Math.max(0, parseInt(q.get('page') || '0', 10) || 0),
  };
  const tab = q.get('tab') === 'harga' ? 'harga' : 'jualan';

  const tabs = h('div', { class: 'tabs', role: 'tablist' },
    h('a', { href: hashFor('/pasar', { ...filters, page: '' }), class: tab === 'jualan' ? 'active' : '', role: 'tab' }, 'Daftar Jualan'),
    h('a', { href: hashFor('/pasar', { tab: 'harga' }), class: tab === 'harga' ? 'active' : '', role: 'tab' }, 'Harga Pasar'));

  const head = pageHead('Pasar Online', 'Barang dari pemain lain. Barang yang dibeli dikirim ke Kotak Surat Anda.');
  const body = h('div', null, loading());
  mount(view, head,
    api.isLoggedIn() ? null : note('info', h('p', null, 'Anda bisa melihat-lihat tanpa akun. ', h('a', { href: '#/masuk?next=' + encodeURIComponent(location.hash.slice(1)) }, 'Masuk'), ' untuk membeli.')),
    h('div', { class: 'market-bar' }, tabs, api.isLoggedIn() ? h('a', { class: 'btn', href: '#/barang-saya' }, '+ Jual barangku') : null), body);

  if (tab === 'harga') return marketPrices(body, ctx);
  return marketListings(body, ctx, filters);
}

async function marketListings(body, ctx, filters) {
  const params = new URLSearchParams();
  for (const k of ['q', 'category', 'itemId', 'sort']) if (filters[k]) params.set(k, filters[k]);
  params.set('page', String(filters.page));

  let catalog, listings, wallet;
  try {
    [catalog, listings, wallet] = await Promise.all([
      getCatalog().catch(() => ({ items: [] })),
      api.get('/api/market/listings?' + params, { auth: 'optional' }),
      fetchWalletSafe(),
    ]);
  } catch (err) {
    mount(body, errorNote(err, ctx.rerender));
    return;
  }
  if (!ctx.alive()) return;

  const items = catalog.items || [];
  const categories = [...new Set(items.filter(i => i.tradeable).map(i => i.category).filter(Boolean))]
    .sort((a, b) => categoryLabel(a).localeCompare(categoryLabel(b), 'id'));
  const itemName = (id) => items.find(i => i.itemId === id)?.displayName || id;

  // Filter form
  const qInput = h('input', { type: 'search', name: 'q', value: filters.q, placeholder: 'Cari nama barang…' });
  const catSelect = h('select', { name: 'category' },
    h('option', { value: '' }, 'Semua kategori'),
    categories.map(c => h('option', { value: c, selected: c === filters.category ? true : null }, categoryLabel(c))));
  catSelect.value = filters.category;
  const sortSelect = h('select', { name: 'sort' },
    h('option', { value: 'newest' }, 'Terbaru'),
    h('option', { value: 'price_asc' }, 'Harga termurah'),
    h('option', { value: 'price_desc' }, 'Harga termahal'));
  sortSelect.value = filters.sort;
  const apply = (extra = {}) => go('/pasar', { q: qInput.value.trim(), category: catSelect.value, itemId: filters.itemId, sort: sortSelect.value === 'newest' ? '' : sortSelect.value, ...extra });
  const form = h('form', { class: 'toolbar', role: 'search' },
    h('div', { class: 'field wide' }, h('label', { for: 'mq' }, 'Cari'), Object.assign(qInput, { id: 'mq' })),
    h('div', { class: 'field' }, h('label', { for: 'mc' }, 'Kategori'), Object.assign(catSelect, { id: 'mc' })),
    h('div', { class: 'field' }, h('label', { for: 'ms' }, 'Urutkan'), Object.assign(sortSelect, { id: 'ms' })),
    h('button', { class: 'btn', type: 'submit' }, 'Cari'));
  form.addEventListener('submit', (e) => { e.preventDefault(); apply(); });
  catSelect.addEventListener('change', () => apply());
  sortSelect.addEventListener('change', () => apply());

  const chips = filters.itemId ? h('div', { class: 'chips' },
    h('span', { class: 'chip' }, `Barang: ${itemName(filters.itemId)}`,
      h('button', { type: 'button', 'aria-label': 'Hapus filter barang', onclick: () => apply({ itemId: '' }) }, '×'))) : null;

  let grid;
  if (!listings.length) {
    const filtered = filters.q || filters.category || filters.itemId;
    grid = empty(filters.page > 0 ? 'Tidak ada halaman berikutnya' : (filtered ? 'Tidak ada barang yang cocok' : 'Pasar masih sepi'),
      filtered ? 'Coba kata kunci atau kategori lain.' : 'Belum ada pemain yang memasang barang. Pasang barangmu sendiri dari dalam game!',
      filters.page > 0 ? h('a', { class: 'btn secondary', href: hashFor('/pasar', { ...filters, page: filters.page - 1 || '' }) }, 'Halaman sebelumnya') : null);
  } else {
    grid = h('div', { class: 'grid listings' }, listings.map(l => listingCard(l, wallet, ctx)));
  }

  const pager = (filters.page > 0 || listings.length >= PAGE_SIZE) && listings.length ? h('div', { class: 'pager' },
    h('a', { class: 'btn secondary small', href: hashFor('/pasar', { ...filters, sort: filters.sort === 'newest' ? '' : filters.sort, page: filters.page - 1 || '' }), 'aria-disabled': filters.page === 0 ? 'true' : null, style: filters.page === 0 ? 'visibility:hidden' : null }, '‹ Sebelumnya'),
    h('span', null, `Halaman ${filters.page + 1}`),
    h('a', { class: 'btn secondary small', href: hashFor('/pasar', { ...filters, sort: filters.sort === 'newest' ? '' : filters.sort, page: filters.page + 1 }), style: listings.length < PAGE_SIZE ? 'visibility:hidden' : null }, 'Berikutnya ›')) : null;

  mount(body,
    wallet ? h('p', { class: 'muted' }, 'Saldo Anda: ', goldSpan(wallet.balance)) : null,
    form, chips, grid, pager);
}

function listingCard(l, wallet, ctx) {
  const pct = l.quantity ? Math.round((l.remaining / l.quantity) * 100) : 0;
  let action;
  if (l.mine) action = h('span', { class: 'badge green' }, 'Jualan Anda');
  else if (!api.isLoggedIn()) action = h('a', { class: 'btn small secondary', href: '#/masuk?next=' + encodeURIComponent(location.hash.slice(1)) }, 'Masuk untuk beli');
  else action = h('button', { class: 'btn small', type: 'button', onclick: () => buyDialog(l, wallet, ctx) }, 'Beli');

  return h('article', { class: `listing ${l.mine ? 'mine' : ''}` },
    h('div', { class: 'listing-top' },
      h('div', null, h('h3', null, l.itemName || l.itemId), h('span', { class: 'badge' }, categoryLabel(l.category))),
      stars(l.quality)),
    h('div', { class: 'price' }, fmtGold(l.unitPrice), h('small', null, ' / buah')),
    h('div', { class: 'meta' }, `Sisa ${fmtNum(l.remaining)} dari ${fmtNum(l.quantity)}`),
    h('div', { class: 'progress', 'aria-hidden': 'true' }, h('span', { style: `width:${pct}%` })),
    h('div', { class: 'meta' }, 'Penjual: ', h('strong', null, l.sellerName), ' · Berakhir ', fmtRemaining(l.expiresAtUtc)),
    h('div', { class: 'foot' }, h('small', null, fmtDateTime(l.createdAtUtc)), action));
}

function buyDialog(l, wallet, ctx) {
  const max = Math.max(1, l.remaining);
  const affordable = wallet ? Math.max(0, Math.min(max, Math.floor(wallet.balance / Math.max(1, l.unitPrice)))) : max;
  const qty = h('input', { type: 'number', name: 'quantity', min: 1, max, step: 1, value: Math.min(1, max), inputmode: 'numeric', 'aria-label': 'Jumlah' });
  const totalEl = h('dd', { class: 'total' });
  const afterEl = h('dd');
  const errEl = h('div', { class: 'note error', hidden: true, role: 'alert' });
  let confirmBtn;

  const readQty = () => {
    const n = parseInt(qty.value, 10);
    return Number.isFinite(n) ? n : 0;
  };
  const update = () => {
    const n = readQty();
    const valid = n >= 1 && n <= max;
    totalEl.textContent = valid ? fmtGold(n * l.unitPrice) : '—';
    if (wallet) {
      const after = wallet.balance - n * l.unitPrice;
      afterEl.textContent = valid ? fmtGold(after) : '—';
      afterEl.className = after < 0 ? 'amt-minus' : '';
    }
    if (confirmBtn) confirmBtn.disabled = !valid || (wallet && wallet.balance < n * l.unitPrice);
    qty.classList.toggle('invalid', !valid);
  };
  const step = (d) => { qty.value = String(Math.min(max, Math.max(1, readQty() + d))); update(); };
  qty.addEventListener('input', update);

  return openDialog(`Beli ${l.itemName}`, (close) => {
    confirmBtn = h('button', { class: 'btn', type: 'button', onclick: async () => {
      const n = readQty();
      if (n < 1 || n > max) return;
      errEl.hidden = true;
      try {
        const res = await busy(confirmBtn, () => api.post(`/api/market/listings/${l.id}/buy`, { quantity: n }), 'Membeli…');
        close(res);
      } catch (err) {
        mount(errEl, h('div', null, h('p', null, err.message)));
        errEl.hidden = false;
        if (['listing_gone', 'listing_closed', 'not_enough_stock', 'listing_not_found'].includes(err.code)) ctx.rerender();
      }
    } }, 'Beli sekarang');
    update();
    return {
      body: [
        h('p', null, h('strong', null, l.itemName), ' ', stars(l.quality), h('br'), h('small', null, `dari ${l.sellerName} · tersedia ${fmtNum(l.remaining)}`)),
        h('div', { class: 'field' },
          h('label', { for: qty.id = 'buyQty' }, `Jumlah (1–${fmtNum(max)})`),
          h('div', { class: 'qty-row' },
            h('button', { class: 'btn secondary small', type: 'button', onclick: () => step(-1), 'aria-label': 'Kurangi' }, '−'),
            qty,
            h('button', { class: 'btn secondary small', type: 'button', onclick: () => step(1), 'aria-label': 'Tambah' }, '+'),
            h('button', { class: 'btn ghost small', type: 'button', onclick: () => { qty.value = String(affordable || 1); update(); } }, 'Maks'))),
        h('dl', { class: 'summary' },
          h('dt', null, 'Harga satuan'), h('dd', null, fmtGold(l.unitPrice)),
          h('dt', null, 'Total'), totalEl,
          wallet ? [h('dt', null, 'Saldo Anda'), h('dd', null, fmtGold(wallet.balance)), h('dt', null, 'Saldo setelah beli'), afterEl] : null),
        note('game', h('div', null, h('p', null, 'Setelah dibeli, barang masuk ke ', h('strong', null, 'Kotak Surat'), ', bukan langsung ke tas.'), mailHowTo({ link: false }))),
        errEl,
      ],
      actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), confirmBtn],
    };
  }).then(async (res) => {
    if (!res) return;
    toast(`Berhasil membeli ${res.quantity} × ${l.itemName}.`);
    window.dispatchEvent(new Event('np:mail'));
    await alertDialog('Pembelian berhasil', [
      h('p', null, `Anda membeli ${fmtNum(res.quantity)} × ${l.itemName} seharga `, goldSpan(res.total), '.'),
      h('p', null, 'Saldo sekarang: ', goldSpan(res.balance)),
      note('game', h('div', null, h('p', null, 'Barang sudah ada di ', h('strong', null, 'Kotak Surat'), '.'), mailHowTo())),
    ]);
    ctx.rerender();
  });
}

async function marketPrices(body, ctx) {
  let catalog, prices;
  try {
    [catalog, prices] = await Promise.all([getCatalog().catch(() => ({ items: [] })), api.get('/api/market/prices', { auth: false })]);
  } catch (err) {
    mount(body, errorNote(err, ctx.rerender));
    return;
  }
  const items = new Map((catalog.items || []).map(i => [i.itemId, i]));
  const rows = (prices || []).map(p => ({ ...p, item: items.get(p.itemId) }))
    .sort((a, b) => (a.item?.displayName || a.itemId).localeCompare(b.item?.displayName || b.itemId, 'id'));

  const search = h('input', { type: 'search', placeholder: 'Saring nama barang…', id: 'pq' });
  const holder = h('div');
  const draw = () => {
    const term = search.value.trim().toLowerCase();
    const list = term ? rows.filter(r => (r.item?.displayName || r.itemId).toLowerCase().includes(term)) : rows;
    if (!rows.length) return mount(holder, empty('Belum ada data harga', 'Harga muncul setelah ada barang dipasang atau terjual di pasar (7 hari terakhir).'));
    if (!list.length) return mount(holder, empty('Tidak ada barang yang cocok'));
    mount(holder, table([
      { label: 'Barang', render: r => h('a', { href: hashFor('/pasar', { itemId: r.itemId }) }, r.item?.displayName || r.itemId) },
      { label: 'Kategori', render: r => categoryLabel(r.item?.category) },
      { label: 'Termurah sekarang', cls: 'num', render: r => r.lowestActive != null ? goldSpan(r.lowestActive) : '—' },
      { label: 'Transaksi terakhir', cls: 'num', render: r => r.lastTrade != null ? fmtGold(r.lastTrade) : '—' },
      { label: 'Rata-rata 7 hari', cls: 'num', render: r => r.average7d != null ? fmtGold(r.average7d) : '—' },
      { label: 'Harga acuan', cls: 'num', render: r => r.item?.referencePrice != null ? fmtGold(r.item.referencePrice) : '—' },
      { label: 'Jualan aktif', cls: 'num', render: r => fmtNum(r.activeListings) },
    ], list));
  };
  search.addEventListener('input', draw);
  draw();
  mount(body,
    h('p', { class: 'muted' }, 'Ringkasan harga per barang: harga termurah yang sedang tayang, transaksi terakhir, dan rata-rata 7 hari terakhir. Klik nama barang untuk melihat jualannya.'),
    h('div', { class: 'toolbar' }, h('div', { class: 'field wide' }, h('label', { for: 'pq' }, 'Saring'), search)),
    holder);
}

// ======================================================================
// Barang Saya
// ======================================================================
export async function myListings(view, ctx) {
  let mine, settings, trades;
  try {
    [mine, settings, trades] = await Promise.all([
      api.get('/api/market/listings/mine'),
      api.get('/api/economy/settings', { auth: false }).catch(() => null),
      api.get('/api/market/trades/mine').catch(() => []),
    ]);
  } catch (err) {
    mount(view, pageHead('Barang Saya'), errorNote(err, ctx.rerender));
    return;
  }
  const active = mine.filter(l => l.status === 'Active');
  const closed = mine.filter(l => l.status !== 'Active');

  const cancel = async (l, btn) => {
    const ok = await confirmDialog('Batalkan jualan?',
      [h('p', null, `Jualan ${l.itemName} (sisa ${fmtNum(l.remaining)}) akan ditarik dari pasar.`),
        h('p', null, 'Barang yang belum terjual dikirim ke Kotak Surat, lalu diambil di game (Pasar Online → Kotak Surat → Ambil ke tas). Biaya pasang tidak dikembalikan.')],
      { confirmText: 'Ya, batalkan', danger: true });
    if (!ok) return;
    try {
      await busy(btn, () => api.post(`/api/market/listings/${l.id}/cancel`, {}), 'Membatalkan…');
      toast('Jualan dibatalkan. Sisa barang dikirim ke Kotak Surat.');
      window.dispatchEvent(new Event('np:mail'));
      ctx.rerender();
    } catch (err) {
      toast(err.message, 'error');
      if (err.status === 409 || err.status === 404) ctx.rerender();
    }
  };

  // What happened to the gold and the unsold items of one listing.
  const outcome = (l) => {
    const unsold = l.quantity - l.sold;
    const costs = h('small', { class: 'muted' }, `Pajak ${fmtGold(l.taxPaid)} · biaya pasang ${fmtGold(l.feePaid)}`,
      l.buyers?.length ? ` · pembeli: ${l.buyers.join(', ')}` : '');
    const money = l.sold > 0
      ? h('div', { class: 'money-in' }, h('span', { class: 'money-check', 'aria-hidden': 'true' }, '✓'),
        h('span', null, h('strong', null, `+${fmtGold(l.earned)}`), ' sudah masuk ke dompet'))
      : null;
    if (l.status === 'Active') {
      return h('div', { class: 'outcome' }, money || h('span', { class: 'muted' }, 'Belum ada yang membeli'), l.sold > 0 ? costs : null);
    }
    const back = unsold > 0 ? h('div', { class: 'mail-back' }, `📦 Sisa ${fmtNum(unsold)} dikirim ke Kotak Surat`) : null;
    return h('div', { class: 'outcome' },
      money || h('span', { class: 'muted' }, 'Tidak ada yang terjual'),
      back, l.sold > 0 ? costs : null);
  };

  const cols = (withAction) => [
    { label: 'Barang', render: l => h('span', null, h('strong', null, l.itemName || l.itemId)) },
    { label: 'Kualitas', render: l => stars(l.quality) },
    { label: 'Terjual', cls: 'num', render: l => `${fmtNum(l.sold)} / ${fmtNum(l.quantity)}` },
    { label: 'Harga satuan', cls: 'num', render: l => goldSpan(l.unitPrice) },
    { label: 'Status', render: l => listingStatusBadge(l.status) },
    { label: 'Uang masuk', render: outcome },
    { label: withAction ? 'Berakhir' : 'Selesai', render: l => withAction ? h('span', { title: fmtDateTime(l.expiresAtUtc) }, fmtRemaining(l.expiresAtUtc)) : fmtDateTime(l.closedAtUtc || l.createdAtUtc) },
    withAction ? { label: '', cls: 'actions', render: l => {
      const b = h('button', { class: 'btn small danger', type: 'button' }, 'Batalkan');
      b.addEventListener('click', () => cancel(l, b));
      return b;
    } } : null,
  ].filter(Boolean);

  const sellHolder = h('div', { class: 'card sell-card', id: 'jual' }, loading('Membaca isi tas…'));
  const sales = trades.filter(t => !t.bought);
  const weekAgo = Date.now() - 7 * 864e5;
  const week = sales.filter(t => toDate(t.createdAtUtc) > weekAgo);
  const weekGold = week.reduce((n, t) => n + t.total - t.tax, 0);
  const salesCard = sales.length ? h('div', { class: 'card sales-card' },
    h('div', { class: 'card-head' }, h('h2', null, 'Penjualan terbaru'),
      h('div', { class: 'sales-total' }, h('small', null, 'Uang masuk 7 hari'), h('strong', null, `+${fmtGold(weekGold)}`))),
    h('ul', { class: 'sales-list' }, sales.slice(0, 6).map(t => h('li', null,
      h('span', { class: 'money-check', 'aria-hidden': 'true' }, '✓'),
      h('div', { class: 'sale-text' },
        h('div', null, h('strong', null, t.counterparty || 'Pemain'), ` membeli ${fmtNum(t.quantity)} ${t.itemName || t.itemId}`, t.quality ? ' ' : '', t.quality ? stars(t.quality) : null),
        h('small', { class: 'muted' }, `${fmtRelative(t.createdAtUtc)} · harga ${fmtGold(t.total)} − pajak ${fmtGold(t.tax)}`)),
      h('strong', { class: 'sale-gold' }, `+${fmtGold(t.total - t.tax)}`)))),
    h('p', { class: 'muted small-text' }, 'Uang langsung masuk ke dompet saat barang dibeli, tidak perlu diambil. ', h('a', { href: '#/riwayat?tab=pasar' }, 'Lihat semua transaksi'))) : null;
  mount(view,
    pageHead('Barang Saya', 'Jual hasil kebunmu ke pemain lain di Pasar Online.'),
    salesCard,
    sellHolder,
    h('div', { class: 'card' },
      h('div', { class: 'card-head' }, h('h2', null, `Sedang dijual (${active.length}${settings ? ' / ' + settings.maxActiveListings : ''})`)),
      active.length ? table(cols(true), active) : empty('Belum ada barang yang dijual', 'Pilih barang dari tasmu di atas, atau pasang dari menu Pasar di dalam game.')),
    h('div', { class: 'card' },
      h('div', { class: 'card-head' }, h('h2', null, 'Selesai (7 hari terakhir)')),
      closed.length ? table(cols(false), closed) : empty('Belum ada jualan yang selesai')));
  sellSection(sellHolder, ctx);
}

// ---------- Jual dari tas (portal) ----------
async function sellSection(holder, ctx) {
  let d, icons;
  try { [d, icons] = await Promise.all([api.get('/api/market/sellable'), loadItemIcons().catch(() => new Set())]); }
  catch (err) { mount(holder, errorNote(err, ctx.rerender)); return; }

  const rules = h('p', { class: 'muted small-text' },
    `Biaya pasang ${d.listingFeePercent}% (dibayar saat memasang) · pajak penjualan ${d.salesTaxPercent}% · tayang ${d.listingHours} jam · `,
    `${fmtNum(d.activeListings)}/${fmtNum(d.maxActiveListings)} jualan aktif · saldo `, goldSpan(d.balance));
  const head = h('div', { class: 'card-head' }, h('h2', null, 'Jual barang dari tas'),
    h('button', { class: 'btn small secondary', type: 'button', onclick: ctx.rerender }, 'Muat ulang'));

  if (!d.hasSave) {
    mount(holder, head, empty('Belum ada save di server', 'Main game dengan akun ini sampai tersimpan otomatis, lalu isi tasmu muncul di sini.'));
    return;
  }
  const blocked = d.gameOnline ? note('warn', h('p', null, h('strong', null, 'Game sedang dimainkan dengan akunmu. '),
    'Jual dari menu Pasar di dalam game, atau keluar dari game, tunggu sekitar 10 menit, lalu muat ulang halaman ini. ',
    'Ini supaya isi tas di game dan di server tidak berbeda.')) : null;
  const full = d.activeListings >= d.maxActiveListings;
  const tradeable = d.items.filter(i => i.tradeable);
  const others = d.items.length - tradeable.length;

  const slot = (it) => {
    const url = itemIconUrl(icons, { itemId: it.itemId, iconVersion: it.iconVersion });
    const disabled = d.gameOnline || full;
    return h('button', { type: 'button', class: 'sell-slot', disabled, title: `${it.itemName}${it.quality ? ` (${it.quality}★)` : ''} × ${it.count}`,
      onclick: () => sellDialog(it, d, url, ctx) },
    h('span', { class: 'sell-pic' }, url ? h('img', { src: url, alt: '', loading: 'lazy', width: 48, height: 48 }) : h('span', { class: 'q' }, '?'),
      h('span', { class: 'sell-count' }, `×${fmtNum(it.count)}`)),
    h('strong', null, it.itemName),
    it.quality ? h('span', { class: 'sell-stars' }, stars(it.quality)) : null,
    h('small', { class: 'muted' }, 'mulai ', fmtGold(it.minPrice)));
  };

  mount(holder, head, rules, blocked,
    full ? note('info', h('p', null, `Kamu sudah punya ${fmtNum(d.maxActiveListings)} jualan aktif. Tunggu terjual atau batalkan salah satu dulu.`)) : null,
    tradeable.length ? h('div', { class: 'sell-grid' }, tradeable.map(slot))
      : empty('Tidak ada barang yang bisa dijual', 'Tasmu di server kosong, atau isinya barang yang tidak boleh dijual (alat, barang kunci).'),
    others ? h('p', { class: 'muted small-text' }, `${fmtNum(others)} jenis barang lain di tas tidak bisa dijual di pasar (alat atau barang kunci).`) : null,
    h('p', { class: 'muted small-text' }, 'Barang diambil dari save di server (terakhir disimpan ', d.saveUpdatedAtUtc ? fmtDateTime(d.saveUpdatedAtUtc) : '—',
      '). Saat kamu membuka game lagi, barang yang dijual sudah tidak ada di tas.'));
}

function sellDialog(it, d, iconUrl, ctx) {
  openDialog(`Jual ${it.itemName}`, (close) => {
    const qty = h('input', { type: 'number', min: 1, max: it.count, value: Math.min(it.count, 1), required: true, 'aria-label': 'Jumlah' });
    const price = h('input', { type: 'number', min: it.minPrice, max: it.maxPrice, value: it.suggestedPrice, required: true, 'aria-label': 'Harga satuan' });
    const summary = h('div', { class: 'sell-summary' });
    const err = h('p', { class: 'note error', hidden: true, role: 'alert' });
    const all = h('button', { type: 'button', class: 'btn small ghost', onclick: () => { qty.value = it.count; update(); } }, `Semua (${fmtNum(it.count)})`);
    const update = () => {
      const q = Math.max(0, Math.floor(Number(qty.value) || 0)), p = Math.max(0, Math.floor(Number(price.value) || 0));
      const total = q * p;
      const fee = total > 0 ? Math.max(1, Math.ceil(total * d.listingFeePercent / 100)) : 0;
      const tax = Math.floor(total * d.salesTaxPercent / 100);
      const row = (label, value, cls = '') => h('div', { class: `row ${cls}` }, h('span', null, label), h('strong', null, value));
      mount(summary,
        row('Total harga', fmtGold(total)),
        row(`Biaya pasang (${d.listingFeePercent}%, bayar sekarang)`, `− ${fmtGold(fee)}`),
        row(`Pajak (${d.salesTaxPercent}%, saat terjual)`, `− ${fmtGold(tax)}`),
        row('Kamu terima bila habis terjual', fmtGold(Math.max(0, total - tax - fee)), 'net'));
      const bad = q < 1 || q > it.count ? `Jumlah 1–${fmtNum(it.count)}.`
        : p < it.minPrice || p > it.maxPrice ? `Harga ${fmtNum(it.minPrice)}–${fmtNum(it.maxPrice)} G per buah.`
          : fee > d.balance ? `Gold tidak cukup untuk biaya pasang ${fmtNum(fee)} G.` : null;
      err.hidden = !bad; err.textContent = bad || '';
      sell.disabled = !!bad;
    };
    const sell = h('button', { class: 'btn', type: 'button' }, 'Pasang di pasar');
    sell.addEventListener('click', async () => {
      try {
        const res = await busy(sell, () => api.post('/api/market/listings', { itemId: it.itemId, quality: it.quality, quantity: Math.floor(Number(qty.value)), unitPrice: Math.floor(Number(price.value)) }), 'Memasang…');
        toast(`${it.itemName} × ${fmtNum(res.listing.quantity)} tayang di pasar. Biaya pasang ${fmtGold(res.feePaid)}.`);
        close(); ctx.rerender();
      } catch (ex) { err.hidden = false; err.textContent = ex.message; }
    });
    qty.addEventListener('input', update); price.addEventListener('input', update);
    const body = h('div', { class: 'sell-dialog' },
      h('div', { class: 'sell-item' },
        iconUrl ? h('img', { src: iconUrl, alt: '', width: 56, height: 56 }) : null,
        h('div', null, h('strong', null, it.itemName), it.quality ? h('div', null, stars(it.quality)) : null,
          h('small', { class: 'muted' }, `Di tas: ${fmtNum(it.count)}`))),
      h('label', { class: 'field' }, h('span', null, 'Jumlah'), h('div', { class: 'inline' }, qty, all)),
      h('label', { class: 'field' }, h('span', null, 'Harga satuan (G)'), price,
        h('small', { class: 'muted' }, `Boleh ${fmtNum(it.minPrice)}–${fmtNum(it.maxPrice)} G.`,
          it.lowestListed ? ` Termurah di pasar sekarang: ${fmtNum(it.lowestListed)} G.` : ' Belum ada yang menjual barang ini.')),
      summary, err);
    update();
    return { body, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), sell] };
  });
}

// ======================================================================
// Kotak Surat
// ======================================================================
export async function mailbox(view, ctx) {
  let mail;
  try { mail = await api.get('/api/mailbox'); } catch (err) {
    mount(view, pageHead('Kotak Surat'), errorNote(err, ctx.rerender));
    return;
  }
  mount(view,
    pageHead('Kotak Surat', 'Barang yang kamu beli, dan sisa jualan yang dibatalkan atau habis waktu, menunggu di sini.'),
    note('game', h('div', null, h('p', null, 'Halaman ini hanya untuk melihat isi Kotak Surat. Barang belum ada di tasmu sampai diambil lewat game.'),
      mailHowTo({ link: false }))),
    mail.length ? table([
      { label: 'Barang', render: m => h('strong', null, m.itemName || m.itemId) },
      { label: 'Kualitas', render: m => stars(m.quality) },
      { label: 'Jumlah', cls: 'num', render: m => fmtNum(m.quantity) },
      { label: 'Asal', render: m => mailSourceBadge(m.source) },
      { label: 'Tiba', render: m => fmtDateTime(m.createdAtUtc) },
    ], mail) : empty('Kotak Surat kosong', 'Barang yang Anda beli atau jualan yang dibatalkan/kedaluwarsa akan muncul di sini.',
      h('a', { class: 'btn secondary', href: '#/pasar' }, 'Ke Pasar')));
}

// ======================================================================
// Riwayat
// ======================================================================
function walletTable(rows, { compact = false } = {}) {
  return table([
    { label: 'Waktu', render: r => h('span', { class: 'nowrap' }, fmtDateTime(r.createdAtUtc)) },
    { label: 'Keterangan', render: r => h('span', null, reasonLabel(r.reason),
      r.itemId ? h('small', { class: 'muted' }, ` · ${r.itemId}${r.quantity ? ' × ' + fmtNum(r.quantity) : ''}`) : null,
      !compact && r.note ? h('div', { class: 'small-text muted' }, r.note) : null) },
    { label: 'Jumlah', cls: 'num', render: r => signedGold(r.amount) },
    { label: 'Saldo', cls: 'num', render: r => r.status === 'Rejected' ? '—' : fmtGold(r.balanceAfter) },
    compact ? null : { label: 'Status', render: r => r.status === 'Rejected'
      ? h('span', { title: r.rejectCode || '' }, h('span', { class: 'badge red' }, 'Ditolak'), r.rejectCode ? h('small', { class: 'muted' }, ` ${r.rejectCode}`) : null)
      : h('span', { class: 'badge green' }, 'Diterima') },
  ].filter(Boolean), rows, { rowClass: r => r.status === 'Rejected' ? 'rejected' : '' });
}

export async function history(view, ctx) {
  const tab = ctx.query.get('tab') === 'pasar' ? 'pasar' : 'dompet';
  const tabs = h('div', { class: 'tabs', role: 'tablist' },
    h('a', { href: '#/riwayat', class: tab === 'dompet' ? 'active' : '', role: 'tab' }, 'Dompet'),
    h('a', { href: '#/riwayat?tab=pasar', class: tab === 'pasar' ? 'active' : '', role: 'tab' }, 'Transaksi Pasar'));
  const body = h('div', null, loading());
  mount(view, pageHead('Riwayat', 'Catatan Gold dan transaksi pasar Anda.'), tabs, body);

  try {
    if (tab === 'dompet') {
      const [rows, wallet] = await Promise.all([api.get('/api/wallet/history?limit=100'), api.get('/api/wallet')]);
      mount(body,
        h('p', null, 'Saldo saat ini: ', goldSpan(wallet.balance), h('small', { class: 'muted' }, ' · menampilkan 100 catatan terakhir')),
        rows.length ? walletTable(rows) : empty('Belum ada transaksi', 'Transaksi dari game dan pasar akan tercatat di sini.'),
        rows.some(r => r.status === 'Rejected') ? h('p', { class: 'muted small-text mt' }, 'Baris "Ditolak" adalah transaksi dari game yang tidak diterima server (misalnya melebihi batas) dan tidak mengubah saldo.') : null);
    } else {
      const trades = await api.get('/api/market/trades/mine');
      mount(body, trades.length ? table([
        { label: 'Waktu', render: t => h('span', { class: 'nowrap' }, fmtDateTime(t.createdAtUtc)) },
        { label: 'Jenis', render: t => t.bought ? h('span', { class: 'badge blue' }, 'Dibeli') : h('span', { class: 'badge gold' }, 'Dijual') },
        { label: 'Barang', render: t => h('strong', null, t.itemName || t.itemId) },
        { label: 'Dengan', render: t => t.counterparty ? h('a', { href: `#/warga/${encodeURIComponent(t.counterparty)}` }, t.counterparty) : '—' },
        { label: 'Kualitas', render: t => stars(t.quality) },
        { label: 'Jumlah', cls: 'num', render: t => fmtNum(t.quantity) },
        { label: 'Harga satuan', cls: 'num', render: t => fmtGold(t.unitPrice) },
        { label: 'Total', cls: 'num', render: t => t.bought ? signedGold(-t.total) : signedGold(t.total - (t.tax || 0)) },
        { label: 'Pajak', cls: 'num', render: t => t.bought ? '—' : fmtGold(t.tax) },
      ], trades) : empty('Belum ada transaksi pasar', 'Pembelian dan penjualan di Pasar Online akan muncul di sini.',
        h('a', { class: 'btn secondary', href: '#/pasar' }, 'Ke Pasar')));
      if (trades.length) body.appendChild(h('p', { class: 'muted small-text mt' }, 'Untuk penjualan, kolom Total menunjukkan pendapatan bersih setelah pajak.'));
    }
  } catch (err) {
    mount(body, errorNote(err, ctx.rerender));
  }
}

// ======================================================================
// Kas Desa
// ======================================================================
export function rulesBox(s) {
  const hours = s.listingHours;
  const duration = hours % 24 === 0 ? `${hours / 24} hari (${hours} jam)` : `${hours} jam`;
  const item = (ico, title, text) => h('li', null, h('span', { class: 'ico', 'aria-hidden': 'true' }, ico), h('div', null, h('strong', null, title), h('span', { class: 'txt' }, text)));
  return h('div', { class: 'card wood' },
    h('h2', null, 'Aturan Pasar'),
    h('ul', { class: 'rules' },
      item(`${s.salesTaxPercent}%`, `Pajak penjualan ${s.salesTaxPercent}%`, 'Dipotong dari hasil penjualan dan masuk ke Kas Desa.'),
      item(`${s.listingFeePercent}%`, `Biaya pasang ${s.listingFeePercent}%`, 'Dibayar penjual saat memasang barang (dari total harga), masuk ke Kas Desa. Tidak dikembalikan.'),
      item('±', `Rentang harga ${s.minPricePercent}%–${s.maxPricePercent}%`, 'Harga per buah harus di antara persentase ini dari harga acuan barang.'),
      item(`${hours}j`, `Masa tayang ${duration}`, 'Setelah itu jualan berakhir dan sisa barang kembali lewat Kotak Surat.'),
      item(String(s.maxActiveListings), `Maksimal ${s.maxActiveListings} jualan aktif`, 'Per pemain dalam satu waktu.'),
      item('G', `Modal awal ${fmtGold(s.startingGold)}`, 'Gold awal untuk setiap game baru.')));
}

export async function treasury(view, ctx) {
  let t, s;
  try {
    [t, s] = await Promise.all([api.get('/api/treasury', { auth: false }), api.get('/api/economy/settings', { auth: false })]);
  } catch (err) {
    mount(view, pageHead('Kas Desa'), errorNote(err, ctx.rerender));
    return;
  }
  mount(view,
    pageHead('Kas Desa', 'Dana bersama untuk membangun kembali desa.'),
    h('div', { class: 'grid two' },
      h('div', null,
        h('div', { class: 'card' },
          h('h2', null, 'Saldo Kas Desa'),
          h('div', { class: 'big-balance' }, fmtGold(t.balance)),
          h('p', { class: 'muted' }, `Kas Desa terisi dari pajak penjualan dan biaya pasang di Pasar Online. Pengurus desa memakainya untuk proyek bersama.`)),
        rulesBox(s)),
      h('div', { class: 'card' },
        h('h2', null, 'Catatan terbaru'),
        (t.recent && t.recent.length) ? table([
          { label: 'Waktu', render: r => h('span', { class: 'nowrap' }, fmtDateTime(r.createdAtUtc)) },
          { label: 'Keterangan', render: r => h('span', null, reasonLabel(r.reason), r.note ? h('div', { class: 'small-text muted' }, r.note) : null) },
          { label: 'Jumlah', cls: 'num', render: r => signedGold(r.amount) },
          { label: 'Saldo', cls: 'num', render: r => fmtGold(r.balanceAfter) },
        ], t.recent) : empty('Belum ada catatan', 'Pajak pertama akan masuk saat ada barang terjual di pasar.'))));
}
