// Portal Desa pages: Beranda (landing), Kabar Desa, Panduan, Kenali Game, Buku Ikan, Download, profil warga.
import * as api from './api.js';
import {
  h, mount, loading, note, errorNote, empty, pageHead, toast, openDialog, formError,
  fmtGold, fmtNum, fmtDate, goldSpan, busy, hashFor, svg, icon, authorLink, roleBadge, ROLE_LABELS, timeEl, fmtBytes, pager, safeImg, fmtRelative,
} from './ui.js';
import { renderMarkdown } from './markdown.js';
import { backButton } from './ui.js';

const KIND_ROUTE = { news: '/kabar', guide: '/panduan', feature: '/kenali-game' };
const KIND_LABEL = { news: 'Kabar Desa', guide: 'Panduan', feature: 'Kenali Game' };

const opt = (p) => p.catch(() => null);

// ======================================================================
// Beranda (landing)
// ======================================================================
export function landing(view) {
  const acc = api.getAccount();
  const balanceSlot = h('span', { class: 'hero-balance' });

  const hero = h('section', { class: 'hero' },
    acc
      ? [h('h1', null, `Halo, ${acc.username}!`),
        h('p', null, 'Selamat datang kembali di Portal Desa. Cek pasar, ngobrol di forum, atau lihat kabar terbaru dari desa.'),
        h('div', { class: 'hero-wallet' }, 'Saldo Gold: ', balanceSlot),
        h('div', { class: 'actions' },
          h('a', { class: 'btn light', href: '#/akun' }, 'Ringkasan akun'),
          h('a', { class: 'btn gold', href: '#/pasar' }, 'Lihat Pasar'),
          h('a', { class: 'btn outline-light', href: '#/kotak-surat' }, 'Kotak Surat'))]
      : [h('h1', null, 'Selamat datang di Portal Desa'),
        h('p', null, 'Belanja hasil panen pemain lain di Pasar Online, pantau dompet dan Kotak Surat, dan lihat bagaimana Kas Desa membangun kembali desa kita.'),
        h('div', { class: 'actions' },
          h('a', { class: 'btn light', href: '#/masuk' }, 'Masuk'),
          h('a', { class: 'btn gold', href: '#/daftar' }, 'Daftar akun baru'),
          h('a', { class: 'btn outline-light', href: '#/pasar' }, 'Lihat Pasar'))]);

  const featureCard = (ico, title, text, href, btn) => h('article', { class: 'card feature-card' },
    h('div', { class: 'feature-ico' }, icon(ico, { size: 26 })),
    h('h2', null, title), h('p', null, text),
    h('a', { class: 'btn secondary', href }, btn));

  const menuPanel = h('div', { class: 'game-menu' },
    farmIllustration(),
    h('div', { class: 'game-menu-inner' },
      h('div', { class: 'game-logo' }, icon('leaf', { size: 30, cls: 'logo-leaf' }), h('span', null, 'Nature Paradise')),
      h('ul', { class: 'game-menu-items' },
        h('li', null, h('a', { class: 'mi primary', href: '#/download' }, 'Mulai Game')),
        h('li', null, h('span', { class: 'mi', 'aria-hidden': 'true' }, 'Pengaturan')),
        h('li', null, h('span', { class: 'mi', 'aria-hidden': 'true' }, 'Keluar')))));

  const row = (ico, title, text, href, link) => h('li', null,
    h('span', { class: 'row-ico' }, icon(ico, { size: 26 })),
    h('strong', null, title),
    h('span', { class: 'row-text' }, text),
    h('a', { href }, link));

  const statsHolder = h('div', { class: 'portal-stats', 'aria-label': 'Statistik desa' });
  const newsHolder = h('div', null, loading());
  const forumHolder = h('div', null, loading());

  mount(view,
    hero,
    statsHolder,
    h('div', { class: 'grid three' },
      featureCard('store', 'Market Store', 'Belanja hasil panen dari pemain lain. Ambil barang di Kotak Surat dalam game.', '#/pasar', 'Buka Market'),
      featureCard('chat', 'Forum', 'Ngobrol dengan pemain lain, berbagi tips, dan laporkan bug.', '#/forum', 'Buka Forum'),
      featureCard('download', 'Download Game', 'Unduh Nature Paradise dan mulai petualanganmu di desa.', '#/download', 'Download Game')),
    h('section', { class: 'kenali' },
      menuPanel,
      h('div', { class: 'kenali-text' },
        h('h2', null, 'Kenali Game'),
        h('p', null, 'Bertani, memancing, dan kenali kehidupan warga di Nature Paradise.'),
        h('a', { class: 'btn secondary big', href: '#/kenali-game' }, 'Lihat Dunia Game'))),
    h('ul', { class: 'card row-list' },
      row('book', 'Panduan Pemula', 'Hari pertama, tanam & panen, dan cara memancing.', '#/panduan', 'Buka Panduan'),
      row('megaphone', 'Kabar Desa', 'Pengumuman, event, dan pembaruan game.', '#/kabar', 'Lihat Kabar'),
      row('fish', 'Buku Ikan', 'Lihat koleksi ikan dan temukan tangkapan legendaris.', '#/buku-ikan', 'Buka Buku Ikan')),
    h('div', { class: 'grid two-even' },
      h('section', { class: 'card' },
        h('div', { class: 'card-head' }, h('h2', null, 'Kabar terbaru'), h('a', { href: '#/kabar' }, 'Semua kabar')), newsHolder),
      h('section', { class: 'card' },
        h('div', { class: 'card-head' }, h('h2', null, 'Obrolan terbaru'), h('a', { href: '#/forum' }, 'Buka forum')), forumHolder)));

  // Fill the dynamic parts without blocking the first paint.
  if (acc) opt(api.get('/api/wallet')).then(w => { balanceSlot.replaceChildren(w ? goldSpan(w.balance) : '—'); });

  opt(api.get('/api/portal/stats', { auth: false })).then(s => {
    if (!s) { statsHolder.remove(); return; }
    const item = (value, label) => h('div', { class: 'pstat' }, h('strong', null, value), h('span', null, label));
    mount(statsHolder,
      item(fmtNum(s.residents), 'warga'),
      item(fmtNum(s.activeToday), 'aktif hari ini'),
      item(fmtNum(s.tradesToday), 'transaksi pasar hari ini'),
      item(fmtGold(s.treasury), 'Kas Desa'),
      item(fmtNum(s.forumPosts), 'postingan forum'),
      s.latestVersion ? item(`v${s.latestVersion}`, 'versi terbaru') : null);
  });

  opt(api.get('/api/articles?kind=news&page=0', { auth: 'optional' })).then(res => {
    const items = (res?.items || []).slice(0, 3);
    if (!res) return mount(newsHolder, note('error', h('p', null, 'Kabar desa belum bisa dimuat.')));
    if (!items.length) return mount(newsHolder, empty('Belum ada kabar', 'Pengumuman desa akan muncul di sini.'));
    mount(newsHolder, h('ul', { class: 'news-mini' }, items.map(a => h('li', null,
      h('a', { href: `#/kabar/${encodeURIComponent(a.slug)}` }, a.title),
      h('small', null, fmtDate(a.publishedAtUtc || a.updatedAtUtc)),
      a.summary ? h('p', null, a.summary) : null))));
  });

  opt(api.get('/api/forum/recent?count=5', { auth: 'optional' })).then(list => {
    if (!list) return mount(forumHolder, note('error', h('p', null, 'Forum belum bisa dimuat.')));
    if (!list.length) return mount(forumHolder, empty('Forum masih sepi', 'Jadilah yang pertama membuka obrolan!', h('a', { class: 'btn secondary small', href: '#/forum' }, 'Ke Forum')));
    mount(forumHolder, h('ul', { class: 'thread-mini' }, list.map(t => h('li', null,
      h('a', { href: `#/forum/utas/${t.id}` }, t.title),
      h('small', null, `${fmtNum(t.replyCount)} balasan · `, t.lastPostAuthor ? `terakhir oleh ${t.lastPostAuthor} · ` : '', fmtRelative(t.lastPostAtUtc))))));
  });

  // Use the first gallery image (if any) as the background of the "main menu" panel.
  opt(api.get('/api/gallery', { auth: false })).then(g => {
    const url = g && g[0]?.url;
    if (url && /^\/[A-Za-z0-9/_\-.]+$/.test(url)) {
      menuPanel.style.backgroundImage = `linear-gradient(90deg, rgba(36,64,31,.92) 0%, rgba(36,64,31,.55) 38%, rgba(36,64,31,.05) 70%), url("${url}")`;
      menuPanel.classList.add('has-photo');
    }
  });
}

