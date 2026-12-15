// App shell: hash router, navigation, account menu and login/register pages.
import * as api from './api.js';
import { h, mount, clear, loading, toast, confirmDialog, go, field, formError, showFieldErrors, clearFieldErrors, setFieldError, busy, note, roleBadge, icon } from './ui.js';
import * as player from './player.js';
import * as portal from './portal.js';
import * as forum from './forum.js';
import * as staff from './staff.js';
import * as social from './social.js';

const main = document.getElementById('main');
const navEl = document.getElementById('mainNav');
const accountEl = document.getElementById('accountArea');
const navToggle = document.getElementById('navToggle');
const scrim = document.getElementById('scrim');

// path → {page, title, auth: false|true|'staff'|'admin'}. Segments starting with ':' are parameters.
const ROUTES = {
  '/': { page: social.home, title: 'Beranda' },
  '/pesan': { page: social.chatPage, title: 'Pesan', auth: true },
  '/pesan/:username': { page: social.chatPage, title: 'Pesan', auth: true, nav: '/pesan' },
  '/pesan/grup/:id': { page: social.chatPage, title: 'Grup', auth: true, nav: '/pesan' },
  '/teman': { page: social.friendsPage, title: 'Teman', auth: true },
  '/notifikasi': { page: social.notificationsPage, title: 'Notifikasi', auth: true },
  '/status/:id': { page: social.statusPage, title: 'Status', auth: true, nav: '/' },
  '/akun': { page: player.home, title: 'Ringkasan Saya', auth: true },
  '/pasar': { page: player.market, title: 'Pasar' },
  '/barang-saya': { page: player.myListings, title: 'Barang Saya', auth: true },
  '/kotak-surat': { page: player.mailbox, title: 'Kotak Surat', auth: true },
  '/riwayat': { page: player.history, title: 'Riwayat', auth: true },
  '/kas-desa': { page: player.treasury, title: 'Kas Desa' },
  '/forum': { page: forum.home, title: 'Forum' },
  '/forum/utas/:id': { page: forum.thread, title: 'Forum', nav: '/forum' },
  '/forum/:slug': { page: forum.category, title: 'Forum', nav: '/forum' },
  '/forum/:slug/baru': { page: forum.newThread, title: 'Thread baru', auth: true, nav: '/forum' },
  '/kabar': { page: portal.news, title: 'Kabar Desa' },
  '/kabar/:slug': { page: portal.articlePage('news'), title: 'Kabar Desa', nav: '/kabar' },
  '/panduan': { page: portal.guides, title: 'Panduan' },
  '/panduan/:slug': { page: portal.articlePage('guide'), title: 'Panduan', nav: '/panduan' },
  '/kenali-game': { page: portal.features, title: 'Kenali Game' },
  '/kenali-game/:slug': { page: portal.articlePage('feature'), title: 'Kenali Game', nav: '/kenali-game' },
  '/buku-ikan': { page: portal.fishBook, title: 'Buku Ikan' },
  '/download': { page: portal.download, title: 'Download Game' },
  '/warga/:username': { page: social.profilePage, title: 'Profil Warga' },
  '/masuk': { page: loginPage, title: 'Masuk' },
  '/daftar': { page: registerPage, title: 'Daftar' },
};

// Side navigation. `sep` starts a new group under a divider.
const NAV = [
  { href: '#/', label: 'Beranda', icon: 'home', match: '/' },
  { href: '#/pasar', label: 'Market Store', icon: 'store', match: ['/pasar', '/barang-saya', '/riwayat', '/kas-desa'] },
  { href: '#/kotak-surat', label: 'Kotak Surat', icon: 'mail', match: '/kotak-surat', auth: true, badge: 'mail' },
  { href: '#/teman', label: 'Teman', icon: 'users', match: '/teman', auth: true },
  { href: '#/pesan', label: 'Pesan', icon: 'bubble', match: '/pesan', auth: true, badge: 'chat' },
  { href: '#/notifikasi', label: 'Notifikasi', icon: 'bell', match: '/notifikasi', auth: true },
  { href: '#/forum', label: 'Forum', icon: 'forum', match: '/forum', sep: true },
  { href: '#/panduan', label: 'Panduan', icon: 'book', match: ['/panduan', '/kenali-game'] },
  { href: '#/kabar', label: 'Kabar Desa', icon: 'megaphone', match: '/kabar' },
  { href: '#/buku-ikan', label: 'Buku Ikan', icon: 'fish', match: '/buku-ikan' },
  { href: '#/download', label: 'Download Game', icon: 'download', match: '/download' },
  { href: '/admin/', label: 'Panel Pengurus', icon: 'shield', match: [], staff: true, sep: true },
];

