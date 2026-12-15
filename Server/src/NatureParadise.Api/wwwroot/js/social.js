// Portal Desa social pages: Beranda (stream + side column), status, teman, profil warga, pesan pribadi.
// Everything is drawn with DOM/SVG built in code (no innerHTML), in the soft green theme of css/desa.css.
import * as api from './api.js';
import {
  h, mount, loading, note, errorNote, empty, toast, openDialog, confirmDialog, busy, svg, icon, roleBadge, go,
  fmtNum, fmtGold, fmtDate, fmtRelative, timeEl, formError, showFieldErrors, field,
} from './ui.js';
import { loadItemIcons, itemIconUrl } from './catalog-groups.js';
import * as portal from './portal.js';

const enc = encodeURIComponent;
const opt = (p) => p.catch(() => null);

// ======================================================================
// Villager avatars (flat cartoon portraits drawn in SVG)
// ======================================================================
const SKIN = ['#f8d9b8', '#eab98f', '#c98d62', '#8f5a3a'];
export const AVATARS = [
  { hair: 'messy', hairColor: '#4a2e1c', skin: 1, shirt: '#e39b3f', bg: '#dcecd8', name: 'Petani Muda' },
  { hair: 'long', hairColor: '#7a4a2a', skin: 0, shirt: '#f2d6a2', bg: '#f6e3d6', hat: 'flower', name: 'Penjaga Kebun' },
  { hair: 'short', hairColor: '#5a3a22', skin: 1, shirt: '#8fb878', bg: '#e6efd2', hat: 'straw', name: 'Petani' },
  { hair: 'short', hairColor: '#3a2618', skin: 2, shirt: '#6f97b8', bg: '#d9e8ef', hat: 'beanie', name: 'Pemancing' },
  { hair: 'bun', hairColor: '#2b1d14', skin: 0, shirt: '#d97f7f', bg: '#f5dede', name: 'Koki Desa' },
  { hair: 'messy', hairColor: '#c98a3a', skin: 0, shirt: '#7c9bd1', bg: '#e1e6f5', hat: 'cap', name: 'Penjelajah' },
  { hair: 'pigtails', hairColor: '#a4532f', skin: 1, shirt: '#a3c47a', bg: '#eef3d8', name: 'Tukang Kebun' },
  { hair: 'short', hairColor: '#1f1712', skin: 3, shirt: '#c79a5b', bg: '#efe3cf', hat: 'straw', name: 'Peternak' },
  { hair: 'long', hairColor: '#2b1d14', skin: 2, shirt: '#b48ad0', bg: '#ece2f4', name: 'Pedagang' },
  { hair: 'short', hairColor: '#b8b4ad', skin: 1, shirt: '#7fa36a', bg: '#e4ecdf', name: 'Tetua Desa' },
  { hair: 'bun', hairColor: '#d9a441', skin: 1, shirt: '#5fa59a', bg: '#d8eeea', hat: 'flower', name: 'Pengembara' },
  { hair: 'messy', hairColor: '#4b2f6b', skin: 3, shirt: '#e0b84a', bg: '#f4ecd2', hat: 'cap', name: 'Penyihir Desa' },
];

/** A villager portrait. The index is the player's avatar choice (0–11). */
let avatarSeq = 0;
/** Lighter (amt > 0) or darker (amt < 0) version of a #rrggbb colour. */
function tint(hex, amt) {
  const n = parseInt(hex.slice(1), 16);
  const ch = (v) => Math.round(amt > 0 ? v + (255 - v) * amt : v * (1 + amt));
  return '#' + [n >> 16, (n >> 8) & 255, n & 255].map(v => ch(v).toString(16).padStart(2, '0')).join('');
}

/** Chibi villager portrait: big head, big shiny eyes, layered hair. Built from the preset at <index>. */
export function villagerAvatar(index, size = 40, { cls = '' } = {}) {
  const a = AVATARS[((index % AVATARS.length) + AVATARS.length) % AVATARS.length];
  const skin = SKIN[a.skin];
  const id = `va${++avatarSeq}`;
  const p = (d, fill, extra = {}) => svg('path', { d, fill, ...extra });
  const c = (cx, cy, r, fill, extra = {}) => svg('circle', { cx, cy, r, fill, ...extra });
  const e = (cx, cy, rx, ry, fill, extra = {}) => svg('ellipse', { cx, cy, rx, ry, fill, ...extra });
  const line = (d, stroke, w, extra = {}) => svg('path', { d, fill: 'none', stroke, 'stroke-width': w, 'stroke-linecap': 'round', ...extra });
  const hair = a.hairColor, hairDark = tint(hair, -.28), hairLight = tint(hair, .35);
  const back = {
    short: p('M16 31C14.5 15 23 10 32 10s17.5 5 16 21z', hairDark),
    messy: p('M15.5 31C14 14 23 9 32 9s18 5 16.5 22z', hairDark),
    long: p('M15 30C13 13 22 8.5 32 8.5S51 13 49 30l3 26H12z', hairDark),
    pigtails: [p('M16 31C14.5 15 23 10 32 10s17.5 5 16 21z', hairDark),
      e(12.5, 38, 5.5, 8, hair), e(51.5, 38, 5.5, 8, hair), c(15.5, 30.5, 2, '#f08aa0'), c(48.5, 30.5, 2, '#f08aa0')],
    bun: [c(32, 9.5, 7.5, hair), c(30, 7.5, 2.2, hairLight, { opacity: '.6' }), p('M16 31C14.5 15 23 10.5 32 10.5s17.5 4.5 16 20.5z', hairDark)],
  }[a.hair] || null;
  const front = {
    short: p('M16.6 31C15.4 17 23.5 12 32.5 12 41.5 12 49 17.5 47.4 31c-1.3-3-2.8-5.2-4.6-6.4l-.9 3.6-2.8-5-2.4 4.2-2.6-5.4-2.6 5-2.3-4.6-2.9 4.8-1.9-4.2-2.7 5c-1.6 1.6-2.7 3.4-3.6 5z', hair),
    messy: p('M16.2 31.5C14 16 24 10 33 11c2-2.5 5-3 7-2-1 1 0 2 1 2.8 5 2.4 8 8.8 6.6 19.7l-3.8-6.3-1.3 4-3-5.8-2.4 4.6-2.8-6-2.6 5.4-2.6-5-2.8 5-2.2-4.4-2.5 5.4z', hair),
    long: p('M17 31c-1-11.5 6-17.5 15-17.5S48 19.5 47 31c-2.6-5.6-6.6-8.2-10.8-8.7.9 1.9.8 3.9-.3 5.1-3.9-3.2-8.7-4.2-12.8-1.3-2.4 1.1-4.4 2.8-6.1 4.9z', hair),
    pigtails: p('M17 31c0-10.5 7-16.5 15-16.5S47 20.5 47 31c-2.8-5-6.6-7.8-11-8.4l-4 3.4-4-3.4c-4.4.6-8.2 3.4-11 8.4z', hair),
    bun: p('M17 31c0-10.5 7-16.5 15-16.5S47 20.5 47 31c-3-5.4-7.4-8.4-12-8.6-1.6 1.8-3.2 2.6-5 2.6s-3.4-.8-5-2.6c-4.6.2-9 3.2-12 8.6z', hair),
  }[a.hair];
  const shine = line(a.hair === 'messy' || a.hair === 'short' ? 'M24 17.5c3-2.6 7.5-3.6 12-2.8' : 'M23 19c3-2.8 7.5-3.8 12-3', hairLight, 1.8, { opacity: '.7' });
  const hat = {
    straw: [e(32, 18, 23.5, 5.6, '#e2b95c'), e(32, 17.2, 23.5, 4.6, '#efcf7d'), p('M20.5 17.5c0-11.5 23-11.5 23 0z', '#f2d68c'),
      p('M20.7 14.4h22.6v3.1H20.7z', '#c45a3e'), line('M25 10.5c2-2 5-3 7-3', '#fff3c9', 1.4, { opacity: '.8' })],
    cap: [p('M17.5 22C17.5 8.5 46.5 8.5 46.5 22z', '#d65b4a'), p('M42 20l14.5 2.4-12.6 2.8z', '#b8473a'),
      c(32, 10.6, 1.7, '#b8473a'), line('M23 15c3-3 8-4 12-3.5', '#f08a7a', 1.5, { opacity: '.8' })],
    beanie: [p('M16.5 24C16.5 6.5 47.5 6.5 47.5 24z', '#5c86a8'), svg('rect', { x: 15.5, y: 20.5, width: 33, height: 6, rx: 3, fill: '#4a7091' }),
      c(32, 7.2, 3.6, '#e7eef4'), line('M22 16c3-4 8-5.5 12-5', '#8fb1cc', 1.5, { opacity: '.8' })],
    flower: [c(44.5, 16.5, 3.1, '#f4a6b8'), c(48.2, 19, 3.1, '#f4a6b8'), c(45, 21.8, 3.1, '#f4a6b8'), c(41.2, 19.8, 3.1, '#f4a6b8'), c(44.7, 19.4, 1.9, '#f7d35c')],
  }[a.hat] || null;
  const eye = (x) => [
    e(x, 32.5, 2.9, 3.6, '#2e1d12'), e(x, 33.6, 2.1, 2.1, '#6b4428'),
    c(x + 1, 31.2, 1.15, '#fff'), c(x - .9, 34.2, .55, '#fff', { opacity: '.9' }),
    line(`M${x - 3.2} 30.2q3.2-2.4 6.4 0`, '#2e1d12', 1.1),
  ];
  const brow = (x) => line(`M${x - 2.4} 26.4q2.4-1.5 4.8 0`, hairDark, 1.1, { opacity: '.85' });
  return svg('svg', { viewBox: '0 0 64 64', width: size, height: size, class: `vavatar ${cls}`, 'aria-hidden': 'true' },
    svg('defs', null,
      svg('radialGradient', { id: `${id}f`, cx: '.42', cy: '.36', r: '.75' },
        svg('stop', { offset: 0, 'stop-color': tint(skin, .22) }), svg('stop', { offset: 1, 'stop-color': skin })),
      svg('radialGradient', { id: `${id}b`, cx: '.5', cy: '.3', r: '.85' },
        svg('stop', { offset: 0, 'stop-color': tint(a.bg, .45) }), svg('stop', { offset: 1, 'stop-color': a.bg }))),
    svg('rect', { width: 64, height: 64, fill: `url(#${id}b)` }),
    // Portrait crop: the figure fills the frame like a close-up.
    svg('g', { transform: 'translate(32 40) scale(1.14) translate(-32 -38)' },
    back,
    p('M5 66c1.6-11.5 11.5-17.5 27-17.5S57.4 54.5 59 66z', a.shirt),
    p('M5 66c1.6-11.5 11.5-17.5 27-17.5', 'none', { stroke: tint(a.shirt, .25), 'stroke-width': 1.4, opacity: '.7' }),
    p('M27 42.5h10v7.2c-3 2.3-7 2.3-10 0z', tint(skin, -.12)),
    p('M25 48.4 32 55l7-6.6-3.2-1.4L32 50.6 28.2 47z', '#fff', { opacity: '.88' }),
    c(17.4, 32.5, 3.3, skin), c(46.6, 32.5, 3.3, skin), c(17.6, 32.7, 1.5, tint(skin, -.15)), c(46.4, 32.7, 1.5, tint(skin, -.15)),
    e(32, 31, 15, 15.2, `url(#${id}f)`),
    p('M20 41c3 4 7.2 5.6 12 5.6S41 45 44 41c-3 2.2-7 3.2-12 3.2S23 43.2 20 41z', tint(skin, -.08), { opacity: '.6' }),
    front, shine,
    hat,
    brow(26.3), brow(37.7),
    eye(26.3), eye(37.7),
    e(22.6, 37.4, 3, 1.7, '#f4978a', { opacity: '.5' }), e(41.4, 37.4, 3, 1.7, '#f4978a', { opacity: '.5' }),
    e(32, 36.3, .9, .6, tint(skin, -.25)),
    p('M29.2 38.7q2.8 3.6 5.6 0z', '#9c3f33'), p('M30.6 40.1q1.4.9 2.8 0q-1.4-1-2.8 0z', '#ef8a7c')));
}
/** Older name kept for callers outside this file. */
export const pixelAvatar = villagerAvatar;