/** Pure SVG farm scene: field, path, fence, house, trees, crops and a lamp post. */
function farmIllustration() {
  const S = svg;
  const fence = [];
  for (let x = 150; x <= 400; x += 22) fence.push(S('rect', { x, y: 120, width: 5, height: 22, rx: 1.5, fill: '#7a4e26' }));
  const crops = [];
  for (let r = 0; r < 3; r++) for (let c = 0; c < 6; c++) crops.push(S('circle', { cx: 300 + c * 15 + r * 4, cy: 165 + r * 10, r: 3.6, fill: r % 2 ? '#8cc152' : '#6a9a46' }));
  const tree = (x, y, s) => S('g', null,
    S('rect', { x: x - 3 * s, y: y, width: 6 * s, height: 16 * s, fill: '#5b3a1c' }),
    S('circle', { cx: x, cy: y - 4 * s, r: 15 * s, fill: '#2f5a28' }),
    S('circle', { cx: x - 8 * s, cy: y + 2 * s, r: 10 * s, fill: '#3a6b30' }),
    S('circle', { cx: x + 9 * s, cy: y, r: 11 * s, fill: '#3f7334' }));
  return S('svg', { class: 'farm-art', viewBox: '0 0 400 200', preserveAspectRatio: 'xMaxYMid slice', 'aria-hidden': 'true' },
    S('defs', null,
      S('linearGradient', { id: 'npGrass', x1: 0, y1: 0, x2: 0, y2: 1 },
        S('stop', { offset: '0', 'stop-color': '#7fae4e' }), S('stop', { offset: '1', 'stop-color': '#4f8040' }))),
    S('rect', { x: 0, y: 0, width: 400, height: 200, fill: 'url(#npGrass)' }),
    tree(170, 40, 1.1), tree(372, 32, 1.3), tree(395, 90, .9),
    S('path', { d: 'M150 200 C 200 150, 230 120, 300 95 L 318 102 C 250 130, 225 160, 190 200 Z', fill: '#c9a66b', opacity: '.9' }),
    fence,
    S('rect', { x: 150, y: 126, width: 250, height: 3.5, fill: '#8b5a2b' }),
    S('rect', { x: 150, y: 135, width: 250, height: 3.5, fill: '#8b5a2b' }),
    S('rect', { x: 292, y: 158, width: 100, height: 34, rx: 3, fill: '#6b4423', opacity: '.55' }),
    crops,
    // House
    S('rect', { x: 262, y: 58, width: 66, height: 46, fill: '#efe0bf', stroke: '#5b3a1c', 'stroke-width': 2 }),
    S('path', { d: 'M254 62 L295 30 L336 62 Z', fill: '#a8442d', stroke: '#6d2a1a', 'stroke-width': 2 }),
    S('rect', { x: 312, y: 30, width: 8, height: 18, fill: '#8b5a2b' }),
    S('circle', { cx: 318, cy: 22, r: 5, fill: '#eee', opacity: '.55' }),
    S('rect', { x: 288, y: 80, width: 14, height: 24, fill: '#7a4e26' }),
    S('rect', { x: 268, y: 70, width: 12, height: 11, fill: '#f8d77a', stroke: '#5b3a1c', 'stroke-width': 1.5 }),
    S('rect', { x: 310, y: 70, width: 12, height: 11, fill: '#f8d77a', stroke: '#5b3a1c', 'stroke-width': 1.5 }),
    // Lamp post
    S('rect', { x: 232, y: 118, width: 3.5, height: 58, fill: '#3b2a1a' }),
    S('rect', { x: 228, y: 110, width: 11, height: 12, rx: 2, fill: '#f6c443', stroke: '#3b2a1a', 'stroke-width': 1.5 }),
    S('circle', { cx: 233.5, cy: 116, r: 14, fill: '#f6c443', opacity: '.18' }));
}