export function parseHash() {
  const raw = location.hash.replace(/^#/, '') || '/';
  const [path, qs] = raw.split('?');
  return { path: path.replace(/\/+$/, '') || '/', query: new URLSearchParams(qs || '') };
}

/** Finds the route for a path: exact match first, then parameterised patterns (in declaration order). */
function matchRoute(path) {
  if (ROUTES[path] && !path.includes(':')) return { route: ROUTES[path], params: {} };
  const parts = path.split('/');
  for (const [pattern, route] of Object.entries(ROUTES)) {
    if (!pattern.includes(':')) continue;
    const pp = pattern.split('/');
    if (pp.length !== parts.length) continue;
    const params = {};
    let ok = true;
    for (let i = 0; i < pp.length; i++) {
      if (pp[i].startsWith(':')) {
        if (!parts[i]) { ok = false; break; }
        try { params[pp[i].slice(1)] = decodeURIComponent(parts[i]); } catch { ok = false; break; }
      } else if (pp[i] !== parts[i]) { ok = false; break; }
    }
    if (ok) return { route, params };
  }
  return null;
}

let renderToken = 0;

async function render() {
  const { path, query } = parseHash();
  const found = matchRoute(path);
  const route = found?.route;
  const token = ++renderToken;
  renderNav(route?.nav || path);
  closeMobileNav();
  refreshMailBadge();

  // The staff panel moved to its own page; keep old links working.
  if (path === '/admin' || path.startsWith('/admin/') || path.startsWith('/pengurus/')) {
    location.replace('/admin/#' + (path === '/admin' ? '/admin' : path) + (query.toString() ? '?' + query : ''));
    return;
  }
  if (!route) {
    document.title = 'Tidak ditemukan — Nature Paradise';
    mount(main, h('div', { class: 'empty' }, h('strong', null, 'Halaman tidak ditemukan'),
      h('a', { class: 'btn', href: '#/' }, 'Kembali ke Beranda')));
    return;
  }
  if (route.auth && !api.isLoggedIn()) {
    go('/masuk', { next: location.hash.slice(1) });
    return;
  }
  if ((route.auth === 'admin' && !api.isAdmin()) || (route.auth === 'staff' && !api.isStaff())) {
    document.title = 'Akses ditolak — Nature Paradise';
    mount(main, h('div', { class: 'empty' }, h('strong', null, route.auth === 'admin' ? 'Khusus admin' : 'Khusus pengurus desa'),
      h('span', null, 'Akun Anda tidak memiliki akses ke halaman ini.'), h('div', null, h('a', { class: 'btn mt', href: '#/' }, 'Kembali ke Beranda'))));
    return;
  }

  document.title = `${route.title} — Nature Paradise`;
  if (api.isLoggedIn()) paintUnread(social.chatUnread());
  mount(main, loading());
  const ctx = {
    query,
    path,
    params: found.params,
    alive: () => token === renderToken,
    rerender: () => { if (token === renderToken) render(); },
  };
  try {
    const view = h('div', { class: 'view' });
    await route.page(view, ctx);
    if (ctx.alive()) {
      mount(main, view);
      if (!query.get('post')) window.scrollTo(0, 0);
    }
  } catch (err) {
    console.error(err);
    if (ctx.alive()) mount(main, note('error', h('p', null, err?.message || 'Terjadi kesalahan.')));
  }
}

function renderNav(path) {
  const isStaff = api.isStaff();
  const isActive = (m) => m === '/' ? path === '/' : (path === m || path.startsWith(m + '/'));
  mount(navEl, NAV
    .filter(n => (!n.staff || isStaff) && (!n.auth || api.isLoggedIn()))
    .flatMap(n => {
      const active = [].concat(n.match).some(isActive);
      const link = h('a', { href: n.href, class: `${active ? 'active' : ''} ${n.staff ? 'admin-link' : ''}`, 'aria-current': active ? 'page' : null },
        icon(n.icon, { size: 24 }), h('span', null, n.label), n.badge ? h('span', { class: 'nav-badge', 'data-badge': n.badge, hidden: true }) : null);
      return n.sep ? [h('hr', { class: 'nav-sep' }), link] : [link];
    }));
  renderAccount();
  watchUnread();
  paintMail();
}

// New mailbox deliveries not seen yet: a badge on "Kotak Surat". Opening the Kotak Surat page marks them seen
// (remembered per account in this browser); the items themselves stay there until collected in the game.
let mailCount = 0, mailFetch = null;
const mailSeenKey = () => `np.mailSeen.${api.getAccount()?.id || ''}`;
const mailTime = (m) => new Date(/[zZ]|[+-]\d\d:\d\d$/.test(m.createdAtUtc) ? m.createdAtUtc : m.createdAtUtc + 'Z').getTime();
function paintMail() {
  document.querySelectorAll('[data-badge="mail"]').forEach(b => {
    b.hidden = !mailCount; b.textContent = mailCount > 99 ? '99+' : String(mailCount);
    b.title = mailCount ? `${mailCount} kiriman baru` : '';
  });
}
function refreshMailBadge() {
  if (!api.isLoggedIn()) { mailCount = 0; return paintMail(); }
  const onMailPage = parseHash().path === '/kotak-surat';
  if (onMailPage) mailCount = 0;
  paintMail();
  if (mailFetch) return;
  mailFetch = api.get('/api/mailbox').then(mail => {
    const newest = mail.reduce((t, m) => Math.max(t, mailTime(m)), 0);
    let seen = Number(localStorage.getItem(mailSeenKey()) || 0);
    if (parseHash().path === '/kotak-surat' && newest > seen) { seen = newest; localStorage.setItem(mailSeenKey(), String(seen)); }
    mailCount = mail.filter(m => mailTime(m) > seen).length;
  }).catch(() => {}).finally(() => { mailFetch = null; paintMail(); });
}
window.addEventListener('np:mail', refreshMailBadge);

// Unread private messages: a badge on "Pesan", the page title, and a toast when a new one arrives.
let unreadWatch = null, lastUnread = 0;
function watchUnread() {
  if (!api.isLoggedIn()) { unreadWatch?.(); unreadWatch = null; lastUnread = 0; return paintUnread(0); }
  if (!unreadWatch) unreadWatch = social.watchChat(({ unread }) => {
    if (unread > lastUnread && lastUnread >= 0 && !location.hash.startsWith('#/pesan')) toast(unread === 1 ? 'Ada 1 pesan baru.' : `Ada ${unread} pesan belum dibaca.`);
    lastUnread = unread;
    paintUnread(unread);
  });
  paintUnread(social.chatUnread());
}
function paintUnread(n) {
  document.querySelectorAll('[data-badge="chat"]').forEach(b => { b.hidden = !n; b.textContent = n > 99 ? '99+' : String(n); });
  navToggle.classList.toggle('has-unread', n > 0);
  document.title = document.title.replace(/^\(\d+\+?\) /, '');
  if (n) document.title = `(${n > 99 ? '99+' : n}) ${document.title}`;
}

let myAvatar = null;
window.addEventListener('np:avatar', (e) => { myAvatar = e.detail; renderAccount(); });
function renderAccount() {
  const acc = api.getAccount();
  if (acc && myAvatar === null) {
    myAvatar = -1;
    api.get('/api/players/me/settings').then(s => { myAvatar = s.avatar; renderAccount(); }).catch(() => { myAvatar = 0; });
  }
  if (!acc) myAvatar = null;
  if (!acc) {
    mount(accountEl,
      h('p', { class: 'account-guest' }, 'Masuk untuk menulis status, mengikuti teman, dan mengirim pesan.'),
      h('div', { class: 'account-guest-actions' },
        h('a', { class: 'btn small', href: '#/masuk' }, 'Masuk'),
        h('a', { class: 'btn small secondary', href: '#/daftar' }, 'Daftar')));
    return;
  }
  const item = (label, path) => h('button', { role: 'menuitem', onclick: () => { hideMenu(); go(path); } }, label);
  const menu = h('div', { class: 'account-menu', hidden: true, role: 'menu' },
    h('div', { class: 'who' },
      h('strong', null, acc.username),
      h('small', null, acc.email),
      roleBadge(acc.role) ? h('div', null, roleBadge(acc.role)) : null),
    item('Profil saya', `/warga/${encodeURIComponent(acc.username)}`),
    h('button', { role: 'menuitem', onclick: () => { hideMenu(); social.settingsDialog(); } }, 'Atur profil & privasi'),
    item('Ringkasan saya', '/akun'),
    item('Barang Saya', '/barang-saya'),
    item('Kotak Surat', '/kotak-surat'),
    item('Riwayat', '/riwayat'),
    api.isStaff() || ['Owner', 'Admin', 'Moderator'].includes(acc.accountRole) ? h('button', { role: 'menuitem', onclick: () => { hideMenu(); location.href = '/admin/'; } }, 'Panel pengurus') : null,
    h('hr'),
    h('button', { role: 'menuitem', onclick: doLogout }, 'Keluar'),
    h('button', { role: 'menuitem', class: 'danger', onclick: doLogoutAll }, 'Keluar dari semua perangkat'));
  const toggle = (e) => {
    e.stopPropagation();
    const open = menu.hidden;
    menu.hidden = !open;
    btn.setAttribute('aria-expanded', String(open));
  };
  const btn = h('button', { class: 'account-btn', 'aria-haspopup': 'true', 'aria-expanded': 'false', 'aria-label': 'Menu akun', onclick: toggle },
    icon('gear', { size: 24 }));
  const who = h('a', { class: 'account-who', href: `#/warga/${encodeURIComponent(acc.username)}` },
    h('span', { class: 'avatar-wrap online' }, social.villagerAvatar(myAvatar >= 0 ? myAvatar : 0, 48)),
    h('strong', { class: 'uname' }, acc.username));
  function hideMenu() { menu.hidden = true; btn.setAttribute('aria-expanded', 'false'); }
  mount(accountEl, who, btn, menu);
}

document.addEventListener('click', (e) => {
  const menu = accountEl.querySelector('.account-menu');
  if (menu && !menu.hidden && !accountEl.contains(e.target)) {
    menu.hidden = true;
    accountEl.querySelector('.account-btn')?.setAttribute('aria-expanded', 'false');
  }
});
document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') {
    const menu = accountEl.querySelector('.account-menu');
    if (menu && !menu.hidden) { menu.hidden = true; accountEl.querySelector('.account-btn')?.focus(); }
  }
});