/** Gentle landscape for the visitors' Beranda: drifting clouds, swaying trees, a little farmhouse by the pond. */
function farmScene() {
  const p = (d, fill, extra = {}) => svg('path', { d, fill, ...extra });
  const c = (cx, cy, r, fill, extra = {}) => svg('circle', { cx, cy, r, fill, ...extra });
  const cloud = (x, y, cls) => svg('g', { class: `cloud ${cls}` }, c(x, y, 9, '#fff'), c(x + 11, y - 4, 12, '#fff'), c(x + 24, y, 9, '#fff'), svg('rect', { x, y, width: 24, height: 9, fill: '#fff' }));
  const tree = (x, y, s, cls) => svg('g', { class: `tree ${cls}` }, svg('rect', { x: x - 2 * s, y, width: 4 * s, height: 16 * s, rx: 1.5, fill: '#8a5a36' }),
    c(x, y - 4 * s, 12 * s, '#5f9e5c'), c(x - 7 * s, y + 1 * s, 8 * s, '#4f8f50'), c(x + 7 * s, y + 1 * s, 8 * s, '#6aad66'));
  return svg('svg', { viewBox: '0 0 480 220', class: 'farm-scene', preserveAspectRatio: 'xMidYMax slice', 'aria-hidden': 'true' },
    svg('defs', null, svg('linearGradient', { id: 'sky', x1: 0, y1: 0, x2: 0, y2: 1 }, svg('stop', { offset: 0, 'stop-color': '#cfe8f3' }), svg('stop', { offset: 1, 'stop-color': '#eef7ec' }))),
    svg('rect', { width: 480, height: 220, fill: 'url(#sky)' }),
    c(400, 48, 22, '#ffe39a', { class: 'sun' }),
    cloud(40, 50, 'c1'), cloud(250, 34, 'c2'), cloud(350, 70, 'c3'),
    p('M0 140C80 108 160 112 240 132S400 150 480 118V220H0z', '#a9d39a'),
    p('M0 166C110 140 220 150 300 160S430 168 480 150V220H0z', '#8cc47f'),
    tree(54, 118, 1, 't1'), tree(96, 128, .8, 't2'), tree(430, 112, 1.1, 't3'),
    svg('g', { class: 'house' },
      p('M300 120h64v42h-64z', '#f3e3c4'), p('M292 122l40-28 40 28z', '#c8664b'), p('M326 140h12v22h-12z', '#8a5a36'),
      p('M306 132h12v10h-12z', '#9fd2e8'), p('M346 132h12v10h-12z', '#9fd2e8'), p('M352 98h8v14h-8z', '#9c8b7b')),
    svg('g', { class: 'smoke' }, c(356, 90, 4, '#ffffffcc'), c(360, 80, 5, '#ffffffaa'), c(355, 68, 6, '#ffffff88')),
    svg('ellipse', { cx: 180, cy: 186, rx: 70, ry: 16, fill: '#7cc3d6' }),
    svg('ellipse', { cx: 168, cy: 182, rx: 26, ry: 4, fill: '#a7dbe8', class: 'ripple' }),
    Array.from({ length: 14 }, (_, i) => svg('g', { class: `crop d${i % 3}` },
      p(`M${250 + i * 15} 200v-12`, 'none', { stroke: '#4f8f50', 'stroke-width': 2, 'stroke-linecap': 'round' }),
      svg('ellipse', { cx: 250 + i * 15, cy: 186, rx: 4, ry: 5, fill: i % 2 ? '#6aad66' : '#e7b04a' }))),
    p('M0 220h480v-14c-80 6-160 4-240-2S80 198 0 206z', '#79b56c'));
}

function px(cls, ...children) { return h('section', { class: `px-panel ${cls}` }, ...children); }

const MOODS = {
  senang: { label: 'lagi senang', color: '#e2b54a' },
  panen: { label: 'lagi panen', color: '#6a9a46' },
  mancing: { label: 'lagi mancing', color: '#3b6fa8' },
  masak: { label: 'lagi masak', color: '#d98b2b' },
  ternak: { label: 'urus ternak', color: '#a8743f' },
  semangat: { label: 'semangat!', color: '#d9483b' },
  lelah: { label: 'capek', color: '#8c8c8c' },
  sedih: { label: 'lagi sedih', color: '#6b7fa8' },
};
const moodChip = (m) => MOODS[m] ? h('span', { class: 'px-mood', style: `--mood:${MOODS[m].color}` }, MOODS[m].label) : null;

const nameLink = (p) => h('span', { class: 'px-name' }, h('a', { href: `#/warga/${enc(p.username)}` }, p.username), roleBadge(p.role) ? [' ', roleBadge(p.role)] : null);

/** Avatar with an optional green "online" dot. */
const avatarWrap = (index, size, online = false) => h('span', { class: `avatar-wrap ${online ? 'online' : ''}` }, villagerAvatar(index, size));

// ======================================================================
// Chat watcher: one long poll shared by the nav badge and the chat page
// ======================================================================
const chatListeners = new Set();
let chatState = { latestId: 0, unread: 0, groupLatestId: 0 };
let chatLoop = null;

export function chatUnread() { return chatState.unread; }

/** Calls fn({latestId, unread}) whenever messages arrive or are read. Returns an unsubscribe function. */
export function watchChat(fn) {
  chatListeners.add(fn);
  queueMicrotask(() => { if (chatListeners.has(fn)) fn(chatState); });
  if (!chatLoop) chatLoop = runChatLoop();
  return () => chatListeners.delete(fn);
}

async function runChatLoop() {
  let first = true, failures = 0;
  while (chatListeners.size && api.isLoggedIn()) {
    try {
      const next = await api.get(`/api/chat/updates?after=${chatState.latestId}&unread=${first ? -1 : chatState.unread}&wait=${!first}&groupAfter=${first ? -1 : chatState.groupLatestId}`);
      failures = 0;
      const changed = first || next.latestId !== chatState.latestId || next.unread !== chatState.unread || next.groupLatestId !== chatState.groupLatestId;
      chatState = next;
      first = false;
      if (changed) chatListeners.forEach(fn => { try { fn(chatState); } catch { /* a listener's problem stays its own */ } });
    } catch {
      failures++;
      await new Promise(r => setTimeout(r, Math.min(30_000, 2000 * failures)));
    }
  }
  chatLoop = null;
  chatState = { latestId: 0, unread: 0, groupLatestId: 0 };
}

// ======================================================================
// Beranda
// ======================================================================
const FEEDS = { untukmu: ['Untukmu', 'all'], mengikuti: ['Mengikuti', 'following'], disimpan: ['Disimpan', 'saved'] };

export async function home(view, ctx) {
  if (!api.isLoggedIn()) return guestHome(view);
  const tab = FEEDS[ctx.query.get('tab')] ? ctx.query.get('tab') : 'untukmu';
  const streamHolder = h('div', null, loading('Memuat kabar…'));
  const side = h('aside', { class: 'home-side', 'aria-label': 'Teman dan koleksi' });

  mount(view, h('div', { class: 'home' },
    h('section', { class: 'home-main' },
      pageHead('Beranda'),
      h('nav', { class: 'feed-tabs', 'aria-label': 'Pilih kabar' },
        Object.entries(FEEDS).map(([key, [label]]) => h('a', {
          href: key === 'untukmu' ? '#/' : `#/?tab=${key}`, class: key === tab ? 'active' : '', 'aria-current': key === tab ? 'page' : null,
        }, label))),
      streamHolder),
    side));

  stream(streamHolder, { feed: FEEDS[tab][1], compose: tab !== 'disimpan' });
  homeSide(side, ctx);
}

/** Page title with the leafy branch from the design. */
function pageHead(title, ...extra) {
  // A leafy branch growing along the heading line: leaves alternate sides and get smaller towards the tip.
  const leaves = [[96, 22, -150, 1.15], [100, 13, -40, 1.1], [108, 19, -130, 1], [112, 10, -30, .95], [119, 15, -110, .9],
    [123, 7, -20, .85], [129, 11, -80, .75], [88, 27, -160, 1], [92, 19, -60, .95], [134, 7, -50, .6]];
  const leaf = ([x, y, rot, sc], i) => svg('g', { transform: `translate(${x} ${y}) rotate(${rot}) scale(${sc})`, class: 'sprig-leaf', style: `--d:${i * 60}ms` },
    svg('path', { d: 'M0 0C3-4.6 9.5-5.6 14 0 9.5 5.6 3 4.6 0 0z', fill: i % 2 ? '#7fbb72' : '#9dcd8d' }),
    svg('path', { d: 'M0 0H12', stroke: '#5f9e5c', 'stroke-width': .8, 'stroke-linecap': 'round' }));
  return h('header', { class: 'home-head' },
    h('h1', null, title), ...extra,
    svg('svg', { class: 'home-sprig', viewBox: '0 0 150 40', 'aria-hidden': 'true' },
      svg('path', { d: 'M2 36C50 37 84 32 104 22S130 9 140 5', fill: 'none', stroke: '#5f9e5c', 'stroke-width': 1.8, 'stroke-linecap': 'round' }),
      leaves.map(leaf)));
}

function guestHome(view) {
  const stats = h('div', { class: 'guest-stats' });
  mount(view,
    h('section', { class: 'guest-hero' },
      farmScene(),
      h('div', { class: 'guest-hero-text' },
        h('p', { class: 'kicker' }, 'Portal Desa'),
        h('h1', null, 'Selamat datang di Nature Paradise'),
        h('p', null, 'Bagikan kabar panen dan foto gameplay, ikuti teman sedesa, kirim pesan, dan belanja di Pasar Online.'),
        h('div', { class: 'actions' },
          h('a', { class: 'btn big', href: '#/daftar' }, 'Daftar gratis'),
          h('a', { class: 'btn big secondary', href: '#/masuk' }, 'Masuk'),
          h('a', { class: 'btn big ghost', href: '#/download' }, icon('download', { size: 20 }), ' Download game')))),
    stats,
    h('div', { class: 'guest-features' },
      feature('bubble', 'Kabar Desa', 'Tulis status, unggah foto gameplay, dan ajak warga lain main bareng.'),
      feature('users', 'Teman', 'Ikuti pemain lain dan lihat siapa yang sedang online.'),
      feature('trophy', 'Koleksi & Tantangan', 'Pamerkan koleksimu dan selesaikan tantangan mingguan.')));
  opt(api.get('/api/portal/stats', { auth: false })).then(s => {
    if (!s) return stats.remove();
    const item = (v, l) => h('div', { class: 'guest-stat' }, h('strong', null, v), h('span', null, l));
    mount(stats, item(fmtNum(s.residents), 'warga'), item(fmtNum(s.activeToday), 'aktif hari ini'), item(fmtNum(s.tradesToday), 'transaksi pasar'),
      item(fmtGold(s.treasury), 'Kas Desa'), s.latestVersion ? item(`v${s.latestVersion}`, 'versi game') : null);
  });
}