// ======================================================================
// Articles (Kabar Desa, Panduan, Kenali Game)
// ======================================================================
function articleCard(a, base) {
  const img = safeImg(a.coverUrl, { class: 'cover' });
  return h('article', { class: 'article-card' },
    h('a', { class: 'cover-link', href: `#${base}/${encodeURIComponent(a.slug)}`, tabindex: '-1', 'aria-hidden': 'true' },
      img || h('div', { class: 'cover placeholder' }, icon(a.kind === 'news' ? 'megaphone' : a.kind === 'guide' ? 'book' : 'leaf', { size: 40 }))),
    h('div', { class: 'article-card-body' },
      h('h3', null, h('a', { href: `#${base}/${encodeURIComponent(a.slug)}` }, a.title)),
      !a.published ? h('span', { class: 'badge gray' }, 'Draf') : null,
      a.kind === 'news' ? h('small', { class: 'muted' }, fmtDate(a.publishedAtUtc || a.updatedAtUtc), a.authorName ? ` · ${a.authorName}` : '') : null,
      a.summary ? h('p', null, a.summary) : null));
}

export async function news(view, ctx) {
  const page = Math.max(0, parseInt(ctx.query.get('hal') || '0', 10) || 0);
  mount(view, pageHead('Kabar Desa', 'Pengumuman, event, dan pembaruan game.'), loading());
  let res;
  try { res = await api.get(`/api/articles?kind=news&page=${page}`, { auth: 'optional' }); } catch (err) {
    mount(view, pageHead('Kabar Desa'), errorNote(err, ctx.rerender)); return;
  }
  mount(view,
    pageHead('Kabar Desa', 'Pengumuman, event, dan pembaruan game.', api.isStaff() ? h('a', { class: 'btn secondary small', href: '#/pengurus/artikel/edit?kind=news' }, 'Tulis kabar') : null),
    res.items.length ? h('div', { class: 'grid articles' }, res.items.map(a => articleCard(a, '/kabar')))
      : empty('Belum ada kabar', 'Pengumuman desa akan muncul di sini.'),
    pager(res.page, res.total, res.pageSize || 12, p => hashFor('/kabar', { hal: p || '' })));
}

export async function guides(view, ctx) {
  let res;
  try { res = await api.get('/api/articles?kind=guide&page=0', { auth: 'optional' }); } catch (err) {
    mount(view, pageHead('Panduan'), errorNote(err, ctx.rerender)); return;
  }
  const items = res.items || [];
  mount(view,
    pageHead('Panduan', 'Belajar bertani, memancing, dan berdagang langkah demi langkah.', api.isStaff() ? h('a', { class: 'btn secondary small', href: '#/pengurus/artikel/edit?kind=guide' }, 'Tulis bab') : null),
    items.length ? h('ol', { class: 'chapters' }, items.map((a, i) => h('li', null,
      h('a', { href: `#/panduan/${encodeURIComponent(a.slug)}` },
        h('span', { class: 'chapter-no' }, `Bab ${i + 1}`),
        h('span', { class: 'chapter-text' }, h('strong', null, a.title, !a.published ? [' ', h('span', { class: 'badge gray' }, 'Draf')] : null),
          a.summary ? h('span', null, a.summary) : null)))))
      : empty('Panduan belum tersedia', 'Bab panduan akan muncul di sini.'));
}