async function doLogout() {
  await api.logout();
  toast('Anda sudah keluar. Sampai jumpa!');
  go('/');
}

async function doLogoutAll() {
  const ok = await confirmDialog('Keluar dari semua perangkat?',
    'Semua sesi akun ini (termasuk di dalam game dan perangkat lain) akan diakhiri. Anda perlu masuk lagi di setiap perangkat.',
    { confirmText: 'Keluar dari semua', danger: true });
  if (!ok) return;
  try {
    await api.logoutAll();
    toast('Semua sesi telah diakhiri.');
    go('/');
  } catch (err) {
    toast(err.message, 'error');
  }
}

// On phones the side navigation slides in over the page.
function setMobileNav(open) {
  document.body.classList.toggle('nav-open', open);
  navToggle.setAttribute('aria-expanded', String(open));
  scrim.hidden = !open;
}
function closeMobileNav() { setMobileNav(false); }
navToggle.addEventListener('click', () => setMobileNav(!document.body.classList.contains('nav-open')));
scrim.addEventListener('click', closeMobileNav);

// ---------- Auth pages ----------
const USERNAME_RE = /^[A-Za-z0-9_]{3,20}$/;

function validatePassword(pw) {
  if (pw.length < 8 || pw.length > 128) return 'Kata sandi harus 8–128 karakter.';
  if (!/[A-Za-z]/.test(pw) || !/[0-9]/.test(pw)) return 'Kata sandi harus berisi huruf dan angka.';
  return null;
}