const feature = (ico, title, text) => h('article', { class: 'guest-feature' },
  h('span', { class: 'guest-feature-ico' }, icon(ico, { size: 28 })), h('h2', null, title), h('p', null, text));

// ---------- Side column ----------
function homeSide(side, ctx) {
  const friends = h('div', null, loading());
  const collection = h('div', null, loading());
  const challenge = h('div', null, loading());
  const me = api.getAccount();
  mount(side,
    playerSearch(),
    h('section', { class: 'side-block' }, h('h2', null, 'Teman Online'), friends),
    h('section', { class: 'side-block' },
      h('div', { class: 'side-head' }, h('h2', null, 'Koleksi Pemain'), h('a', { href: `#/warga/${enc(me.username)}` }, 'Lihat Semua')), collection),
    h('section', { class: 'side-block' }, h('h2', { class: 'with-ico' }, leafIcon(), 'Tantangan Mingguan'), challenge),
    newsBlock());

  api.get('/api/players/me/home').then(d => {
    if (!ctx.alive()) return;
    mount(friends, friendsList(d));
    mount(collection, collectionGrid(d.collection));
    mount(challenge, challengeBox(d.challenge));
  }).catch(err => { mount(friends, errorNote(err)); collection.replaceChildren(); challenge.replaceChildren(); });
}

const leafIcon = () => svg('svg', { viewBox: '0 0 24 24', width: 26, height: 26, 'aria-hidden': 'true' },
  svg('path', { d: 'M12 20c0-6-3-10-9-10 0 6 3 10 9 10z', fill: '#8cc47f' }), svg('path', { d: 'M12 20c0-7 3.5-12 10-12 0 7-3.5 12-10 12z', fill: '#5f9e5c' }));

function playerSearch() {
  const input = h('input', { type: 'search', placeholder: 'Cari pemain', 'aria-label': 'Cari pemain', autocomplete: 'off' });
  const results = h('ul', { class: 'search-results', hidden: true });
  let timer;
  input.addEventListener('input', () => {
    clearTimeout(timer);
    timer = setTimeout(async () => {
      const q = input.value.trim();
      if (q.length < 2) { results.hidden = true; return; }
      const r = await opt(api.get(`/api/players?q=${enc(q)}`));
      results.hidden = false;
      mount(results, r?.players.length
        ? r.players.map(p => h('li', null, h('a', { href: `#/warga/${enc(p.username)}` }, villagerAvatar(p.avatar, 36), h('strong', null, p.username), roleBadge(p.role))))
        : h('li', { class: 'none' }, 'Tidak ada pemain dengan nama itu.'));
    }, 250);
  });
  input.addEventListener('keydown', (e) => { if (e.key === 'Escape') { results.hidden = true; } });
  document.addEventListener('click', (e) => { if (!input.parentElement?.contains(e.target)) results.hidden = true; });
  return h('div', { class: 'player-search' }, icon('search', { size: 22 }), input, results);
}

const seenText = (f) => f.online ? (f.where === 'game' ? 'Main game' : 'Di portal')
  : f.lastSeenUtc ? `Aktif ${fmtRelative(f.lastSeenUtc)}` : 'Belum terlihat';

const friendRow = (f, extra = null) => h('li', { class: `friend ${f.online ? 'is-online' : ''}` },
  h('a', { class: 'friend-link', href: `#/warga/${enc(f.player.username)}` },
    avatarWrap(f.player.avatar, 64, f.online),
    h('span', { class: 'friend-text' }, h('strong', null, f.player.username), h('small', null, seenText(f)))),
  extra);

function friendsList(d) {
  if (!d.friends.length) {
    return h('div', { class: 'friends-empty' },
      h('p', { class: 'muted' }, 'Kamu belum mengikuti siapa pun. Ikuti warga lain supaya kabar dan status online mereka muncul di sini.'),
      d.suggestions.length ? [h('h3', null, 'Warga aktif minggu ini'),
        h('ul', { class: 'friends' }, d.suggestions.map(f => friendRow(f, followButton(f.player.username, false, { small: true }))))] : null);
  }
  const online = d.friends.filter(f => f.online).length;
  return [
    h('p', { class: 'friends-count' }, online ? `${online} sedang online` : 'Belum ada yang online', ' · ', h('a', { href: '#/teman' }, `${fmtNum(d.followingCount)} teman`)),
    h('ul', { class: 'friends' }, d.friends.map(f => friendRow(f))),
  ];
}

function collectionGrid(c) {
  const empty = !c;
  c = c || { pets: 0, badges: 0, fishCaught: 0, fishTotal: 0, crops: 0, tools: 0, rareItems: 0 };
  const item = (ico, cls, label, value, title) => h('div', { class: `coll-item ${cls}`, title },
    h('span', { class: 'coll-ico' }, icon(ico, { size: 30 })), h('span', { class: 'coll-label' }, label), h('strong', null, value));
  return h('div', { class: 'collection' },
    item('paw', 'pet', 'Peliharaan', fmtNum(c.pets), 'Peliharaan yang sudah jinak'),
    item('trophy', 'badge', 'Badge Juara', fmtNum(c.badges), 'Rekor ikan terbesar yang kamu pegang di Buku Ikan'),
    item('fish', 'fish', 'Ikan', c.fishTotal ? `${fmtNum(c.fishCaught)}/${fmtNum(c.fishTotal)}` : fmtNum(c.fishCaught), 'Jenis ikan yang pernah ditangkap'),
    item('plant', 'crop', 'Tanaman', fmtNum(c.crops), 'Jenis hasil panen yang pernah dijual atau ada di tas'),
    item('can', 'tool', 'Peralatan', fmtNum(c.tools), 'Alat yang sudah dimiliki'),
    item('gem', 'rare', 'Item Langka', fmtNum(c.rareItems), 'Jenis hasil panen mutasi yang pernah didapat'),
    empty ? h('p', { class: 'muted coll-note' }, 'Main game sampai tersimpan otomatis, lalu koleksimu terisi di sini.') : null);
}

function challengeBox(c) {
  const pct = Math.round(Math.min(1, c.progress / c.target) * 100);
  const days = Math.max(1, Math.ceil((new Date(c.endsAtUtc) - Date.now()) / 86_400_000));
  const done = c.progress >= c.target;
  const num = (v) => c.key === 'gold' ? fmtNum(v) : String(v);
  return h('div', { class: `challenge ${done ? 'done' : ''}` },
    h('p', { class: 'challenge-title' }, c.title),
    h('div', { class: 'challenge-row' },
      h('div', { class: 'challenge-track', role: 'progressbar', 'aria-valuemin': 0, 'aria-valuemax': c.target, 'aria-valuenow': c.progress, 'aria-label': c.title },
        h('span', { style: `--w:${pct}%` })),
      h('strong', null, `${num(c.progress)}/${num(c.target)}`)),
    h('small', { class: 'muted' }, done ? 'Selesai! Tantangan baru muncul Senin depan.' : `${c.hint} Sisa ${days} hari.`));
}

function newsBlock() {
  const list = h('ul', { class: 'news-list' }, h('li', null, loading()));
  const row = (ico, title, href, sub) => h('li', null, h('a', { href },
    h('span', { class: 'news-ico' }, icon(ico, { size: 22 })), h('span', { class: 'news-text' }, h('strong', null, title), sub ? h('small', null, sub) : null),
    icon('chevron', { size: 20, cls: 'ico-svg go' })));
  opt(api.get('/api/articles?kind=news&page=0', { auth: 'optional' })).then(res => {
    const items = (res?.items || []).slice(0, 3);
    mount(list,
      items.length ? items.map(a => row('megaphone', a.title, `#/kabar/${enc(a.slug)}`, fmtDate(a.publishedAtUtc || a.updatedAtUtc))) : row('megaphone', 'Semua kabar desa', '#/kabar'),
      row('alert', 'Lapor Bug', '#/forum/laporan-bug', 'Temukan masalah di game?'));
  });
  return h('section', { class: 'side-block' }, h('h2', null, 'Kabar Desa'), list);
}

/** "Ikuti" / "Mengikuti" toggle. */
function followButton(username, following, { small = false, onChange } = {}) {
  const btn = h('button', { type: 'button', class: `btn ${small ? 'small' : ''} ${following ? 'secondary' : ''} follow-btn`, 'aria-pressed': String(following) },
    following ? 'Mengikuti' : 'Ikuti');
  btn.addEventListener('click', async () => {
    const next = btn.getAttribute('aria-pressed') !== 'true';
    try {
      const r = await busy(btn, () => api.put(`/api/players/${enc(username)}/follow`, { follow: next }), '…');
      btn.setAttribute('aria-pressed', String(next));
      btn.textContent = next ? 'Mengikuti' : 'Ikuti';
      btn.classList.toggle('secondary', next);
      onChange?.(next, r.followers);
    } catch (err) { toast(err.message, 'error'); }
  });
  return btn;
}

// ---------- Stream ----------
const EMPTY = {
  all: ['Belum ada kabar', 'Jadilah yang pertama menulis kabar hari ini!'],
  following: ['Belum ada kabar dari teman', 'Ikuti warga lain lewat "Cari pemain" atau profil mereka.'],
  saved: ['Belum ada yang disimpan', 'Tekan "Simpan" pada status untuk membacanya lagi nanti.'],
  author: ['Belum ada status', ''],
};

async function stream(holder, { feed = 'all', author = null, compose = true } = {}) {
  const url = (before) => `/api/stream?feed=${feed}${author ? `&author=${enc(author)}` : ''}${before ? `&before=${enc(before)}` : ''}`;
  let page;
  try { page = await api.get(url()); }
  catch (err) { mount(holder, errorNote(err, () => stream(holder, { feed, author, compose }))); return; }

  const list = h('div', { class: 'feed' });
  const more = h('button', { class: 'btn secondary load-more', type: 'button' }, 'Muat kabar lama');
  let next = page.nextBefore;
  const add = (items) => items.forEach(s => list.append(statusCard(s)));
  add(page.items);
  more.hidden = !next;
  more.addEventListener('click', async () => {
    try {
      const res = await busy(more, () => api.get(url(next)), 'Memuat…');
      add(res.items); next = res.nextBefore; more.hidden = !next;
    } catch (err) { toast(err.message, 'error'); }
  });

  const [title, hint] = EMPTY[author ? 'author' : feed];
  const emptyEl = page.items.length ? null : empty(title, hint);
  mount(holder,
    compose ? composer(page, (s) => { list.prepend(statusCard(s, { fresh: true })); emptyEl?.remove(); }) : null,
    list, emptyEl, more);
}