export async function features(view, ctx) {
  let res, gallery;
  try {
    [res, gallery] = await Promise.all([
      api.get('/api/articles?kind=feature&page=0', { auth: 'optional' }),
      api.get('/api/gallery', { auth: false }).catch(() => []),
    ]);
  } catch (err) { mount(view, pageHead('Kenali Game'), errorNote(err, ctx.rerender)); return; }
  const items = res.items || [];
  const pics = (gallery || []).filter(g => safeImg(g.url));
  mount(view,
    h('section', { class: 'hero small' },
      h('h1', null, 'Kenali Nature Paradise'),
      h('p', null, 'Desa kecil yang menunggu dibangun kembali. Bertani, memancing, berdagang dengan warga lain, dan bantu Kas Desa memperbaiki desa.'),
      h('div', { class: 'actions' }, h('a', { class: 'btn gold', href: '#/download' }, 'Download Game'), h('a', { class: 'btn outline-light', href: '#/panduan' }, 'Baca Panduan'))),
    h('h2', null, 'Fitur game'),
    items.length ? h('div', { class: 'grid articles' }, items.map(a => articleCard(a, '/kenali-game')))
      : empty('Belum ada fitur yang ditulis'),
    h('h2', { class: 'mt' }, 'Galeri'),
    pics.length ? h('div', { class: 'gallery' }, pics.map((g, i) => h('button', { type: 'button', class: 'gallery-item', onclick: () => lightbox(pics, i), 'aria-label': `Perbesar: ${g.caption || 'gambar ' + (i + 1)}` },
      safeImg(g.url, { alt: g.caption || '' }), g.caption ? h('span', null, g.caption) : null)))
      : empty('Galeri masih kosong', 'Tangkapan layar game akan tampil di sini.'));
}

function lightbox(pics, start) {
  let i = start;
  const img = h('img', { class: 'lightbox-img', alt: '' });
  const cap = h('p', { class: 'lightbox-cap' });
  const counter = h('small', { class: 'muted' });
  const show = () => {
    const g = pics[i];
    img.src = g.url; img.alt = g.caption || '';
    cap.textContent = g.caption || '';
    counter.textContent = `${i + 1} / ${pics.length}`;
  };
  const step = (d) => { i = (i + d + pics.length) % pics.length; show(); };
  show();
  const keys = (e) => { if (e.key === 'ArrowRight') step(1); if (e.key === 'ArrowLeft') step(-1); };
  document.addEventListener('keydown', keys);
  const p = openDialog('Galeri', (close) => {
    return {
      body: h('div', { class: 'lightbox' }, img, cap, counter),
      actions: [
        pics.length > 1 ? h('button', { class: 'btn secondary', type: 'button', onclick: () => step(-1) }, '‹ Sebelumnya') : null,
        pics.length > 1 ? h('button', { class: 'btn secondary', type: 'button', onclick: () => step(1) }, 'Berikutnya ›') : null,
        h('button', { class: 'btn', type: 'button', autofocus: true, onclick: () => close() }, 'Tutup')],
    };
  });
  // openDialog appends the <dialog> synchronously; widen it for images.
  document.querySelector('body > dialog:last-of-type')?.classList.add('wide');
  return p.finally(() => document.removeEventListener('keydown', keys));
}

/** Article page for any kind. kind = expected kind (route), used for breadcrumbs and guide prev/next. */
export function articlePage(kind) {
  return async (view, ctx) => {
    const slug = ctx.params.slug;
    const base = KIND_ROUTE[kind];
    let a, list = null;
    try {
      [a, list] = await Promise.all([
        api.get(`/api/articles/${encodeURIComponent(slug)}`, { auth: 'optional' }),
        kind === 'guide' ? api.get('/api/articles?kind=guide&page=0', { auth: 'optional' }).catch(() => null) : Promise.resolve(null),
      ]);
    } catch (err) {
      mount(view, h('p', { class: 'crumbs' }, h('a', { href: '#' + base }, KIND_LABEL[kind])),
        err.status === 404 ? empty('Artikel tidak ditemukan', 'Mungkin sudah dipindah atau dihapus.', h('a', { class: 'btn secondary', href: '#' + base }, `Kembali ke ${KIND_LABEL[kind]}`)) : errorNote(err, ctx.rerender));
      return;
    }
    if (a.kind !== kind && KIND_ROUTE[a.kind]) { location.replace(`#${KIND_ROUTE[a.kind]}/${encodeURIComponent(a.slug)}`); return; }
    document.title = `${a.title} — Nature Paradise`;

    let nav = null;
    if (kind === 'guide' && list?.items) {
      const idx = list.items.findIndex(x => x.slug === a.slug);
      const prev = idx > 0 ? list.items[idx - 1] : null;
      const next = idx >= 0 && idx < list.items.length - 1 ? list.items[idx + 1] : null;
      nav = h('nav', { class: 'chapter-nav', 'aria-label': 'Bab' },
        prev ? h('a', { class: 'btn secondary', href: `#/panduan/${encodeURIComponent(prev.slug)}` }, `‹ ${prev.title}`) : h('span'),
        next ? h('a', { class: 'btn', href: `#/panduan/${encodeURIComponent(next.slug)}` }, `${next.title} ›`) : h('span'));
      if (idx >= 0) a._chapter = idx + 1;
    }
    const cover = safeImg(a.coverUrl, { class: 'article-cover', alt: '' });
    mount(view,
      h('div', { class: 'article-top' }, backButton('#' + base),
        h('p', { class: 'crumbs' }, h('a', { href: '#' + base }, KIND_LABEL[kind]), ' › ', a._chapter ? `Bab ${a._chapter}` : a.title)),
      h('article', { class: 'card article' },
        cover,
        h('header', null,
          h('h1', null, a.title),
          h('p', { class: 'muted' },
            !a.published ? [h('span', { class: 'badge gray' }, 'Draf — hanya terlihat pengurus'), ' '] : null,
            a.kind === 'news' ? `${fmtDate(a.publishedAtUtc || a.updatedAtUtc)}${a.authorName ? ' · oleh ' + a.authorName : ''}` : `Diperbarui ${fmtDate(a.updatedAtUtc)}`,
            api.isStaff() ? [' · ', h('a', { href: hashFor('/pengurus/artikel/edit', { id: a.id }) }, 'Sunting')] : null),
          a.summary ? h('p', { class: 'lead' }, a.summary) : null),
        renderMarkdown(a.body)),
      nav);
  };
}