function afterLogin(ctx) {
  const next = ctx.query.get('next');
  location.hash = next && next.startsWith('/') && !next.startsWith('/masuk') && !next.startsWith('/daftar') ? '#' + next : '#/';
}

function loginPage(view, ctx) {
  if (api.isLoggedIn()) { afterLogin(ctx); return; }
  const err = formError();
  const loginInput = h('input', { type: 'text', name: 'login', autocomplete: 'username', required: true, autofocus: true });
  const pwInput = h('input', { type: 'password', name: 'password', autocomplete: 'current-password', required: true });
  const remember = h('input', { type: 'checkbox', name: 'remember', checked: true });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Masuk');
  const form = h('form', { class: 'form', novalidate: true },
    err.el,
    field('Nama pengguna atau email', loginInput),
    field('Kata sandi', pwInput),
    h('label', { class: 'check' }, remember, 'Ingat saya'),
    h('div', { class: 'form-actions' }, submit));

  const card = h('div', { class: 'card wood' });
  const showPasswordStep = () => mount(card,
    h('h1', null, 'Masuk'),
    h('p', { class: 'muted' }, 'Gunakan akun yang sama dengan di dalam game Nature Paradise.'),
    form);

  // Second step for staff accounts with two-step verification.
  const showCodeStep = (challengeToken) => {
    const codeErr = formError();
    const code = h('input', { type: 'text', name: 'code', autocomplete: 'one-time-code', inputmode: 'numeric', maxlength: 20, required: true, autofocus: true, placeholder: '123456' });
    const verify = h('button', { class: 'btn', type: 'submit' }, 'Verifikasi');
    const codeForm = h('form', { class: 'form', novalidate: true },
      codeErr.el,
      field('Kode verifikasi', code, 'Kode 6 angka dari aplikasi autentikator, atau salah satu kode cadangan.'),
      h('div', { class: 'form-actions' }, verify,
        h('button', { class: 'btn secondary', type: 'button', onclick: () => { pwInput.value = ''; showPasswordStep(); } }, 'Kembali')));
    codeForm.addEventListener('submit', async (e) => {
      e.preventDefault();
      codeErr.hide();
      clearFieldErrors(codeForm);
      const value = code.value.replace(/\s+/g, '');
      if (!value) return setFieldError(codeForm, 'code', 'Isi kode verifikasi.');
      try {
        await busy(verify, () => api.loginTwoFactor(challengeToken, value, remember.checked), 'Memeriksa…');
        toast(`Selamat datang kembali, ${api.getAccount().username}!`);
        afterLogin(ctx);
      } catch (ex) {
        // An expired or used challenge cannot be retried: start over with the password.
        if (ex.status === 401 && /challenge|expired|kedaluwarsa/i.test(ex.code || '')) { pwInput.value = ''; showPasswordStep(); err.show(ex); return; }
        const rest = showFieldErrors(codeForm, ex);
        codeErr.show(ex, rest);
        code.value = '';
        code.focus();
      }
    });
    mount(card,
      h('h1', null, 'Verifikasi 2 langkah'),
      h('p', { class: 'muted' }, 'Akun pengurus dilindungi verifikasi 2 langkah. Masukkan kode dari aplikasi autentikator Anda.'),
      codeForm);
    code.focus();
  };

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide();
    clearFieldErrors(form);
    if (!loginInput.value.trim()) return setFieldError(form, 'login', 'Isi nama pengguna atau email.');
    if (!pwInput.value) return setFieldError(form, 'password', 'Isi kata sandi.');
    try {
      const res = await busy(submit, () => api.login(loginInput.value.trim(), pwInput.value, remember.checked), 'Memproses…');
      if (res.twoFactorRequired) { showCodeStep(res.challengeToken); return; }
      toast(`Selamat datang kembali, ${api.getAccount().username}!`);
      afterLogin(ctx);
    } catch (ex) {
      const rest = showFieldErrors(form, ex);
      err.show(ex, rest);
      pwInput.value = '';
    }
  });
  showPasswordStep();
  mount(view, h('div', { class: 'auth-wrap' },
    card,
    h('p', { class: 'auth-switch' }, 'Belum punya akun? ', h('a', { href: '#/daftar' + (ctx.query.get('next') ? '?next=' + encodeURIComponent(ctx.query.get('next')) : '') }, 'Daftar sekarang'))));
}