function composer(page, onPosted) {
  if (!page.canPost) return note('info', h('p', null, page.postBlockedReason || 'Kamu belum bisa menulis status.'));
  let invite = false, file = null, previewUrl = null;
  const text = h('textarea', { rows: 1, maxlength: 500, placeholder: 'Apa kabar desamu?', 'aria-label': 'Tulis status' });
  const count = h('small', { class: 'count', hidden: true }, '0/500');
  const fileInput = h('input', { type: 'file', accept: 'image/png,image/jpeg,image/webp', class: 'visually-hidden', tabindex: '-1' });
  const photoBtn = h('button', { type: 'button', class: 'tool-btn' }, icon('image', { size: 22 }), h('span', null, 'Foto Gameplay'));
  const inviteBtn = h('button', { type: 'button', class: 'tool-btn', 'aria-pressed': 'false' }, icon('users', { size: 22 }), h('span', null, 'Ajak Main'));
  const preview = h('div', { class: 'compose-preview', hidden: true });
  const inviteTag = h('p', { class: 'invite-tag', hidden: true }, icon('users', { size: 18 }), ' Ajakan main bareng — warga lain bisa langsung mengirimimu pesan.');
  const send = h('button', { class: 'btn send', type: 'submit' }, 'Kirim');
  const me = h('span', { class: 'me-avatar' }, villagerAvatar(0, 62));
  opt(api.get('/api/players/me/settings')).then(s => { if (s) mount(me, villagerAvatar(s.avatar, 62)); });

  const clearPhoto = () => {
    file = null; fileInput.value = ''; preview.hidden = true; preview.replaceChildren();
    if (previewUrl) URL.revokeObjectURL(previewUrl);
    previewUrl = null;
  };
  photoBtn.addEventListener('click', () => fileInput.click());
  fileInput.addEventListener('change', () => {
    const f = fileInput.files?.[0];
    if (!f) return;
    if (f.size > 2 * 1024 * 1024) { toast('Foto maksimal 2 MB.', 'error'); fileInput.value = ''; return; }
    clearPhoto();
    file = f; previewUrl = URL.createObjectURL(f);
    mount(preview, h('img', { src: previewUrl, alt: 'Foto yang akan dikirim' }),
      h('button', { type: 'button', class: 'remove', 'aria-label': 'Hapus foto', onclick: clearPhoto }, icon('close', { size: 18 })));
    preview.hidden = false;
  });
  inviteBtn.addEventListener('click', () => {
    invite = !invite;
    inviteBtn.setAttribute('aria-pressed', String(invite));
    inviteTag.hidden = !invite;
    text.placeholder = invite ? 'Mau main apa? Contoh: Ayo mancing bareng di danau jam 8 malam!' : 'Apa kabar desamu?';
    text.focus();
  });
  text.addEventListener('input', () => {
    count.textContent = `${text.value.length}/500`; count.hidden = text.value.length < 400;
    text.style.height = ''; text.style.height = `${Math.min(220, text.scrollHeight)}px`;
  });

  const form = h('form', { class: 'composer' },
    h('div', { class: 'compose-row' }, me, h('div', { class: 'compose-box' }, text, inviteTag, preview)),
    h('div', { class: 'compose-tools' }, photoBtn, inviteBtn, fileInput, h('span', { class: 'grow' }), count, send));
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!text.value.trim() && !file) { text.focus(); return; }
    try {
      let body;
      if (file) {
        body = new FormData();
        body.append('body', text.value); body.append('kind', invite ? 'invite' : 'status'); body.append('image', file);
      } else body = { body: text.value, kind: invite ? 'invite' : 'status' };
      const s = await busy(send, () => api.post('/api/stream', body), 'Mengirim…');
      text.value = ''; text.style.height = ''; count.hidden = true;
      clearPhoto();
      if (invite) inviteBtn.click();
      onPosted(s);
    } catch (err) { toast(err.message, 'error'); }
  });
  text.addEventListener('keydown', (e) => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) form.requestSubmit(); });
  return form;
}

function statusCard(s, { fresh = false, expanded = false } = {}) {
  const me = api.getAccount();
  const staff = api.isStaff();
  const mine = s.author.id === me?.id;
  const count = (n) => h('b', { class: 'n', hidden: !n }, fmtNum(n));
  const likeCount = count(s.likeCount);
  const commentCount = count(s.commentCount);
  const likeBtn = h('button', { class: `act like ${s.likedByMe ? 'on' : ''}`, type: 'button', 'aria-pressed': String(s.likedByMe) },
    icon('heart', { size: 22 }), h('span', null, 'Suka'), likeCount);
  const commentBtn = h('button', { class: 'act', type: 'button', 'aria-expanded': String(expanded) }, icon('bubble', { size: 22 }), h('span', null, 'Komentar'), commentCount);
  const shareBtn = h('button', { class: 'act', type: 'button' }, icon('share', { size: 22 }), h('span', null, 'Bagikan'));
  const saveBtn = h('button', { class: `act save ${s.savedByMe ? 'on' : ''}`, type: 'button', 'aria-pressed': String(s.savedByMe) },
    icon('bookmark', { size: 22 }), h('span', null, s.savedByMe ? 'Disimpan' : 'Simpan'));

  const commentsEl = h('div', { class: 'comments' }, s.comments.map(c => commentEl(c, s)));
  const showAll = h('button', { class: 'more-link', type: 'button', hidden: s.commentCount <= s.comments.length }, `Lihat semua ${fmtNum(s.commentCount)} komentar`);
  const input = h('input', { type: 'text', maxlength: 300, placeholder: 'Tulis komentar…', 'aria-label': 'Tulis komentar' });
  const commentForm = h('form', { class: 'comment-form' }, input, h('button', { class: 'btn small', type: 'submit' }, 'Kirim'));
  const thread = h('div', { class: 'spost-thread', hidden: !expanded && !s.comments.length }, commentsEl, showAll, commentForm);
  commentForm.hidden = !expanded;

  const loadAll = async () => {
    const all = await busy(showAll, () => api.get(`/api/stream/${s.id}/comments`), 'Memuat…');
    mount(commentsEl, all.map(c => commentEl(c, s)));
    showAll.hidden = true;
  };
  likeBtn.addEventListener('click', async () => {
    const like = likeBtn.getAttribute('aria-pressed') !== 'true';
    likeBtn.classList.toggle('on', like); likeBtn.setAttribute('aria-pressed', String(like));
    if (like) { likeBtn.classList.remove('pop'); void likeBtn.offsetWidth; likeBtn.classList.add('pop'); }
    try {
      const r = await api.put(`/api/stream/${s.id}/like`, { like });
      likeCount.textContent = fmtNum(r.likeCount); likeCount.hidden = !r.likeCount;
    } catch (err) { likeBtn.classList.toggle('on', !like); likeBtn.setAttribute('aria-pressed', String(!like)); toast(err.message, 'error'); }
  });
  commentBtn.addEventListener('click', () => {
    thread.hidden = false; commentForm.hidden = false; commentBtn.setAttribute('aria-expanded', 'true');
    input.focus();
  });
  shareBtn.addEventListener('click', async () => {
    const url = `${location.origin}/#/status/${s.id}`;
    try {
      if (navigator.share) await navigator.share({ title: `Kabar dari ${s.author.username}`, url });
      else { await navigator.clipboard.writeText(url); toast('Tautan status disalin.'); }
    } catch (err) { if (err?.name !== 'AbortError') toast('Tautan: ' + url); }
  });
  saveBtn.addEventListener('click', async () => {
    const save = saveBtn.getAttribute('aria-pressed') !== 'true';
    try {
      await api.put(`/api/stream/${s.id}/save`, { save });
      saveBtn.setAttribute('aria-pressed', String(save)); saveBtn.classList.toggle('on', save);
      saveBtn.querySelector('span').textContent = save ? 'Disimpan' : 'Simpan';
      toast(save ? 'Status disimpan. Lihat di tab Disimpan.' : 'Dihapus dari simpanan.');
    } catch (err) { toast(err.message, 'error'); }
  });
  showAll.addEventListener('click', () => loadAll().catch(err => toast(err.message, 'error')));
  commentForm.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!input.value.trim()) return;
    try {
      const c = await busy(commentForm.querySelector('button'), () => api.post(`/api/stream/${s.id}/comments`, { body: input.value }), '…');
      input.value = '';
      commentsEl.append(commentEl(c, s, true));
      s.commentCount++; commentCount.textContent = fmtNum(s.commentCount); commentCount.hidden = false;
    } catch (err) { toast(err.message, 'error'); }
  });

  const image = s.imageUrl ? h('button', { type: 'button', class: 'spost-img', 'aria-label': 'Perbesar foto',
    onclick: () => openDialog(`Foto dari ${s.author.username}`, () => ({ body: h('img', { class: 'photo-full', src: s.imageUrl, alt: s.body || 'Foto gameplay' }) })) },
  h('img', { src: s.imageUrl, alt: s.body ? `Foto: ${s.body.slice(0, 80)}` : 'Foto gameplay', loading: 'lazy' })) : null;

  const card = h('article', { class: `spost ${fresh ? 'fresh' : ''} ${s.isHidden ? 'is-hidden' : ''} ${s.kind === 'invite' ? 'invite' : ''}` },
    h('a', { href: `#/warga/${enc(s.author.username)}`, class: 'spost-avatar', tabindex: '-1', 'aria-hidden': 'true' }, villagerAvatar(s.author.avatar, 66)),
    h('div', { class: 'spost-main' },
      h('header', { class: 'spost-head' },
        h('div', { class: 'spost-who' }, nameLink(s.author), h('span', { class: 'meta' }, ' · ', h('a', { href: `#/status/${s.id}` }, timeEl(s.createdAtUtc))),
          s.isHidden ? h('span', { class: 'meta' }, ' · disembunyikan') : null, moodChip(s.mood)),
        menu([
          s.canDelete ? ['Hapus status', async () => {
            if (!await confirmDialog('Hapus status?', 'Status, foto, dan semua komentarnya akan dihapus.', { confirmText: 'Hapus', danger: true })) return;
            try { await api.del(`/api/stream/${s.id}`); card.classList.add('gone'); setTimeout(() => card.remove(), 300); } catch (err) { toast(err.message, 'error'); }
          }] : null,
          ['Salin tautan', () => navigator.clipboard.writeText(`${location.origin}/#/status/${s.id}`).then(() => toast('Tautan status disalin.'), () => toast('Tautan tidak bisa disalin.', 'error'))],
          !mine ? ['Laporkan', () => reportDialog('status', s.id)] : null,
          staff && !mine ? [s.isHidden ? 'Tampilkan lagi (pengurus)' : 'Sembunyikan (pengurus)', async () => {
            try { await api.put(`/api/staff/social/status/${s.id}/hidden`, { hidden: !s.isHidden }); s.isHidden = !s.isHidden; card.classList.toggle('is-hidden', s.isHidden); toast(s.isHidden ? 'Status disembunyikan.' : 'Status ditampilkan.'); } catch (err) { toast(err.message, 'error'); }
          }] : null,
        ])),
      s.kind === 'invite' ? h('div', { class: 'invite-banner' }, icon('users', { size: 18 }), h('span', null, 'Ajak main bareng'),
        !mine ? h('a', { class: 'btn small', href: `#/pesan/${enc(s.author.username)}` }, 'Ikut main') : null) : null,
      s.body ? h('p', { class: 'spost-body' }, s.body) : null,
      image,
      h('div', { class: 'spost-actions' }, likeBtn, commentBtn, shareBtn, saveBtn),
      thread));
  if (expanded && s.commentCount > s.comments.length) loadAll().catch(() => {});
  return card;
}