// ======================================================================
// Buku Ikan
// ======================================================================
const RARITY = { Common: ['Biasa', 'common'], Uncommon: ['Tidak biasa', 'uncommon'], Rare: ['Langka', 'rare'], Legendary: ['Legendaris', 'legendary'] };
const WATER = { Lake: 'Danau', River: 'Sungai', Ocean: 'Laut', Sea: 'Laut', Pond: 'Kolam', All: 'Semua' };
const SEASON = { Spring: 'Semi', Summer: 'Panas', Fall: 'Gugur', Autumn: 'Gugur', Winter: 'Dingin', All: 'Semua' };
const WEATHER = { Sunny: 'Cerah', Clear: 'Cerah', Rain: 'Hujan', Rainy: 'Hujan', Storm: 'Badai', Stormy: 'Badai', Snow: 'Salju', Snowy: 'Salju', Cloudy: 'Berawan', Windy: 'Berangin', All: 'Semua' };
const tr = (map, arr) => {
  const list = Array.isArray(arr) ? arr : (arr ? [arr] : []);
  if (!list.length || list.includes('All')) return 'Semua';
  return list.map(v => map[v] || v).join(', ');
};
const pad = (n) => String(Math.floor(n)).padStart(2, '0');
// "pulau-b-teluk-dangkal" -> "Pulau B · Teluk Dangkal"
export function fmtSpot(id) {
  const m = /^pulau-([a-z])-(.+)$/.exec(id || '');
  const words = (s) => s.split('-').map(w => w.charAt(0).toUpperCase() + w.slice(1)).join(' ');
  return m ? `Pulau ${m[1].toUpperCase()} · ${words(m[2])}` : words(id || '');
}
export function fmtHours(start, end) {
  if ((start <= 0 && end >= 24) || start === end) return 'Sepanjang hari';
  const f = (x) => `${pad(x)}.${pad(Math.round((x % 1) * 60))}`;
  return `${f(start)}–${f(end)}`;
}

function fishArt(rarityCls, found) {
  return svg('svg', { class: `fish-art ${rarityCls} ${found ? '' : 'unknown'}`, viewBox: '0 0 120 60', 'aria-hidden': 'true' },
    svg('path', { d: 'M8 30 C 28 6, 70 4, 92 26 L 114 10 L 108 30 L 114 50 L 92 34 C 70 56, 28 54, 8 30 Z', class: 'body' }),
    svg('path', { d: 'M50 14 C 58 6, 70 8, 74 16', class: 'fin' }),
    found ? svg('circle', { cx: 26, cy: 26, r: 3.4, class: 'eye' }) : null,
    found ? svg('path', { d: 'M40 22 C 46 30, 46 34, 40 40', class: 'gill' }) : null);
}