function registerPage(view, ctx) {
  if (api.isLoggedIn()) { afterLogin(ctx); return; }
  const err = formError();
  const username = h('input', { type: 'text', name: 'username', autocomplete: 'username', required: true, maxlength: 20, autofocus: true });
  const email = h('input', { type: 'email', name: 'email', autocomplete: 'email', required: true });
  const pw = h('input', { type: 'password', name: 'password', autocomplete: 'new-password', required: true, maxlength: 128 });
  const pw2 = h('input', { type: 'password', name: 'password2', autocomplete: 'new-password', required: true, maxlength: 128 });
  const remember = h('input', { type: 'checkbox', name: 'remember', checked: true });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Buat akun');
  const form = h('form', { class: 'form', novalidate: true },
    err.el,
    field('Nama pengguna', username, '3–20 karakter: huruf, angka, atau garis bawah (_).'),
    field('Email', email),
    field('Kata sandi', pw, 'Minimal 8 karakter, berisi huruf dan angka.'),
    field('Ulangi kata sandi', pw2),
    h('label', { class: 'check' }, remember, 'Ingat saya'),
    h('div', { class: 'form-actions' }, submit));
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide();
    clearFieldErrors(form);
    let bad = false;
    if (!USERNAME_RE.test(username.value.trim())) { setFieldError(form, 'username', 'Nama pengguna harus 3–20 karakter: huruf, angka, atau garis bawah.'); bad = true; }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.value.trim())) { setFieldError(form, 'email', 'Format email tidak valid.'); bad = true; }
    const pwErr = validatePassword(pw.value);
    if (pwErr) { setFieldError(form, 'password', pwErr); bad = true; }
    else if (pw.value !== pw2.value) { setFieldError(form, 'password2', 'Kata sandi tidak sama.'); bad = true; }
    if (bad) return;
    try {
      await busy(submit, () => api.register(username.value.trim(), email.value.trim(), pw.value, remember.checked), 'Memproses…');
      toast(`Akun dibuat. Selamat datang, ${api.getAccount().username}!`);
      afterLogin(ctx);
    } catch (ex) {
      const rest = showFieldErrors(form, ex);
      err.show(ex, rest);
    }
  });
  mount(view, h('div', { class: 'auth-wrap' },
    h('div', { class: 'card wood' },
      h('h1', null, 'Daftar'),
      h('p', { class: 'muted' }, 'Satu akun untuk game dan portal web. Anda bisa langsung masuk di dalam game dengan akun ini.'),
      form),
    h('p', { class: 'auth-switch' }, 'Sudah punya akun? ', h('a', { href: '#/masuk' }, 'Masuk'))));
}

// ---------- Boot ----------
let lastAccountId = null;
let booted = false;
api.onSessionChange(() => {
  const { path } = parseHash();
  const route = matchRoute(path)?.route;
  const accountId = api.getAccount()?.id || null;
  const changed = accountId !== lastAccountId;
  lastAccountId = accountId;
  // Logged out while on a protected page → re-route (goes to login). On the landing page the hero depends on
  // who is logged in, so re-render it when the account changes (not on mere token refreshes).
  if (route?.auth && !api.isLoggedIn()) render();
  else if (booted && changed && path === '/') render();
  else renderNav(route?.nav || path);
});

window.addEventListener('hashchange', render);

(async function boot() {
  clear(main).appendChild(loading('Menyiapkan portal…'));
  await api.restoreSession();
  lastAccountId = api.getAccount()?.id || null;
  booted = true;
  render();
})();