function commentEl(c, status, fresh = false) {
  const me = api.getAccount();
  const el = h('div', { class: `comment ${fresh ? 'fresh' : ''} ${c.isHidden ? 'is-hidden' : ''}` },
    h('a', { href: `#/warga/${enc(c.author.username)}`, tabindex: '-1', 'aria-hidden': 'true' }, villagerAvatar(c.author.avatar, 34)),
    h('div', { class: 'comment-body' },
      h('div', null, nameLink(c.author), ' ', h('small', null, fmtRelative(c.createdAtUtc))),
      h('p', null, c.body)),
    menu([
      c.canDelete || status.author.id === me?.id ? ['Hapus', async () => {
        try { await api.del(`/api/stream/comments/${c.id}`); el.remove(); } catch (err) { toast(err.message, 'error'); }
      }] : null,
      c.author.id !== me?.id ? ['Laporkan', () => reportDialog('comment', c.id)] : null,
    ], true));
  return el;
}

// ---------- One status (shared link) ----------
export async function statusPage(view, ctx) {
  let s;
  try { s = await api.get(`/api/stream/${enc(ctx.params.id)}`); }
  catch (err) {
    mount(view, err.status === 404 ? empty('Status tidak ditemukan', 'Mungkin sudah dihapus pemiliknya.', h('a', { class: 'btn secondary', href: '#/' }, 'Ke Beranda')) : errorNote(err, ctx.rerender));
    return;
  }
  document.title = `Status ${s.author.username} — Nature Paradise`;
  mount(view, h('div', { class: 'single-status' },
    h('a', { class: 'back-link', href: '#/' }, '‹ Kembali ke Beranda'),
    h('div', { class: 'feed' }, statusCard(s, { expanded: true }))));
}

// ---------- Teman ----------
export async function friendsPage(view, ctx) {
  const tab = ctx.query.get('tab') === 'pengikut' ? 'pengikut' : 'mengikuti';
  let d;
  try { d = await api.get('/api/players/me/friends'); } catch (err) { mount(view, errorNote(err, ctx.rerender)); return; }
  const list = tab === 'pengikut' ? d.followers : d.following;
  mount(view, h('div', { class: 'friends-page' },
    pageHead('Teman'),
    h('nav', { class: 'feed-tabs' },
      h('a', { href: '#/teman', class: tab === 'mengikuti' ? 'active' : '' }, `Mengikuti (${fmtNum(d.following.length)})`),
      h('a', { href: '#/teman?tab=pengikut', class: tab === 'pengikut' ? 'active' : '' }, `Pengikut (${fmtNum(d.followers.length)})`)),
    h('div', { class: 'friends-tools' }, playerSearch()),
    list.length
      ? h('ul', { class: 'friends big' }, list.map(f => friendRow(f, h('span', { class: 'friend-actions' },
        f.followsMe && f.followedByMe ? h('span', { class: 'mutual' }, 'Saling mengikuti') : null,
        h('a', { class: 'btn small ghost', href: `#/pesan/${enc(f.player.username)}` }, 'Pesan'),
        followButton(f.player.username, f.followedByMe, { small: true })))))
      : empty(tab === 'pengikut' ? 'Belum ada pengikut' : 'Belum mengikuti siapa pun',
        tab === 'pengikut' ? 'Tulis status dan foto gameplay supaya warga lain mengenalmu.' : 'Cari pemain di atas, atau tekan "Ikuti" di profil mereka.')));
}

// ---------- Notifikasi (menyusul) ----------
export async function notificationsPage(view) {
  mount(view, h('div', { class: 'friends-page' },
    pageHead('Notifikasi'),
    empty('Segera hadir', 'Nanti di sini muncul suka, komentar, pengikut baru, dan ajakan main untukmu.',
      h('a', { class: 'btn secondary', href: '#/' }, 'Kembali ke Beranda'))));
}

const mini = (label, value) => [h('dt', null, label), h('dd', null, value)];
function bar(label, value, max, text) {
  const pct = Math.max(0, Math.min(100, Math.round((value / max) * 100)));
  return h('div', { class: 'px-bar' }, h('div', { class: 'px-bar-label' }, h('span', null, label), h('strong', null, text)),
    h('div', { class: 'px-bar-track', role: 'progressbar', 'aria-valuemin': 0, 'aria-valuemax': max, 'aria-valuenow': value, 'aria-label': label },
      h('span', { class: 'px-bar-fill', style: `--w:${pct}%` })));
}

function heart() {
  return svg('svg', { viewBox: '0 0 9 8', width: 18, height: 16, class: 'px-heart', 'shape-rendering': 'crispEdges', 'aria-hidden': 'true' },
    svg('path', { d: 'M1 0h2v1h1v1h1V1h1V0h2v1h1v3H8v1H7v1H6v1H5v1H4V7H3V6H2V5H1V4H0V1h1z', fill: 'currentColor' }));
}

/** Small "⋯" menu; items are [label, fn] pairs (nulls are skipped). */
function menu(items, small = false) {
  const list = items.filter(Boolean);
  if (!list.length) return null;
  const pop = h('div', { class: 'px-menu-pop', hidden: true, role: 'menu' },
    list.map(([label, fn]) => h('button', { type: 'button', role: 'menuitem', onclick: () => { pop.hidden = true; fn(); } }, label)));
  const btn = h('button', { class: `px-menu-btn ${small ? 'small' : ''}`, type: 'button', 'aria-label': 'Pilihan', 'aria-haspopup': 'true',
    onclick: (e) => { e.stopPropagation(); document.querySelectorAll('.px-menu-pop').forEach(p => { if (p !== pop) p.hidden = true; }); pop.hidden = !pop.hidden; } }, '⋯');
  return h('div', { class: 'px-menu' }, btn, pop);
}
document.addEventListener('click', () => document.querySelectorAll('.px-menu-pop').forEach(p => { p.hidden = true; }));

function reportDialog(type, id) {
  openDialog('Laporkan', (close) => {
    const reason = h('select', { name: 'reason' }, h('option', { value: 'spam' }, 'Spam / iklan'), h('option', { value: 'kasar' }, 'Kasar / menghina'), h('option', { value: 'lainnya' }, 'Lainnya'));
    const noteInput = h('input', { name: 'note', maxlength: 300, placeholder: 'Opsional' });
    const err = formError();
    const form = h('form', { class: 'form' },
      h('p', { class: 'muted' }, 'Pengurus desa akan memeriksa laporanmu. Identitasmu tidak ditunjukkan ke yang dilaporkan.'),
      field('Alasan', reason), field('Catatan', noteInput), err.el,
      h('div', { class: 'dialog-actions' }, h('button', { class: 'btn secondary', type: 'button', onclick: close }, 'Batal'), h('button', { class: 'btn danger', type: 'submit' }, 'Kirim laporan')));
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      try { await busy(form.querySelector('[type=submit]'), () => api.post('/api/social/reports', { targetType: type, targetId: String(id), reason: reason.value, note: noteInput.value })); toast('Laporan terkirim. Terima kasih!'); close(); }
      catch (ex) { err.show(ex.message); }
    });
    return { body: form };
  });
}

const convItem = (c) => h('li', { class: c.unread ? 'unread' : '' },
  h('a', { href: `#/pesan/${enc(c.with.username)}` },
    villagerAvatar(c.with.avatar, 36),
    h('span', { class: 'px-conv-text' },
      h('strong', null, c.with.username),
      h('small', null, c.lastMine ? 'Kamu: ' : '', c.lastMessage)),
    h('span', { class: 'px-conv-meta' }, h('small', null, fmtRelative(c.lastMessageAtUtc)), c.unread ? h('span', { class: 'px-badge' }, c.unread) : null)));

// ======================================================================
// Grup diskusi
// ======================================================================
const GROUP_ICONS = { leaf: 'Daun', sprout: 'Tunas', fish: 'Ikan', apple: 'Buah', paw: 'Ternak', flower: 'Bunga', trophy: 'Juara', home: 'Rumah' };
const groupBadge = (name, size = 36) => h('span', { class: `grp-ico grp-${name}`, style: `--s:${size}px`, 'aria-hidden': 'true' }, icon(GROUP_ICONS[name] ? name : 'leaf', { size: Math.round(size * .55) }));

const groupItem = (g) => h('li', { class: g.unread ? 'unread' : '' },
  h('a', { href: `#/pesan/grup/${g.id}` },
    groupBadge(g.icon, 36),
    h('span', { class: 'px-conv-text' },
      h('strong', null, g.name, h('span', { class: 'grp-count' }, ` · ${fmtNum(g.memberCount)}`)),
      h('small', null, g.lastMine ? 'Kamu: ' : g.lastSender ? `${g.lastSender}: ` : '', g.lastMessage)),
    h('span', { class: 'px-conv-meta' }, h('small', null, fmtRelative(g.lastMessageAtUtc)), g.unread ? h('span', { class: 'px-badge' }, g.unread) : null)));

function iconPicker(current) {
  let value = GROUP_ICONS[current] ? current : 'leaf';
  const el = h('div', { class: 'grp-icons', role: 'radiogroup', 'aria-label': 'Ikon grup' });
  const draw = () => mount(el, Object.entries(GROUP_ICONS).map(([k, label]) =>
    h('button', { type: 'button', class: `grp-icon-opt ${k === value ? 'on' : ''}`, role: 'radio', 'aria-checked': String(k === value), title: label,
      onclick: () => { value = k; draw(); } }, groupBadge(k, 40))));
  draw();
  return { el, value: () => value };
}

/** Choose players: search by name, or tap someone you follow. */
function memberPicker({ exclude = [] } = {}) {
  const chosen = new Map();
  const skip = new Set(exclude.map(n => n.toLowerCase()));
  const chips = h('div', { class: 'grp-chips' });
  const input = h('input', { type: 'search', placeholder: 'Cari nama warga…', 'aria-label': 'Cari warga untuk ditambahkan' });
  const results = h('ul', { class: 'grp-results' });
  const friends = h('div', { class: 'grp-friends' });
  const pick = (p) => {
    if (skip.has(p.username.toLowerCase())) return;
    if (chosen.has(p.username)) chosen.delete(p.username); else chosen.set(p.username, p);
    drawChips(); drawFriends();
  };
  const drawChips = () => mount(chips, chosen.size
    ? [...chosen.values()].map(p => h('button', { type: 'button', class: 'grp-chip', title: 'Hapus dari pilihan', onclick: () => pick(p) },
      villagerAvatar(p.avatar, 24), h('span', null, p.username), h('b', { 'aria-hidden': 'true' }, '×')))
    : h('small', { class: 'muted' }, 'Belum ada yang dipilih.'));
  let followList = [];
  const drawFriends = () => {
    const list = followList.filter(p => !skip.has(p.username.toLowerCase()));
    mount(friends, list.length ? [h('small', { class: 'muted' }, 'Yang kamu ikuti'), h('div', { class: 'grp-friend-row' },
      list.slice(0, 12).map(p => h('button', { type: 'button', class: `grp-friend ${chosen.has(p.username) ? 'on' : ''}`, onclick: () => pick(p) },
        villagerAvatar(p.avatar, 40), h('span', null, p.username))))] : null);
  };
  opt(api.get('/api/players/me/friends')).then(f => { followList = (f?.following || []).map(x => x.player); drawFriends(); });
  let timer;
  input.addEventListener('input', () => {
    clearTimeout(timer);
    timer = setTimeout(async () => {
      const q = input.value.trim();
      if (q.length < 2) { results.replaceChildren(); return; }
      const r = await opt(api.get(`/api/players?q=${enc(q)}`));
      const me = api.getAccount()?.username?.toLowerCase();
      const found = (r?.players || []).filter(p => p.username.toLowerCase() !== me && !skip.has(p.username.toLowerCase()));
      mount(results, found.length ? found.map(p => h('li', null, h('button', { type: 'button', onclick: () => { pick(p); input.value = ''; results.replaceChildren(); input.focus(); } },
        villagerAvatar(p.avatar, 28), h('strong', null, p.username), roleBadge(p.role), h('span', { class: 'grp-add' }, chosen.has(p.username) ? '✓' : '+'))))
        : h('li', { class: 'muted px-none' }, 'Tidak ditemukan.'));
    }, 250);
  });
  drawChips();
  return { el: h('div', { class: 'grp-picker' }, chips, input, results, friends), selected: () => [...chosen.keys()] };
}