export async function fishBook(view, ctx) {
  const q = ctx.query;
  const fRarity = q.get('kelangkaan') || '';
  const fWater = q.get('air') || '';
  let fish, mine, records;
  try {
    [fish, mine, records] = await Promise.all([
      api.get('/api/fish', { auth: false }),
      api.isLoggedIn() ? api.get('/api/fish/mine').catch(() => null) : Promise.resolve(null),
      api.get('/api/fish/records', { auth: false }).catch(() => []),
    ]);
  } catch (err) { mount(view, pageHead('Buku Ikan'), errorNote(err, ctx.rerender)); return; }

  const mineMap = new Map((mine || []).map(m => [m.fishId, m]));
  const recMap = new Map((records || []).map(r => [r.fishId, r]));
  const caught = (fish || []).filter(f => (mineMap.get(f.fishId)?.caughtCount || 0) > 0).length;
  const waters = [...new Set((fish || []).flatMap(f => f.waterTypes || []).filter(w => w !== 'All'))];

  const rSel = h('select', { id: 'fr' }, h('option', { value: '' }, 'Semua kelangkaan'),
    Object.entries(RARITY).map(([k, [label]]) => h('option', { value: k }, label)));
  rSel.value = fRarity;
  const wSel = h('select', { id: 'fw' }, h('option', { value: '' }, 'Semua perairan'), waters.map(w => h('option', { value: w }, WATER[w] || w)));
  wSel.value = fWater;
  const apply = () => location.replace(hashFor('/buku-ikan', { kelangkaan: rSel.value, air: wSel.value }));
  rSel.addEventListener('change', apply);
  wSel.addEventListener('change', apply);

  const list = (fish || []).filter(f => (!fRarity || f.rarity === fRarity)
    && (!fWater || (f.waterTypes || []).includes(fWater) || (f.waterTypes || []).includes('All')));

  const card = (f) => {
    const [rLabel, rCls] = RARITY[f.rarity] || [f.rarity, 'common'];
    const m = mineMap.get(f.fishId);
    const found = !mine || (m?.caughtCount || 0) > 0;
    const rec = recMap.get(f.fishId);
    return h('article', { class: `fish-card ${rCls} ${found ? '' : 'not-found'}` },
      h('div', { class: 'fish-top' }, fishArt(rCls, found), h('span', { class: `rarity ${rCls}` }, rLabel)),
      h('h3', null, f.name),
      mine ? (found
        ? h('p', { class: 'caught' }, `Tertangkap ×${fmtNum(m.caughtCount)}`, m.largestSizeCm ? `, terbesar ${fmtNum(m.largestSizeCm)} cm` : '')
        : h('p', { class: 'caught none' }, 'Belum ditemukan')) : null,
      h('dl', { class: 'fish-facts' },
        h('dt', null, 'Perairan'), h('dd', null, tr(WATER, f.waterTypes)),
        h('dt', null, 'Musim'), h('dd', null, tr(SEASON, f.seasons)),
        h('dt', null, 'Cuaca'), h('dd', null, tr(WEATHER, f.weather)),
        h('dt', null, 'Jam'), h('dd', null, fmtHours(f.startHour, f.endHour)),
        f.spotId ? [h('dt', null, 'Lokasi'), h('dd', null, fmtSpot(f.spotId))] : null,
        f.baitId ? [h('dt', null, 'Umpan'), h('dd', null, f.baitName || f.baitId)] : null,
        h('dt', null, 'Pancingan'), h('dd', null, f.requiredRodLevel > 1 ? `Level ${fmtNum(f.requiredRodLevel)} ke atas` : 'Pancingan dasar'),
        h('dt', null, 'Ukuran'), h('dd', null, `${fmtNum(f.minSizeCm)}–${fmtNum(f.maxSizeCm)} cm`),
        h('dt', null, 'Harga jual'), h('dd', null, f.maxSellPrice && f.maxSellPrice !== f.sellPrice ? `${fmtNum(f.sellPrice)}–${fmtGold(f.maxSellPrice)}` : fmtGold(f.sellPrice))),
      h('p', { class: 'record' }, rec ? ['Rekor: ', authorLink(rec.username, { badge: false }), ` · ${fmtNum(rec.sizeCm)} cm`] : h('span', { class: 'muted' }, 'Belum ada rekor')));
  };

  const total = (fish || []).length;
  mount(view,
    pageHead('Buku Ikan', 'Semua ikan di perairan desa: di mana, kapan, dan seberapa langka.'),
    mine ? h('div', { class: 'card fish-progress' },
      h('div', { class: 'split' }, h('strong', null, `${fmtNum(caught)}/${fmtNum(total)} ikan ditemukan`), h('span', { class: 'muted' }, total ? `${Math.round(caught / total * 100)}%` : '')),
      h('div', { class: 'progress big', role: 'progressbar', 'aria-valuemin': 0, 'aria-valuemax': total, 'aria-valuenow': caught }, h('span', { style: `width:${total ? caught / total * 100 : 0}%` })))
      : note('info', h('p', null, h('a', { href: '#/masuk?next=' + encodeURIComponent('/buku-ikan') }, 'Masuk'), ' untuk melihat ikan yang sudah Anda tangkap.')),
    h('div', { class: 'toolbar' },
      h('div', { class: 'field' }, h('label', { for: 'fr' }, 'Kelangkaan'), rSel),
      h('div', { class: 'field' }, h('label', { for: 'fw' }, 'Perairan'), wSel)),
    list.length ? h('div', { class: 'grid fish' }, list.map(card)) : empty(total ? 'Tidak ada ikan yang cocok' : 'Buku ikan masih kosong', total ? 'Coba saringan lain.' : null));
}

// ======================================================================
// Download
// ======================================================================
const fmtMb = (b) => b ? `${new Intl.NumberFormat('id-ID', { maximumFractionDigits: 1 }).format(b / 1048576)} MB` : '—';
const httpsOnly = (u) => /^https:\/\//i.test(String(u || '')) ? u : null;