function createGroupDialog() {
  openDialog('Buat grup diskusi', (close) => {
    const err = formError();
    const name = h('input', { name: 'name', maxlength: 40, required: true, placeholder: 'Mis. Petani Kubis Desa Timur', autofocus: true });
    const icons = iconPicker('leaf');
    const members = memberPicker();
    const form = h('form', { class: 'grp-form', novalidate: true },
      field('Nama grup', name), h('div', { class: 'field' }, h('span', { class: 'label' }, 'Ikon'), icons.el),
      h('div', { class: 'field' }, h('span', { class: 'label' }, 'Anggota'), members.el), err.el);
    const create = h('button', { class: 'btn', type: 'button' }, 'Buat grup');
    create.addEventListener('click', async () => {
      err.hide();
      if (name.value.trim().length < 3) { err.show('Nama grup minimal 3 karakter.'); name.focus(); return; }
      if (!members.selected().length) { err.show('Pilih minimal satu anggota.'); return; }
      try {
        const g = await busy(create, () => api.post('/api/chat/groups', { name: name.value, icon: icons.value(), members: members.selected() }), 'Membuat…');
        close();
        toast(`Grup "${g.name}" dibuat.`);
        go(`/pesan/grup/${g.id}`);
      } catch (ex) { showFieldErrors(form, ex); err.show(ex.message); }
    });
    return { body: form, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), create] };
  });
}

function groupInfoDialog(data, ctx) {
  openDialog('Info grup', (close) => {
    const meName = api.getAccount()?.username;
    const body = h('div', { class: 'grp-info' });
    const err = formError();
    const after = (msg) => { close(); if (msg) toast(msg); ctx.rerender(); };

    let settings = null;
    if (data.isOwner) {
      const name = h('input', { name: 'name', maxlength: 40, value: data.name });
      const icons = iconPicker(data.icon);
      const save = h('button', { class: 'btn small', type: 'button' }, 'Simpan');
      save.addEventListener('click', async () => {
        err.hide();
        try { await busy(save, () => api.put(`/api/chat/groups/${data.id}`, { name: name.value, icon: icons.value() }), 'Menyimpan…'); after('Grup diperbarui.'); }
        catch (ex) { err.show(ex.message); }
      });
      settings = h('section', null, h('h3', null, 'Nama & ikon'), field('Nama grup', name), icons.el, h('div', { class: 'grp-row-end' }, save));
    }

    const members = h('ul', { class: 'grp-members' }, data.members.map(m => h('li', null,
      h('a', { href: `#/warga/${enc(m.player.username)}` }, avatarWrap(m.player.avatar, 40, m.online),
        h('span', { class: 'grp-member-text' }, h('strong', null, m.player.username), h('small', null, m.isOwner ? 'Pengelola grup' : m.online ? 'Sedang online' : `Bergabung ${fmtDate(m.joinedAtUtc)}`))),
      data.isOwner && m.player.username !== meName
        ? h('button', { class: 'btn small ghost danger-text', type: 'button', onclick: async (e) => {
          if (!await confirmDialog('Keluarkan anggota?', `${m.player.username} akan dikeluarkan dari grup ini.`, { confirmText: 'Keluarkan', danger: true })) return;
          try { await api.del(`/api/chat/groups/${data.id}/members/${enc(m.player.username)}`); after(`${m.player.username} dikeluarkan.`); }
          catch (ex) { toast(ex.message, 'error'); }
        } }, 'Keluarkan') : null)));

    const picker = memberPicker({ exclude: data.members.map(m => m.player.username) });
    const add = h('button', { class: 'btn small', type: 'button' }, 'Tambahkan');
    add.addEventListener('click', async () => {
      err.hide();
      if (!picker.selected().length) { err.show('Pilih pemain yang mau ditambahkan.'); return; }
      try {
        const r = await busy(add, () => api.post(`/api/chat/groups/${data.id}/members`, { usernames: picker.selected() }), 'Menambahkan…');
        if (r.skipped.length) toast(`Tidak bisa menambahkan: ${r.skipped.map(s => `${s.username} (${s.reason})`).join(', ')}`, r.added.length ? 'ok' : 'error');
        if (r.added.length) after(`${r.added.join(', ')} ditambahkan.`);
      } catch (ex) { err.show(ex.message); }
    });

    const leave = h('button', { class: 'btn secondary danger-text', type: 'button' }, 'Keluar dari grup');
    leave.addEventListener('click', async () => {
      const others = data.members.length - 1;
      const text = others === 0 ? 'Kamu anggota terakhir, jadi grup ini akan terhapus.'
        : data.isOwner ? 'Pengelolaan grup pindah ke anggota yang paling lama bergabung.' : 'Kamu tidak akan menerima pesan grup ini lagi.';
      if (!await confirmDialog('Keluar dari grup?', text, { confirmText: 'Keluar', danger: true })) return;
      try { await api.del(`/api/chat/groups/${data.id}/members/${enc(meName)}`); close(); toast('Kamu keluar dari grup.'); go('/pesan'); }
      catch (ex) { toast(ex.message, 'error'); }
    });
    const remove = data.isOwner ? h('button', { class: 'btn danger', type: 'button' }, 'Hapus grup') : null;
    remove?.addEventListener('click', async () => {
      if (!await confirmDialog('Hapus grup?', `Grup "${data.name}" dan semua pesannya akan dihapus untuk semua anggota. Ini tidak bisa dibatalkan.`, { confirmText: 'Hapus grup', danger: true })) return;
      try { await api.del(`/api/chat/groups/${data.id}`); close(); toast('Grup dihapus.'); go('/pesan'); }
      catch (ex) { toast(ex.message, 'error'); }
    });

    mount(body,
      h('div', { class: 'grp-info-head' }, groupBadge(data.icon, 56), h('div', null, h('strong', null, data.name), h('small', { class: 'muted' }, `${fmtNum(data.members.length)} anggota`))),
      settings,
      h('section', null, h('h3', null, `Anggota (${fmtNum(data.members.length)})`), members),
      h('section', null, h('h3', null, 'Tambah anggota'), picker.el, h('div', { class: 'grp-row-end' }, add)),
      err.el);
    return { body, actions: [leave, remove, h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Tutup')].filter(Boolean) };
  });
}

async function groupThread(pane, id, ctx) {
  let data;
  try { data = await api.get(`/api/chat/groups/${enc(id)}`); }
  catch (err) {
    mount(pane, err.status === 404 ? empty('Grup tidak ditemukan', 'Grup ini sudah dihapus, atau kamu bukan anggotanya lagi.', h('a', { class: 'btn secondary', href: '#/pesan' }, 'Kembali ke Pesan')) : errorNote(err));
    return null;
  }
  document.title = `${data.name} — Pesan — Nature Paradise`;
  const box = h('div', { class: 'px-msgs', 'aria-live': 'polite' });
  const older = h('button', { class: 'px-link', type: 'button', hidden: !data.hasOlder }, 'Muat pesan lama');
  const text = h('textarea', { rows: 1, maxlength: 1000, placeholder: `Kirim pesan ke ${data.name}…`, 'aria-label': 'Tulis pesan' });
  const send = h('button', { class: 'btn gold', type: 'submit' }, 'Kirim');
  const form = h('form', { class: 'px-chat-form' }, text, send);
  const blockedNote = h('p', { class: 'px-chat-blocked', hidden: data.canSend }, data.sendBlockedReason || '');
  form.hidden = !data.canSend;
  const sub = h('small', { class: 'grp-sub' });
  const title = h('strong', null, data.name);
  const badge = h('span', null, groupBadge(data.icon, 42));
  let lastId = 0;

  const drawHead = (d) => {
    title.textContent = d.name;
    mount(badge, groupBadge(d.icon, 42));
    const online = d.members.filter(m => m.online).length;
    sub.textContent = `${fmtNum(d.members.length)} anggota${online ? ` · ${fmtNum(online)} online` : ''}`;
  };
  // Consecutive messages from the same person share one name label.
  const draw = (messages, { prepend = false } = {}) => {
    let prev = prepend ? null : box.lastElementChild?.dataset.sender;
    const els = messages.map(m => {
      if (m.kind === 'system') { prev = null; return h('div', { class: 'px-sys', dataset: { id: m.id } }, h('span', null, m.body)); }
      const showName = !m.mine && prev !== m.sender.username;
      prev = m.sender.username;
      const text = m.isHidden ? 'Pesan ini disembunyikan pengurus.' : m.fromBlocked ? 'Pesan dari pemain yang kamu blokir.' : m.body;
      const bubble = h('div', { class: `px-msg ${m.mine ? 'mine' : ''} ${m.isHidden || m.fromBlocked ? 'is-hidden' : ''}` },
        showName ? h('a', { class: 'px-from', href: `#/warga/${enc(m.sender.username)}` }, m.sender.username) : null,
        h('p', null, text),
        h('small', null, fmtRelative(m.createdAtUtc)),
        !m.mine && !m.isHidden && !m.fromBlocked ? h('button', { class: 'px-msg-report', type: 'button', title: 'Laporkan pesan', 'aria-label': 'Laporkan pesan', onclick: () => reportDialog('groupmessage', m.id) }, '!') : null);
      if (m.mine) return h('div', { class: 'px-row mine', dataset: { id: m.id, sender: m.sender.username } }, bubble);
      return h('div', { class: 'px-row', dataset: { id: m.id, sender: m.sender.username } },
        showName ? h('a', { href: `#/warga/${enc(m.sender.username)}`, tabindex: '-1', 'aria-hidden': 'true' }, villagerAvatar(m.sender.avatar, 32)) : h('span', { class: 'px-row-gap' }),
        bubble);
    });
    if (prepend) box.prepend(...els); else box.append(...els);
    messages.forEach(m => { lastId = Math.max(lastId, m.id); });
  };
  drawHead(data);
  draw(data.messages);

  older.addEventListener('click', async () => {
    const first = box.firstElementChild?.dataset.id;
    try {
      const res = await busy(older, () => api.get(`/api/chat/groups/${enc(id)}?before=${first}`), 'Memuat…');
      draw(res.messages, { prepend: true }); older.hidden = !res.hasOlder;
    } catch (err) { toast(err.message, 'error'); }
  });
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!text.value.trim()) return;
    try {
      const m = await busy(send, () => api.post(`/api/chat/groups/${enc(id)}/messages`, { body: text.value }), '…');
      text.value = ''; text.style.height = '';
      draw([m]); box.lastElementChild?.classList.add('fresh');
      box.scrollTop = box.scrollHeight;
    } catch (err) { toast(err.message, 'error'); }
  });
  text.addEventListener('keydown', (e) => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); form.requestSubmit(); } });
  text.addEventListener('input', () => { text.style.height = ''; text.style.height = `${Math.min(140, text.scrollHeight)}px`; });

  const info = h('button', { class: 'btn small secondary grp-info-btn', type: 'button', title: 'Anggota dan pengaturan grup', onclick: () => groupInfoDialog(data, ctx) },
    icon('users', { size: 18 }), h('span', null, 'Info grup'));
  mount(pane,
    h('header', { class: 'px-chat-head' },
      h('a', { class: 'px-back', href: '#/pesan', 'aria-label': 'Kembali ke daftar pesan' }, '◀'),
      h('button', { class: 'px-chat-who grp-who', type: 'button', onclick: () => groupInfoDialog(data, ctx) }, badge, h('span', { class: 'grp-title' }, title, sub)),
      info),
    older, box, blockedNote, form);
  box.scrollTop = box.scrollHeight;
  opt(api.post(`/api/chat/groups/${enc(id)}/read`));
  text.focus();

  return {
    async refresh() {
      if (!pane.isConnected) return;
      let res;
      try { res = await api.get(`/api/chat/groups/${enc(id)}`); }
      catch (err) {
        // Removed from the group, or it was deleted, while it was open.
        if (err.status === 404) { toast('Kamu sudah tidak ada di grup ini.', 'error'); go('/pesan'); }
        return;
      }
      data = res;
      drawHead(res);
      const nearBottom = box.scrollHeight - box.scrollTop - box.clientHeight < 80;
      const fresh = res.messages.filter(m => m.id > lastId);
      if (!fresh.length) return;
      box.replaceChildren(); lastId = 0; draw(res.messages);
      box.lastElementChild?.classList.add('fresh');
      if (nearBottom || fresh.some(m => m.mine)) box.scrollTop = box.scrollHeight;
      if (fresh.some(m => !m.mine)) opt(api.post(`/api/chat/groups/${enc(id)}/read`));
    },
  };
}