export async function download(view, ctx) {
  let latest = null, all = [];
  try {
    [latest, all] = await Promise.all([
      api.get('/api/releases/latest?platform=windows', { auth: false }).catch(e => { if (e.status === 404) return null; throw e; }),
      api.get('/api/releases?platform=windows', { auth: false }).catch(() => []),
    ]);
  } catch (err) { mount(view, pageHead('Download Game'), errorNote(err, ctx.rerender)); return; }

  const steps = h('div', { class: 'card wood' },
    h('h2', null, 'Cara memasang'),
    h('ol', { class: 'steps' },
      h('li', null, h('strong', null, 'Unduh'), ' file ZIP dari tombol di atas.'),
      h('li', null, h('strong', null, 'Ekstrak'), ' (klik kanan → "Extract All…") ke folder mana saja, misalnya Dokumen\\Nature Paradise.'),
      h('li', null, 'Jalankan ', h('code', null, 'NatureParadise.exe'), '. Jika Windows SmartScreen muncul, pilih "More info" → "Run anyway".'),
      h('li', null, h('strong', null, 'Masuk'), ' dengan akun yang sama seperti di portal ini. Belum punya akun? ', h('a', { href: '#/daftar' }, 'Daftar di sini'), '.')),
    h('p', { class: 'muted small-text' }, 'Saat ada versi baru, game bisa meminta Anda memperbarui sebelum bisa masuk. Unduh versi terbaru di halaman ini.'));

  if (!latest) {
    mount(view, pageHead('Download Game', 'Nature Paradise untuk Windows.'),
      empty('Belum ada versi yang dirilis', 'Pantau Kabar Desa untuk pengumuman rilis pertama.', h('a', { class: 'btn secondary', href: '#/kabar' }, 'Lihat Kabar Desa')),
      h('div', { class: 'mt' }, steps));
    return;
  }

  const url = httpsOnly(latest.downloadUrl);
  const shaBtn = latest.sha256 ? h('button', { class: 'btn ghost small', type: 'button', 'aria-label': 'Salin SHA-256', onclick: async () => {
    try { await navigator.clipboard.writeText(latest.sha256); toast('SHA-256 disalin.'); } catch { toast('Gagal menyalin. Salin manual dari kotak di atas.', 'error'); }
  } }, icon('copy', { size: 16 }), 'Salin') : null;
  const older = (all || []).filter(r => r.id !== latest.id);

  mount(view,
    pageHead('Download Game', 'Nature Paradise untuk Windows.'),
    h('section', { class: 'download-hero' },
      h('div', { class: 'dl-main' },
        h('h2', null, `Nature Paradise ${latest.version}`),
        h('p', null, `Windows · ${fmtMb(latest.sizeBytes)} · dirilis ${fmtDate(latest.createdAtUtc)}`),
        url ? h('a', { class: 'btn gold big', href: url, target: '_blank', rel: 'noopener noreferrer' }, icon('download', { size: 20 }), 'Download untuk Windows')
          : note('error', h('p', null, 'Tautan unduhan tidak valid.')),
        latest.sha256 ? h('div', { class: 'sha' }, h('span', { class: 'label' }, 'SHA-256'), h('code', null, latest.sha256), shaBtn) : null)),
    h('div', { class: 'grid two' },
      h('div', null,
        h('div', { class: 'card' }, h('h2', null, 'Catatan rilis'), latest.notes ? renderMarkdown(latest.notes) : h('p', { class: 'muted' }, 'Tidak ada catatan untuk versi ini.')),
        older.length ? h('div', { class: 'card' }, h('h2', null, 'Versi sebelumnya'),
          h('ul', { class: 'older' }, older.map(r => h('li', null,
            h('strong', null, r.version), h('span', { class: 'muted' }, ` · ${fmtDate(r.createdAtUtc)} · ${fmtMb(r.sizeBytes)}`), ' ',
            httpsOnly(r.downloadUrl) ? h('a', { href: r.downloadUrl, target: '_blank', rel: 'noopener noreferrer' }, 'Unduh') : null)))) : null),
      steps));
}

// ======================================================================
// Profil warga
// ======================================================================
export async function profile(view, ctx) {
  const username = ctx.params.username;
  let p, fishTotal = null;
  try {
    [p, fishTotal] = await Promise.all([
      api.get(`/api/profiles/${encodeURIComponent(username)}`, { auth: 'optional' }),
      api.get('/api/fish', { auth: false }).then(f => f.length).catch(() => null),
    ]);
  } catch (err) {
    mount(view, err.status === 404 ? empty('Warga tidak ditemukan', `Tidak ada warga bernama "${username}".`, h('a', { class: 'btn secondary', href: '#/forum' }, 'Ke Forum')) : errorNote(err, ctx.rerender));
    return;
  }
  document.title = `${p.username} — Nature Paradise`;
  const me = api.getAccount();
  const box = (value, label) => h('div', { class: 'pstat' }, h('strong', null, value), h('span', null, label));
  mount(view,
    h('section', { class: 'card profile-head' },
      h('span', { class: 'avatar big', 'aria-hidden': 'true' }, p.username.slice(0, 1)),
      h('div', null,
        h('h1', null, p.username, ' ', roleBadge(p.role)),
        h('p', { class: 'muted' }, `Warga sejak ${fmtDate(p.joinedAtUtc)}`, me?.id === p.id ? ' · ini profil Anda' : ''))),
    h('div', { class: 'portal-stats boxed' },
      box(fmtNum(p.threadCount), 'thread'),
      box(fmtNum(p.postCount), 'postingan'),
      box(fmtNum(p.likesReceived), 'suka diterima'),
      box(fishTotal ? `${fmtNum(p.fishSpeciesCaught)}/${fmtNum(fishTotal)}` : fmtNum(p.fishSpeciesCaught), 'jenis ikan ditangkap')),
    h('section', { class: 'card' },
      h('h2', null, 'Thread terbaru'),
      (p.recentThreads || []).length ? h('ul', { class: 'thread-mini' }, p.recentThreads.map(t => h('li', null,
        h('a', { href: `#/forum/utas/${t.id}` }, t.title),
        h('small', null, `${fmtNum(t.replyCount)} balasan · dibuat `, timeEl(t.createdAtUtc)))))
        : empty('Belum ada thread')));
}

// ======================================================================
// Keamanan akun: verifikasi 2 langkah (shown on #/akun)
// ======================================================================
const STAFF_ROLES = ['Owner', 'Admin', 'Moderator'];

/** Card with two-step verification status / setup. Loads its own data. */
export function twoFactorCard(ctx) {
  const acc = api.getAccount();
  const body = h('div', null, loading());
  const card = h('section', { class: 'card', id: 'keamanan' }, h('h2', null, 'Keamanan akun · Verifikasi 2 langkah'), body);

  const draw = async () => {
    let st;
    try { st = await api.get('/api/account/2fa'); } catch (err) { mount(body, errorNote(err, draw)); return; }
    const staffStored = STAFF_ROLES.includes(acc?.accountRole);
    const waitingForSetup = staffStored && acc.role === 'Player';
    if (st.enabled) {
      mount(body,
        h('p', null, h('span', { class: 'badge green' }, 'Aktif'), ` Verifikasi 2 langkah aktif. Sisa kode cadangan: ${fmtNum(st.recoveryCodesLeft)}.`),
        waitingForSetup ? note('info', h('p', null, `Akun Anda berperan ${ROLE_LABELS[acc.accountRole] || acc.accountRole}. Akses pengurus aktif setelah Anda keluar lalu masuk lagi dengan kode verifikasi.`)) : null,
        st.recoveryCodesLeft <= 3 ? note('error', h('p', null, 'Kode cadangan hampir habis. Buat kode baru dari panel admin atau hubungi Pemilik.')) : null);
      return;
    }
    const startBtn = h('button', { class: 'btn', type: 'button' }, 'Aktifkan verifikasi 2 langkah');
    startBtn.addEventListener('click', async () => {
      try {
        const setup = await busy(startBtn, () => api.post('/api/account/2fa/setup', {}), 'Menyiapkan…');
        drawSetup(setup);
      } catch (err) { toast(err.message, 'error'); }
    });
    mount(body,
      (st.required || waitingForSetup) ? note('error', h('p', null, h('strong', null, 'Wajib untuk akun Anda. '),
        `Peran ${ROLE_LABELS[acc.accountRole] || acc.accountRole} baru aktif setelah verifikasi 2 langkah diatur. Sampai saat itu Anda masuk sebagai warga biasa.`)) : null,
      h('p', null, 'Lindungi akun dengan kode dari aplikasi autentikator (Google Authenticator, Microsoft Authenticator, Aegis, dan sejenisnya) setiap kali masuk di web.'),
      startBtn);
  };

  const drawSetup = (setup) => {
    const err = formError();
    const code = h('input', { type: 'text', name: 'code', inputmode: 'numeric', autocomplete: 'one-time-code', maxlength: 8, placeholder: '123456' });
    const enable = h('button', { class: 'btn', type: 'submit' }, 'Aktifkan');
    const copyBtn = h('button', { class: 'btn ghost small', type: 'button', onclick: async () => {
      try { await navigator.clipboard.writeText(setup.secret); toast('Kunci rahasia disalin.'); } catch { toast('Gagal menyalin. Salin manual.', 'error'); }
    } }, icon('copy', { size: 16 }), 'Salin');
    const form = h('form', { class: 'form', novalidate: true },
      h('ol', { class: 'steps' },
        h('li', null, 'Di HP, buka aplikasi autentikator (Google Authenticator, Microsoft Authenticator, dan sejenisnya), tekan ', h('strong', null, '+'), ' lalu pilih ', h('strong', null, 'Pindai kode QR'), '.'),
        h('li', null, 'Arahkan kamera HP ke kode ini:',
          h('div', { class: 'qr-box' }, h('img', { src: setup.qrCodeDataUrl, alt: 'Kode QR verifikasi 2 langkah', width: 220, height: 220 }))),
        h('li', null, 'Ketik kode 6 angka yang muncul di aplikasi, lalu tekan Aktifkan.')),
      h('details', { class: 'manual-key' },
        h('summary', null, 'Tidak bisa memindai? Masukkan kunci secara manual'),
        h('p', null, 'Di aplikasi pilih ', h('strong', null, 'Masukkan kunci penyiapan'), ', jenis ', h('strong', null, 'berbasis waktu'), ', lalu ketik kunci ini langsung di HP:'),
        h('div', { class: 'secret-box' }, h('code', null, setup.secret.replace(/(.{4})/g, '$1 ').trim()), copyBtn),
        h('p', { class: 'muted' }, 'Jangan tempel kunci ini di kolom alamat browser atau mesin pencari: siapa pun yang tahu kunci ini bisa membuat kode verifikasi Anda.')),
      err.el,
      h('div', { class: 'field' }, h('label', { for: 'tf_code' }, 'Kode dari aplikasi'), Object.assign(code, { id: 'tf_code' }), h('span', { class: 'error', 'data-error-for': 'code' })),
      h('div', { class: 'form-actions' }, enable, h('button', { class: 'btn secondary', type: 'button', onclick: draw }, 'Batal')));
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      err.hide();
      const value = code.value.replace(/\s+/g, '');
      if (!/^\d{6}$/.test(value)) { err.show('Isi 6 angka dari aplikasi autentikator.'); return; }
      try {
        const res = await busy(enable, () => api.post('/api/account/2fa/enable', { code: value }), 'Memeriksa…');
        drawCodes(res.recoveryCodes || []);
      } catch (ex) { err.show(ex); code.value = ''; }
    });
    mount(body, form);
    code.focus();
  };

  const drawCodes = (codes) => {
    const staffStored = STAFF_ROLES.includes(acc?.accountRole);
    mount(body,
      note('success', h('p', null, h('strong', null, 'Verifikasi 2 langkah aktif. '), 'Simpan kode cadangan di bawah di tempat aman. Setiap kode hanya bisa dipakai sekali jika HP Anda hilang.')),
      h('ul', { class: 'recovery-codes' }, codes.map(c => h('li', null, h('code', null, c)))),
      h('div', { class: 'form-actions' },
        h('button', { class: 'btn secondary', type: 'button', onclick: async () => {
          try { await navigator.clipboard.writeText(codes.join('\n')); toast('Kode cadangan disalin.'); } catch { toast('Gagal menyalin. Salin manual.', 'error'); }
        } }, 'Salin semua kode'),
        staffStored ? h('button', { class: 'btn', type: 'button', onclick: async () => {
          await api.logout();
          location.hash = '#/masuk?next=' + encodeURIComponent('/akun');
        } }, 'Keluar & masuk lagi untuk akses pengurus') : h('button', { class: 'btn', type: 'button', onclick: draw }, 'Selesai')));
  };

  draw();
  return card;
}