// ======================================================================
// Profil warga
// ======================================================================
export async function profilePage(view, ctx) {
  const username = ctx.params.username;
  if (!api.isLoggedIn()) return portal.profile(view, ctx); // visitors keep the public forum profile
  let p, icons;
  try { [p, icons] = await Promise.all([api.get(`/api/players/${enc(username)}`), loadItemIcons().catch(() => new Set())]); }
  catch (err) {
    mount(view, err.status === 404 ? empty('Warga tidak ditemukan', `Tidak ada warga bernama "${username}".`, h('a', { class: 'btn secondary', href: '#/' }, 'Ke Beranda')) : errorNote(err, ctx.rerender));
    return;
  }
  document.title = `${p.player.username} — Nature Paradise`;
  const g = p.game;
  const actions = h('div', { class: 'px-profile-actions' },
    p.isMe
      ? h('button', { class: 'btn secondary', type: 'button', onclick: () => settingsDialog(ctx.rerender) }, icon('gear', { size: 18 }), ' Atur profil')
      : [
        p.blockedByMe ? null : followButton(p.player.username, p.followedByMe, { onChange: (_, n) => { followersEl.textContent = fmtNum(n); } }),
        p.canMessage ? h('a', { class: 'btn secondary', href: `#/pesan/${enc(p.player.username)}` }, icon('bubble', { size: 18 }), ' Kirim pesan')
          : h('span', { class: 'px-muted-chip', title: p.messageBlockedReason || '' }, p.messageBlockedReason || 'Tidak bisa dikirimi pesan'),
        h('button', { class: 'btn secondary', type: 'button', onclick: () => toggleBlock(p, ctx) }, p.blockedByMe ? 'Buka blokir' : 'Blokir'),
      ]);

  const followersEl = h('strong', null, fmtNum(p.followers));
  const head = h('section', { class: 'px-profile-head' },
    h('div', { class: 'px-profile-sky', 'aria-hidden': 'true' }, h('span', { class: 'cloud a' }), h('span', { class: 'cloud b' })),
    h('div', { class: 'px-profile-main' },
      h('div', { class: 'px-profile-avatar' }, avatarWrap(p.player.avatar, 112, p.online)),
      h('div', { class: 'px-profile-id' },
        h('h1', null, p.player.username, ' ', roleBadge(p.player.role)),
        h('p', { class: 'muted' }, `Warga sejak ${fmtDate(p.joinedAtUtc)}`, p.isPrivate ? ' · profil tertutup' : '', p.isBanned ? ' · akun diblokir' : ''),
        h('p', { class: 'follow-counts' }, followersEl, ' pengikut · ', h('strong', null, fmtNum(p.following)), ' mengikuti',
          p.online ? h('span', { class: 'online-tag' }, ' · sedang online') : null),
        p.bio ? h('p', { class: 'px-bio' }, '“', p.bio, '”') : null),
      actions));

  if (p.isPrivate && !p.isMe && !g && !api.isStaff()) {
    mount(view, head, px('locked', h('div', { class: 'px-lock' }, icon('lock', { size: 40 })), h('h2', null, 'Profil ini tertutup'),
      h('p', { class: 'muted' }, `${p.player.username} memilih untuk tidak menampilkan profilnya.`)));
    return;
  }

  const statusHolder = h('div', null, loading());
  mount(view, head,
    p.isMe && p.isPrivate ? note('info', h('p', null, 'Profilmu tertutup: hanya kamu dan pengurus desa yang bisa melihatnya.')) : null,
    g ? gameSections(p, g, icons) : px('nosave', h('h2', null, 'Belum ada data game'), h('p', { class: 'muted' },
      p.isMe ? 'Mainkan Nature Paradise dan pastikan sudah masuk dengan akun ini; progres tersimpan ke cloud otomatis.' : 'Warga ini belum menyimpan permainannya ke cloud.')),
    h('div', { class: 'px-profile-cols' },
      px('activity', h('h2', null, icon('chat', { size: 18 }), ' Status ', p.player.username), statusHolder),
      px('forum-stats', h('h2', null, icon('users', { size: 18 }), ' Aktivitas'),
        h('dl', { class: 'px-mini-stats' }, mini('Status', fmtNum(p.statusCount)), mini('Post forum', fmtNum(p.forumPosts))))));
  stream(statusHolder, { author: p.player.username, compose: false });
}

function gameSections(p, g, icons) {
  const tile = (ico, label, value, sub) => h('div', { class: 'px-tile' }, h('span', { class: 'px-tile-ico' }, icon(ico, { size: 22 })),
    h('strong', null, value ?? '—'), h('span', null, label), sub ? h('small', null, sub) : null);
  const hidden = (what) => h('p', { class: 'muted px-hidden-note' }, icon('lock', { size: 16 }), ` ${what} disembunyikan oleh pemain.`);
  return h('div', { class: 'px-game' },
    px('prog',
      h('h2', null, icon('sprout', { size: 18 }), ' Progres'),
      g.day == null && !p.isMe ? hidden('Progres') : h('div', null,
        bar('Level Desa', g.villageLevel ?? 1, 4, `Lv.${g.villageLevel ?? 1} / 4`),
        bar('Level Memancing', g.fishingLevel ?? 1, 10, `Lv.${g.fishingLevel ?? 1}`),
        h('div', { class: 'px-tiles' },
          tile('home', 'Hari bermain', g.day != null ? `ke-${fmtNum(g.day)}` : null),
          tile('home', 'Rumah', g.houseLevel != null ? `Lv.${g.houseLevel}` : null),
          tile('folder', 'Tas', g.backpackLevel != null ? `Lv.${g.backpackLevel}` : null),
          tile('fish', 'Jenis ikan', g.fishSpecies != null ? fmtNum(g.fishSpecies) : null),
          tile('scroll', 'Quest selesai', g.questsCompleted != null ? fmtNum(g.questsCompleted) : null, g.questsActive ? `${fmtNum(g.questsActive)} sedang jalan` : null),
          tile('coins', 'Gold', g.gold != null ? fmtGold(g.gold) : (p.isMe ? '—' : 'rahasia'))),
        h('small', { class: 'muted' }, 'Terakhir disimpan ', timeEl(g.lastPlayedUtc)))),
    px('love',
      h('h2', null, heart(), ' Pernikahan'),
      g.marriage
        ? h('p', null, `Menikah dengan ${g.marriage.partnerName} sejak ${fmtDate(g.marriage.sinceUtc)}`)
        : h('div', { class: 'px-soon' }, h('strong', null, 'Lajang'), h('small', null, 'Fitur pernikahan segera hadir di game. Statusnya akan muncul di sini.'))),
    px('animals',
      h('h2', null, icon('paw', { size: 18 }), ' Hewan'),
      g.animals == null ? hidden('Daftar hewan') : h('div', null,
        h('h3', null, 'Ternak'),
        g.animals.length ? h('div', { class: 'px-chips' }, g.animals.map(a => h('span', { class: 'px-chip' }, `${a.key} × ${fmtNum(a.count)}`))) : h('p', { class: 'muted' }, 'Belum punya ternak.'),
        h('h3', null, 'Peliharaan'),
        g.companions?.length ? h('div', { class: 'px-chips' }, g.companions.map(a => h('span', { class: 'px-chip' }, `${a.key} × ${fmtNum(a.count)}`))) : h('p', { class: 'muted' }, 'Belum ada peliharaan jinak.'))),
    px('tools',
      h('h2', null, icon('wrench', { size: 18 }), ' Alat'),
      g.tools == null ? hidden('Level alat') : g.tools.length
        ? h('ul', { class: 'px-tool-list' }, g.tools.map(t => h('li', null, h('span', null, t.tool), h('span', { class: 'px-pips', 'aria-label': `Level ${t.level}` },
          Array.from({ length: Math.max(t.level, 5) }, (_, i) => h('i', { class: i < t.level ? 'on' : '' }))))))
        : h('p', { class: 'muted' }, 'Semua alat masih level awal.')),
    px('bag wide',
      h('h2', null, icon('store', { size: 18 }), ' Isi Tas'),
      g.bag == null ? hidden('Isi tas') : g.bag.length
        ? h('div', { class: 'px-bag' }, g.bag.map(b => {
          const url = itemIconUrl(icons, { itemId: b.itemId, iconVersion: b.iconVersion });
          return h('div', { class: 'px-slot', title: `${b.name} × ${b.count}` },
            url ? h('img', { src: url, alt: b.name, loading: 'lazy', width: 40, height: 40 }) : h('span', { class: 'px-slot-q' }, '?'),
            h('span', { class: 'px-slot-n' }, fmtNum(b.count)));
        }))
        : h('p', { class: 'muted' }, 'Tasnya kosong.')));
}

async function toggleBlock(p, ctx) {
  const block = !p.blockedByMe;
  if (block && !await confirmDialog(`Blokir ${p.player.username}?`, 'Kalian tidak bisa saling mengirim pesan, dan statusnya tidak muncul lagi di Stream-mu. Bisa dibuka kapan saja.', { confirmText: 'Blokir', danger: true })) return;
  try { await api.put(`/api/chat/blocks/${enc(p.player.username)}`, { blocked: block }); toast(block ? 'Pemain diblokir.' : 'Blokir dibuka.'); ctx.rerender(); }
  catch (err) { toast(err.message, 'error'); }
}

export function settingsDialog(onSaved) {
  openDialog('Atur profil', (close) => {
    const body = h('div', null, loading());
    api.get('/api/players/me/settings').then(s => {
      let avatar = s.avatar;
      const picks = h('div', { class: 'px-avatar-pick', role: 'radiogroup', 'aria-label': 'Pilih avatar' },
        AVATARS.map((a, i) => h('button', { type: 'button', role: 'radio', 'aria-checked': String(i === avatar), title: a.name,
          onclick: (e) => { avatar = i; picks.querySelectorAll('button').forEach(b => b.setAttribute('aria-checked', String(b === e.currentTarget))); } },
        villagerAvatar(i, 48))));
      const bio = h('input', { name: 'bio', maxlength: 160, value: s.bio, placeholder: 'Contoh: Petani kubis dari ujung desa' });
      const vis = h('select', { name: 'visibility' }, h('option', { value: 'players', selected: s.visibility === 'players' }, 'Semua warga yang masuk'), h('option', { value: 'private', selected: s.visibility === 'private' }, 'Hanya aku (tertutup)'));
      const check = (name, label, value) => h('label', { class: 'px-check' }, h('input', { type: 'checkbox', name, checked: value }), h('span', null, label));
      const err = formError();
      const form = h('form', { class: 'form px-settings' },
        h('fieldset', null, h('legend', null, 'Avatar'), picks),
        field('Bio singkat', bio, 'Maksimal 160 karakter.'),
        field('Siapa yang bisa melihat profilku', vis),
        h('fieldset', null, h('legend', null, 'Yang ditampilkan'),
          check('showProgress', 'Progres (level desa, hari, rumah, quest, alat)', s.showProgress),
          check('showGold', 'Jumlah gold', s.showGold),
          check('showAnimals', 'Hewan ternak & peliharaan', s.showAnimals),
          check('showInventory', 'Isi tas', s.showInventory)),
        h('fieldset', null, h('legend', null, 'Pesan'), check('allowMessages', 'Warga lain boleh mengirimiku pesan', s.allowMessages)),
        err.el,
        h('div', { class: 'dialog-actions' }, h('button', { class: 'btn secondary', type: 'button', onclick: close }, 'Batal'), h('button', { class: 'btn gold', type: 'submit' }, 'Simpan')));
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const f = form.elements;
        try {
          await busy(form.querySelector('[type=submit]'), () => api.put('/api/players/me/settings', {
            bio: bio.value, avatar, visibility: vis.value, showGold: f.showGold.checked, showInventory: f.showInventory.checked,
            showAnimals: f.showAnimals.checked, showProgress: f.showProgress.checked, allowMessages: f.allowMessages.checked,
          }));
          window.dispatchEvent(new CustomEvent('np:avatar', { detail: avatar }));
          toast('Profil disimpan.'); close(); onSaved?.();
        } catch (ex) { showFieldErrors(form, ex); err.show(ex.message); }
      });
      mount(body, form);
    }).catch(ex => mount(body, errorNote(ex)));
    return { body };
  });
}

// ======================================================================
// Pesan pribadi
// ======================================================================
export async function chatPage(view, ctx) {
  const groupId = ctx.params.id || null;
  const target = groupId ? null : ctx.params.username || null;
  const list = h('ul', { class: 'px-convs' });
  const search = h('input', { type: 'search', placeholder: 'Cari warga untuk diajak ngobrol…', 'aria-label': 'Cari warga' });
  const results = h('ul', { class: 'px-convs results', hidden: true });
  const pane = h('section', { class: 'px-panel px-chat-pane' });

  const newGroup = h('button', { class: 'btn small grp-new', type: 'button', title: 'Buat grup diskusi', onclick: () => createGroupDialog() },
    icon('users', { size: 18 }), h('span', null, 'Grup baru'));
  mount(view, h('div', { class: `px-chat ${target || groupId ? 'has-thread' : ''}` },
    h('aside', { class: 'px-panel px-chat-list' },
      h('div', { class: 'px-list-head' }, h('h1', { class: 'px-title' }, icon('scroll', { size: 20 }), ' Pesan'), newGroup),
      h('div', { class: 'px-search' }, icon('search', { size: 18 }), search),
      results, list),
    pane));

  let timer;
  search.addEventListener('input', () => {
    clearTimeout(timer);
    timer = setTimeout(async () => {
      const q = search.value.trim();
      if (q.length < 2) { results.hidden = true; return; }
      const r = await opt(api.get(`/api/players?q=${enc(q)}`));
      results.hidden = false;
      mount(results, r?.players.length ? r.players.map(p => h('li', null, h('a', { href: `#/pesan/${enc(p.username)}` }, villagerAvatar(p.avatar, 32), h('strong', null, p.username), roleBadge(p.role))))
        : h('li', { class: 'muted px-none' }, 'Tidak ada warga dengan nama itu.'));
    }, 250);
  });

  const loadList = async () => {
    const [convs, groups] = await Promise.all([opt(api.get('/api/chat/conversations')), opt(api.get('/api/chat/groups'))]);
    if (!convs && !groups) return;
    // Private chats and groups in one list, newest activity first.
    const items = [
      ...(convs || []).map(c => ({ at: c.lastMessageAtUtc, el: convItem(c), active: c.with.username.toLowerCase() === target?.toLowerCase() })),
      ...(groups || []).map(g => ({ at: g.lastMessageAtUtc, el: groupItem(g), active: g.id === groupId })),
    ].sort((a, b) => (b.at > a.at ? 1 : b.at < a.at ? -1 : 0));
    items.forEach(i => { if (i.active) i.el.classList.add('active'); });
    mount(list, items.length ? items.map(i => i.el)
      : h('li', { class: 'muted px-none' }, 'Belum ada percakapan. Cari warga, atau buat grup untuk diskusi bareng.'));
  };

  let thread = null;
  if (groupId) thread = await groupThread(pane, groupId, ctx);
  else if (target) thread = await chatThread(pane, target);
  else mount(pane, h('div', { class: 'px-chat-empty' }, villagerAvatar(0, 96, { cls: 'bob' }), h('h2', null, 'Pilih percakapan'),
    h('p', { class: 'muted' }, 'Cari nama warga untuk mengobrol berdua, atau buat grup untuk diskusi bareng.'),
    h('button', { class: 'btn', type: 'button', onclick: () => createGroupDialog() }, icon('users', { size: 18 }), ' Buat grup')));
  await loadList();

  const stop = watchChat(async () => {
    if (!ctx.alive()) { stop(); return; }
    await loadList();
    await thread?.refresh();
  });
}

async function chatThread(pane, username) {
  let data;
  try { data = await api.get(`/api/chat/with/${enc(username)}`); }
  catch (err) { mount(pane, err.status === 404 ? empty('Warga tidak ditemukan') : errorNote(err)); return null; }

  const box = h('div', { class: 'px-msgs', 'aria-live': 'polite' });
  const older = h('button', { class: 'px-link', type: 'button', hidden: !data.hasOlder }, 'Muat pesan lama');
  const text = h('textarea', { rows: 1, maxlength: 1000, placeholder: 'Tulis pesan…', 'aria-label': 'Tulis pesan' });
  const send = h('button', { class: 'btn gold', type: 'submit' }, 'Kirim');
  const form = h('form', { class: 'px-chat-form' }, text, send);
  const blockedNote = h('p', { class: 'px-chat-blocked', hidden: data.canSend }, data.sendBlockedReason || '');
  form.hidden = !data.canSend;
  let lastId = 0;

  const draw = (messages, { prepend = false } = {}) => {
    const els = messages.map(m => h('div', { class: `px-msg ${m.mine ? 'mine' : ''} ${m.isHidden ? 'is-hidden' : ''}`, dataset: { id: m.id } },
      h('p', null, m.isHidden ? 'Pesan ini disembunyikan pengurus.' : m.body),
      h('small', null, fmtRelative(m.createdAtUtc), m.mine && m.read ? ' · dibaca' : ''),
      !m.mine && !m.isHidden ? h('button', { class: 'px-msg-report', type: 'button', title: 'Laporkan pesan', 'aria-label': 'Laporkan pesan', onclick: () => reportDialog('message', m.id) }, '!') : null));
    if (prepend) box.prepend(...els); else box.append(...els);
    messages.forEach(m => { lastId = Math.max(lastId, m.id); });
  };
  draw(data.messages);
  if (!data.messages.length) box.append(h('p', { class: 'muted px-none' }, `Mulai obrolan dengan ${data.with.username}. Ingat: jangan bagikan kata sandi atau data pribadi.`));

  older.addEventListener('click', async () => {
    const first = box.querySelector('.px-msg')?.dataset.id;
    try {
      const res = await busy(older, () => api.get(`/api/chat/with/${enc(username)}?before=${first}`), 'Memuat…');
      draw(res.messages, { prepend: true }); older.hidden = !res.hasOlder;
    } catch (err) { toast(err.message, 'error'); }
  });
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!text.value.trim()) return;
    try {
      const m = await busy(send, () => api.post(`/api/chat/with/${enc(username)}`, { body: text.value }), '…');
      text.value = ''; text.style.height = '';
      box.querySelector('.px-none')?.remove();
      draw([m]); box.lastElementChild?.classList.add('fresh');
      box.scrollTop = box.scrollHeight;
    } catch (err) { toast(err.message, 'error'); }
  });
  text.addEventListener('keydown', (e) => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); form.requestSubmit(); } });
  text.addEventListener('input', () => { text.style.height = ''; text.style.height = `${Math.min(140, text.scrollHeight)}px`; });

  mount(pane,
    h('header', { class: 'px-chat-head' },
      h('a', { class: 'px-back', href: '#/pesan', 'aria-label': 'Kembali ke daftar pesan' }, '◀'),
      h('a', { href: `#/warga/${enc(data.with.username)}`, class: 'px-chat-who' }, villagerAvatar(data.with.avatar, 40), h('strong', null, data.with.username), roleBadge(data.with.role))),
    older, box, blockedNote, form);
  box.scrollTop = box.scrollHeight;
  opt(api.post(`/api/chat/with/${enc(username)}/read`));
  text.focus();

  return {
    async refresh() {
      if (!pane.isConnected) return;
      const res = await opt(api.get(`/api/chat/with/${enc(username)}`));
      if (!res) return;
      const nearBottom = box.scrollHeight - box.scrollTop - box.clientHeight < 80;
      const fresh = res.messages.filter(m => m.id > lastId);
      // Read receipts change older messages, so redraw the page of messages when nothing new arrived but state changed.
      box.replaceChildren(); lastId = 0; draw(res.messages);
      if (fresh.length) box.lastElementChild?.classList.add('fresh');
      if (nearBottom || fresh.some(m => m.mine)) box.scrollTop = box.scrollHeight;
      if (fresh.some(m => !m.mine)) opt(api.post(`/api/chat/with/${enc(username)}/read`));
    },
  };
}

