// Staff panel at /admin/: its own login (with two-step), first-admin setup, dashboard, team, audit log,
// and the admin/staff pages from admin.js and staff.js. Player pages stay on the portal at /.
import * as api from './api.js';
import {
  h, mount, loading, note, errorNote, empty, stat, table, toast, confirmDialog, field, formError, showFieldErrors,
  clearFieldErrors, setFieldError, busy, fmtNum, fmtGold, fmtDateTime, fmtRelative, roleBadge, ROLE_LABELS, icon,
} from './ui.js';
import * as admin from './admin.js';
import * as staff from './staff.js';
import { twoFactorCard } from './portal.js';

const main = document.getElementById('main');
const sideNav = document.getElementById('sideNav');
const sideUser = document.getElementById('sideUser');
const crumb = document.getElementById('crumb');
const side = document.getElementById('side');
const scrim = document.getElementById('scrim');
const burger = document.getElementById('burger');
burger.appendChild(icon('menu', { size: 22 }));
const STAFF_ROLES = ['Owner', 'Admin', 'Moderator'];

// auth: false = open, 'staff' = Owner/Admin/Moderator in an elevated session, 'admin' = Owner/Admin.
const ROUTES = {
  '/masuk': { page: loginPage, title: 'Masuk', auth: false },
  '/setup': { page: setupPage, title: 'Setup Admin Pertama', auth: false },
  '/': { page: dashboard, title: 'Dasbor', auth: 'staff' },
  '/tim': { page: team, title: 'Tim Pengurus', auth: 'admin' },
  '/audit': { page: audit, title: 'Log Audit', auth: 'admin' },
  '/keamanan': { page: security, title: 'Keamanan Akun', auth: 'login' },
  '/pengurus/laporan': { page: staff.reports, title: 'Laporan Forum', auth: 'staff' },
  '/pengurus/laporan-stream': { page: staff.socialReports, title: 'Laporan Stream & Pesan', auth: 'staff' },
  '/pengurus/artikel': { page: staff.articles, title: 'Artikel', auth: 'staff' },
  '/pengurus/artikel/edit': { page: staff.articleEditor, title: 'Sunting Artikel', auth: 'staff' },
  '/pengurus/media': { page: staff.media, title: 'Media', auth: 'staff' },
  '/pengurus/galeri': { page: staff.gallery, title: 'Galeri', auth: 'staff' },
  '/pengurus/log': { page: staff.modLog, title: 'Log Moderasi', auth: 'staff' },
  '/admin': { page: admin.stats, title: 'Statistik', auth: 'admin' },
  '/admin/pengaturan': { page: admin.settings, title: 'Pengaturan Ekonomi', auth: 'admin' },
  '/admin/katalog': { page: admin.catalog, title: 'Katalog Harga', auth: 'admin' },
  '/admin/pemain': { page: admin.players, title: 'Pemain', auth: 'admin' },
  '/admin/tanda': { page: admin.flags, title: 'Tanda Curang', auth: 'admin' },
  '/admin/kas': { page: admin.treasury, title: 'Kas Desa', auth: 'admin' },
  '/admin/kategori': { page: staff.forumCategories, title: 'Kategori Forum', auth: 'admin' },
  '/admin/rilis': { page: staff.releases, title: 'Rilis Game', auth: 'admin' },
  '/admin/portal': { page: staff.portalSettings, title: 'Pengaturan Portal', auth: 'admin' },
};

function parseHash() {
  const raw = location.hash.replace(/^#/, '') || '/';
  const [path, qs] = raw.split('?');
  return { path: path.replace(/\/+$/, '') || '/', query: new URLSearchParams(qs || '') };
}

const storedStaff = () => STAFF_ROLES.includes(api.getAccount()?.accountRole);
let renderToken = 0;

async function render() {
  const { path, query } = parseHash();
  const route = ROUTES[path];
  const token = ++renderToken;
  renderChrome(path, route);

  // Links from shared pages to player pages (profiles, threads, …) belong to the portal.
  if (!route) { location.href = '/#' + path + (query.toString() ? '?' + query : ''); return; }

  if (route.auth && !api.isLoggedIn()) {
    location.hash = '#/masuk' + (path !== '/' ? '?next=' + encodeURIComponent(path + (query.toString() ? '?' + query : '')) : '');
    return;
  }
  if (route.auth === 'staff' || route.auth === 'admin') {
    if (!api.isStaff()) {
      // Staff account whose session has no staff powers yet: two-step missing or a login without it.
      if (storedStaff()) { location.hash = '#/keamanan'; return; }
      return deny('Bukan akun pengurus', 'Panel ini hanya untuk Pemilik, Admin, dan Moderator. Akun Anda adalah akun warga.');
    }
    if (route.auth === 'admin' && !api.isAdmin()) return deny('Khusus admin', 'Halaman ini hanya untuk Admin dan Pemilik.');
  }

  document.title = `${route.title} — Panel Pengurus`;
  mount(main, loading());
  const ctx = { query, path, params: {}, alive: () => token === renderToken, rerender: () => { if (token === renderToken) render(); } };
  try {
    const view = h('div', { class: 'view' });
    await route.page(view, ctx);
    if (ctx.alive()) { mount(main, view); window.scrollTo(0, 0); }
  } catch (err) {
    if (err?.cancelled) return;
    console.error(err);
    if (ctx.alive()) mount(main, note('error', h('p', null, err?.message || 'Terjadi kesalahan.')));
  }
}

function deny(title, text) {
  document.title = `${title} — Panel Pengurus`;
  mount(main, h('div', { class: 'empty' }, h('strong', null, title), h('span', null, text),
    h('div', { class: 'form-actions' }, h('a', { class: 'btn', href: '/' }, 'Ke Portal Desa'),
      h('button', { class: 'btn secondary', onclick: logout }, 'Keluar'))));
}

// ---------- Sidebar and top bar ----------
function renderChrome(path, route) {
  const staffNow = api.isStaff();
  // Login, setup and two-step pages use the full width without the sidebar.
  document.body.classList.toggle('pnl-guest', !staffNow);
  closeSide();
  const group = admin.SECTIONS.find(([, items]) => items.some(([p]) => p === path || (p !== '/' && p !== '/admin' && path.startsWith(p + '/'))));
  mount(crumb, group && staffNow ? h('span', { class: 'pnl-crumb-group' }, group[0]) : null, h('strong', null, route?.title || ''));
  if (!staffNow) { mount(sideNav); mount(sideUser); return; }

  const isAdmin = api.isAdmin(), isOwner = api.isOwner();
  const allowed = (who) => who === 'staff' || (who === 'admin' && isAdmin) || (who === 'owner' && isOwner);
  const active = (p) => p === path || (p !== '/' && p !== '/admin' && path.startsWith(p + '/'));
  // Each group folds open and closed; the choice is remembered, and the group of the open page always shows.
  const closed = readClosedGroups();
  mount(sideNav, admin.SECTIONS.map(([label, items], index) => {
    const visible = items.filter(([, , who]) => allowed(who));
    if (!visible.length) return null;
    const hasActive = visible.some(([p]) => active(p));
    const open = hasActive || !closed.has(label);
    const listId = `pnl-group-${index}`;
    const list = h('div', { class: 'pnl-group-items', id: listId },
      h('div', { class: 'pnl-group-inner' },
        visible.map(([p, text, , ico]) => h('a', { href: '#' + p, class: `pnl-link${active(p) ? ' active' : ''}`, 'aria-current': active(p) ? 'page' : null, tabindex: open ? null : '-1' },
          icon(ico, { size: 19 }), h('span', null, text)))));
    const toggle = h('button', { type: 'button', class: 'pnl-group-toggle', 'aria-expanded': String(open), 'aria-controls': listId },
      h('span', { class: 'pnl-group-name' }, label),
      h('span', { class: 'pnl-group-count', 'aria-hidden': 'true' }, String(visible.length)),
      icon('chevron', { size: 16, cls: 'ico-svg pnl-chevron' }));
    const group = h('div', { class: `pnl-group${open ? ' open' : ''}${hasActive ? ' has-active' : ''}` }, toggle, list);
    toggle.addEventListener('click', () => {
      const nowOpen = !group.classList.contains('open');
      group.classList.toggle('open', nowOpen);
      toggle.setAttribute('aria-expanded', String(nowOpen));
      list.querySelectorAll('a').forEach(a => nowOpen ? a.removeAttribute('tabindex') : a.setAttribute('tabindex', '-1'));
      const set = readClosedGroups();
      if (nowOpen) set.delete(label); else set.add(label);
      localStorage.setItem(CLOSED_KEY, JSON.stringify([...set]));
    });
    return group;
  }));

  const acc = api.getAccount();
  mount(sideUser,
    h('div', { class: 'pnl-avatar', 'aria-hidden': 'true' }, acc.username.slice(0, 1).toUpperCase()),
    h('div', { class: 'pnl-user-text' }, h('strong', null, acc.username), roleBadge(acc.role)),
    h('button', { class: 'pnl-logout', type: 'button', title: 'Keluar', 'aria-label': 'Keluar', onclick: logout }, icon('logout', { size: 20 })));
}

const CLOSED_KEY = 'np.panel.closedGroups';
function readClosedGroups() {
  try { return new Set(JSON.parse(localStorage.getItem(CLOSED_KEY) || '[]')); } catch { return new Set(); }
}

function openSide() { side.classList.add('open'); scrim.hidden = false; burger.setAttribute('aria-expanded', 'true'); }
function closeSide() { side.classList.remove('open'); scrim.hidden = true; burger.setAttribute('aria-expanded', 'false'); }
burger.addEventListener('click', () => side.classList.contains('open') ? closeSide() : openSide());
scrim.addEventListener('click', closeSide);
document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && side.classList.contains('open')) closeSide(); });

async function logout() {
  await api.logout();
  toast('Anda sudah keluar dari panel.');
  location.hash = '#/masuk';
}

// ======================================================================
// Login (password, then two-step code)
// ======================================================================
async function loginPage(view, ctx) {
  const next = () => {
    const n = ctx.query.get('next');
    // Only panel pages: shared cards may point at portal pages such as /akun.
    const ok = n && n.startsWith('/') && !n.startsWith('/masuk') && ROUTES[n.split('?')[0]];
    location.hash = '#' + (ok ? n : '/');
  };
  if (api.isStaff()) { next(); return; }

  let setupNeeded = false;
  try { setupNeeded = (await api.get('/api/admin-setup', { auth: false }))?.needed; } catch { /* show the login anyway */ }

  const card = h('div', { class: 'card wood' });
  const err = formError();
  const loginInput = h('input', { type: 'text', name: 'login', autocomplete: 'username', required: true, autofocus: true });
  const pw = h('input', { type: 'password', name: 'password', autocomplete: 'current-password', required: true });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Masuk');
  const form = h('form', { class: 'form', novalidate: true }, err.el,
    field('Nama pengguna atau email', loginInput), field('Kata sandi', pw), h('div', { class: 'form-actions' }, submit));

  const showPassword = () => mount(card,
    h('h1', null, 'Masuk Panel Pengurus'),
    h('p', { class: 'muted' }, 'Untuk Pemilik, Admin, dan Moderator. Sesi berakhir setelah 30 menit tidak aktif.'),
    setupNeeded ? note('info', h('p', null, 'Belum ada admin. ', h('a', { href: '#/setup' }, 'Buat akun Pemilik dengan kode setup'), '.')) : null,
    form);

  const showCode = (challengeToken) => {
    const codeErr = formError();
    const code = h('input', { type: 'text', name: 'code', autocomplete: 'one-time-code', inputmode: 'numeric', maxlength: 20, required: true, placeholder: '123456' });
    const verify = h('button', { class: 'btn', type: 'submit' }, 'Verifikasi');
    const codeForm = h('form', { class: 'form', novalidate: true }, codeErr.el,
      field('Kode verifikasi', code, 'Kode 6 angka dari aplikasi autentikator, atau salah satu kode cadangan.'),
      h('div', { class: 'form-actions' }, verify, h('button', { class: 'btn secondary', type: 'button', onclick: () => { pw.value = ''; showPassword(); } }, 'Kembali')));
    codeForm.addEventListener('submit', async (e) => {
      e.preventDefault(); codeErr.hide(); clearFieldErrors(codeForm);
      const value = code.value.replace(/\s+/g, '');
      if (!value) return setFieldError(codeForm, 'code', 'Isi kode verifikasi.');
      try {
        await busy(verify, () => api.loginTwoFactor(challengeToken, value, false), 'Memeriksa…');
        toast(`Selamat bertugas, ${api.getAccount().username}!`);
        next();
      } catch (ex) {
        if (ex.code === 'challenge_expired') { pw.value = ''; showPassword(); err.show(ex); return; }
        codeErr.show(ex, showFieldErrors(codeForm, ex)); code.value = ''; code.focus();
      }
    });
    mount(card, h('h1', null, 'Verifikasi 2 langkah'), h('p', { class: 'muted' }, 'Masukkan kode dari aplikasi autentikator di HP Anda.'), codeForm);
    code.focus();
  };

  form.addEventListener('submit', async (e) => {
    e.preventDefault(); err.hide(); clearFieldErrors(form);
    if (!loginInput.value.trim()) return setFieldError(form, 'login', 'Isi nama pengguna atau email.');
    if (!pw.value) return setFieldError(form, 'password', 'Isi kata sandi.');
    try {
      // Not "remembered": a staff session lives only in this browser tab.
      const res = await busy(submit, () => api.login(loginInput.value.trim(), pw.value, false), 'Memproses…');
      if (res.twoFactorRequired) { showCode(res.challengeToken); return; }
      next();
    } catch (ex) { err.show(ex, showFieldErrors(form, ex)); pw.value = ''; }
  });
  showPassword();
  mount(view, h('div', { class: 'auth-wrap' }, card));
}

// ======================================================================
// First admin (Owner) with the one-time code from the server console
// ======================================================================
async function setupPage(view) {
  let status;
  try { status = await api.get('/api/admin-setup', { auth: false }); } catch (err) { mount(view, errorNote(err)); return; }
  if (!status.needed) {
    mount(view, h('div', { class: 'auth-wrap' }, h('div', { class: 'card wood' },
      h('h1', null, 'Setup sudah selesai'),
      h('p', null, 'Akun Pemilik sudah dibuat, jadi halaman ini tidak bisa dipakai lagi. Admin lain ditambahkan oleh Pemilik dari Tim Pengurus.'),
      h('a', { class: 'btn', href: '#/masuk' }, 'Masuk panel'))));
    return;
  }
  const err = formError();
  const code = h('input', { type: 'text', name: 'code', autocomplete: 'off', required: true, maxlength: 9, placeholder: 'XXXX-XXXX', autofocus: true });
  const username = h('input', { type: 'text', name: 'username', autocomplete: 'username', required: true, maxlength: 20 });
  const email = h('input', { type: 'email', name: 'email', autocomplete: 'email', required: true });
  const pw = h('input', { type: 'password', name: 'password', autocomplete: 'new-password', required: true, maxlength: 128 });
  const pw2 = h('input', { type: 'password', name: 'password2', autocomplete: 'new-password', required: true, maxlength: 128 });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Buat akun Pemilik');
  const form = h('form', { class: 'form', novalidate: true }, err.el,
    field('Kode setup', code, 'Kode 8 karakter yang dicetak di console server. Berlaku 30 menit.'),
    field('Nama pengguna', username, '3–20 huruf, angka, atau garis bawah. Dipakai juga untuk login game.'),
    field('Email', email),
    field('Kata sandi', pw, 'Minimal 8 karakter, berisi huruf dan angka. Pakai kata sandi yang kuat dan unik.'),
    field('Ulangi kata sandi', pw2),
    h('div', { class: 'form-actions' }, submit));
  form.addEventListener('submit', async (e) => {
    e.preventDefault(); err.hide(); clearFieldErrors(form);
    if (pw.value !== pw2.value) return setFieldError(form, 'password2', 'Kata sandi tidak sama.');
    try {
      await busy(submit, () => api.post('/api/admin-setup', { code: code.value.trim(), username: username.value.trim(), email: email.value.trim(), password: pw.value }, { auth: false }), 'Membuat…');
      await api.login(username.value.trim(), pw.value, false);
      toast('Akun Pemilik dibuat. Sekarang pasang verifikasi 2 langkah.');
      location.hash = '#/keamanan';
    } catch (ex) { err.show(ex, showFieldErrors(form, ex)); }
  });
  mount(view, h('div', { class: 'auth-wrap' }, h('div', { class: 'card wood' },
    h('h1', null, 'Setup admin pertama'),
    h('p', { class: 'muted' }, 'Belum ada admin. Akun yang dibuat di sini menjadi Pemilik: tidak bisa diturunkan atau diblokir, dan satu-satunya yang bisa menambah Admin.'),
    form)));
}

// ======================================================================
// Account security: two-step setup (staff powers wait for it)
// ======================================================================
async function security(view, ctx) {
  const acc = api.getAccount();
  const waiting = storedStaff() && !api.isStaff();
  const head = waiting
    ? note('info', h('p', null, h('strong', null, 'Akses pengurus belum aktif. '),
        acc.twoFactorEnabled
          ? 'Verifikasi 2 langkah sudah terpasang. Keluar lalu masuk lagi di panel dengan kode dari HP untuk membuka akses.'
          : 'Pasang verifikasi 2 langkah di bawah, simpan kode cadangan, lalu keluar dan masuk lagi dengan kode dari HP.'),
        h('p', null, h('button', { class: 'btn small', onclick: logout }, 'Keluar & masuk lagi')))
    : null;
  const body = api.isStaff() ? admin.shell(view, ctx, 'Keamanan Akun', 'Verifikasi 2 langkah dan kode cadangan.') : view;
  mount(body, head, twoFactorCard(ctx));
}

// ======================================================================
// Dashboard
// ======================================================================
async function dashboard(view, ctx) {
  if (!api.isAdmin()) {
    // Moderators: the work queue that is theirs.
    const body = admin.shell(view, ctx, 'Dasbor', 'Selamat bertugas di Portal Desa.');
    let reports = [];
    try { reports = await api.get('/api/staff/forum/reports?open=true'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
    const open = (Array.isArray(reports) ? reports : reports?.items || []).length;
    mount(body, h('div', { class: 'grid stats' },
      stat('Laporan forum menunggu', fmtNum(open), { cls: open ? 'warn' : '', href: '#/pengurus/laporan' }),
      stat('Tulis kabar', 'Artikel', { href: '#/pengurus/artikel/edit?kind=news' })));
    return;
  }
  const body = admin.shell(view, ctx, 'Dasbor', 'Ringkasan desa dan pekerjaan yang menunggu.',
    h('button', { class: 'btn secondary small', onclick: ctx.rerender }, 'Muat ulang'));
  let d;
  try { d = await api.get('/api/admin/dashboard'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const e = d.economy;
  mount(body,
    d.staffWithoutTwoFactor ? note('error', h('p', null, `${d.staffWithoutTwoFactor} Pemilik/Admin belum memasang verifikasi 2 langkah, jadi aksesnya belum aktif.`, ' ', h('a', { href: '#/tim' }, 'Lihat Tim Pengurus'))) : null,
    h('h2', null, 'Perlu perhatian'),
    h('div', { class: 'grid stats' },
      stat('Laporan forum menunggu', fmtNum(d.openForumReports), { cls: d.openForumReports ? 'warn' : '', href: '#/pengurus/laporan' }),
      stat('Tanda curang terbuka', fmtNum(e.openFlags), { cls: e.openFlags ? 'warn' : '', href: '#/admin/tanda' }),
      stat('Transaksi ditolak 24 jam', fmtNum(e.rejectedTransactions24h), { cls: e.rejectedTransactions24h ? 'warn' : '', href: '#/admin/pemain?rejected=1' }),
      stat('Login pengurus gagal 24 jam', fmtNum(d.failedStaffLogins24h), { cls: d.failedStaffLogins24h ? 'warn' : '', href: '#/audit?action=staff_login_failed' })),
    h('h2', null, 'Desa hari ini'),
    h('div', { class: 'grid stats' },
      stat('Pemain baru 24 jam', fmtNum(d.newAccounts24h), { href: '#/admin/pemain' }),
      stat('Pemain aktif 24 jam', fmtNum(e.activePlayers24h)),
      stat('Jumlah akun', fmtNum(e.accounts)),
      stat('Kas Desa', fmtGold(e.treasury), { cls: 'gold', href: '#/admin/kas' }),
      stat('Transaksi pasar 24 jam', fmtNum(e.trades24h)),
      stat('Pajak terkumpul 24 jam', fmtGold(e.taxCollected24h))),
    h('div', { class: 'split mt' }, h('h2', null, 'Tindakan terakhir'), h('a', { class: 'btn secondary small', href: '#/audit' }, 'Log Audit lengkap')),
    auditTable(d.recentActions));
}

// ======================================================================
// Team
// ======================================================================
async function team(view, ctx) {
  const body = admin.shell(view, ctx, 'Tim Pengurus', 'Pemilik, Admin, dan Moderator. Tambah pengurus dari halaman Pemain.',
    h('a', { class: 'btn secondary small', href: '#/admin/pemain' }, 'Cari pemain'));
  let rows;
  try { rows = await api.get('/api/admin/team'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const me = api.getAccount();

  const setRole = async (m, role) => {
    const ok = await confirmDialog('Ubah peran?', `${m.username}: ${ROLE_LABELS[m.role]} → ${ROLE_LABELS[role] || role}. Semua sesinya akan diakhiri.`, { confirmText: 'Ubah peran', danger: role === 'Player' });
    if (!ok) return;
    try {
      await admin.withReauth((headers) => api.post(`/api/admin/accounts/${m.id}/role`, { role }, { headers }));
      toast('Peran diubah.'); ctx.rerender();
    } catch (err) { if (!err.cancelled) toast(err.message, 'error'); }
  };
  const reset2fa = async (m) => {
    const ok = await confirmDialog('Reset verifikasi 2 langkah?', `${m.username} harus memasangnya lagi sebelum akses pengurusnya aktif. Pakai ini kalau HP-nya hilang.`, { confirmText: 'Reset', danger: true });
    if (!ok) return;
    try {
      await admin.withReauth((headers) => api.post(`/api/admin/accounts/${m.id}/reset-2fa`, {}, { headers }));
      toast('Verifikasi 2 langkah direset.'); ctx.rerender();
    } catch (err) { if (!err.cancelled) toast(err.message, 'error'); }
  };

  const actions = (m) => {
    if (m.id === me.id || m.role === 'Owner') return h('span', { class: 'muted' }, m.id === me.id ? 'Anda' : '—');
    const owner = api.isOwner();
    const btn = (label, fn, cls = 'secondary') => h('button', { class: `btn small ${cls}`, onclick: fn }, label);
    return h('div', { class: 'form-actions' },
      owner && m.role === 'Moderator' ? btn('Jadikan Admin', () => setRole(m, 'Admin')) : null,
      owner && m.role === 'Admin' ? btn('Turunkan ke Moderator', () => setRole(m, 'Moderator')) : null,
      (owner || m.role === 'Moderator') ? btn('Cabut peran', () => setRole(m, 'Player'), 'danger') : null,
      owner && m.twoFactorEnabled ? btn('Reset 2 langkah', () => reset2fa(m)) : null);
  };

  mount(body,
    !api.isOwner() ? note('info', h('p', null, 'Hanya Pemilik yang bisa menambah, menurunkan, atau mereset Admin. Anda bisa mengatur Moderator.')) : null,
    table([
      { label: 'Pengurus', render: (m) => h('span', null, h('strong', null, m.username), h('br'), h('small', { class: 'muted' }, m.email)) },
      { label: 'Peran', render: (m) => roleBadge(m.role) },
      { label: '2 langkah', render: (m) => m.twoFactorEnabled ? h('span', { class: 'badge green' }, 'Aktif')
          : h('span', { class: `badge ${m.role === 'Moderator' ? '' : 'red'}` }, m.role === 'Moderator' ? 'Tidak' : 'Belum (akses nonaktif)') },
      { label: 'Login terakhir', render: (m) => m.lastLoginAtUtc ? fmtRelative(m.lastLoginAtUtc) : '—' },
      { label: 'Tindakan terakhir', render: (m) => m.lastStaffActionAtUtc ? fmtRelative(m.lastStaffActionAtUtc) : '—' },
      { label: 'Login gagal 7 hari', render: (m) => m.failedStaffLogins7d ? h('a', { class: 'badge red', href: `#/audit?action=staff_login_failed&targetId=${m.id}` }, String(m.failedStaffLogins7d)) : '0' },
      { label: '', render: actions },
    ], rows, { rowClass: (m) => m.isBanned ? 'muted' : '' }));
}

// ======================================================================
// Audit log
// ======================================================================
const ACTIONS = {
  staff_login: 'Login pengurus', staff_login_failed: 'Login pengurus gagal', reauth_failed: 'Konfirmasi sandi gagal',
  owner_created: 'Pemilik dibuat', role_change: 'Ubah peran', '2fa_enable': '2 langkah dipasang', '2fa_disable': '2 langkah dilepas',
  '2fa_reset': '2 langkah direset', '2fa_recovery_codes': 'Kode cadangan baru',
  economy_settings: 'Pengaturan ekonomi', catalog_price: 'Ubah harga', catalog_details: 'Atur barang', catalog_icon: 'Ganti ikon', catalog_add_new: 'Tambah barang baru', catalog_import: 'Impor CSV',
  ban: 'Blokir akun', unban: 'Buka blokir', gold_adjust: 'Ubah gold pemain', treasury_spend: 'Belanja Kas Desa', flag_resolve: 'Tanda curang selesai',
  release_create: 'Rilis dibuat', release_update: 'Rilis diubah', release_delete: 'Rilis dihapus', portal_settings: 'Pengaturan portal',
  thread_moderate: 'Moderasi thread', post_hide: 'Sembunyikan post', post_unhide: 'Tampilkan post', post_edit: 'Sunting post', post_delete: 'Hapus post',
  report_resolve: 'Laporan selesai', mute: 'Bisukan', unmute: 'Buka bisu',
  status_delete: 'Hapus status', comment_delete: 'Hapus komentar', social_report_resolve: 'Laporan stream selesai', social_hide: 'Sembunyikan (stream/pesan)', social_unhide: 'Tampilkan (stream/pesan)',
  article_create: 'Artikel dibuat', article_update: 'Artikel diubah', article_delete: 'Artikel dihapus',
  gallery_add: 'Galeri ditambah', gallery_delete: 'Galeri dihapus', media_delete: 'Media dihapus',
  category_create: 'Kategori dibuat', category_update: 'Kategori diubah', category_delete: 'Kategori dihapus',
};
const actionLabel = (a) => ACTIONS[a] || a;

function changes(entry) {
  if (!entry.before && !entry.after) return entry.note || '—';
  const parse = (s) => { try { return s ? JSON.parse(s) : {}; } catch { return { nilai: s }; } };
  const before = parse(entry.before), after = parse(entry.after);
  const keys = [...new Set([...Object.keys(before), ...Object.keys(after)])];
  const show = (v) => v === undefined ? '—' : typeof v === 'object' ? JSON.stringify(v) : String(v);
  return h('div', null,
    entry.note ? h('div', null, entry.note) : null,
    h('ul', { class: 'audit-diff' }, keys.map(k => h('li', null, h('code', null, k), ': ', h('span', { class: 'old' }, show(before[k])), ' → ', h('strong', null, show(after[k]))))));
}

function auditTable(entries) {
  if (!entries.length) return empty('Belum ada catatan', 'Tindakan pengurus akan muncul di sini.');
  return table([
    { label: 'Waktu', render: (e) => h('span', { title: fmtDateTime(e.createdAtUtc) }, fmtDateTime(e.createdAtUtc)) },
    { label: 'Pengurus', render: (e) => e.actor || h('span', { class: 'muted' }, '(tanpa login)') },
    { label: 'Tindakan', render: (e) => h('span', { class: `badge ${/failed|ban$|delete|reset/.test(e.action) ? 'red' : ''}` }, actionLabel(e.action)) },
    { label: 'Sasaran', render: (e) => h('small', null, `${e.targetType} · ${e.targetId}`) },
    { label: 'Perubahan', render: changes },
    { label: 'IP', render: (e) => h('small', { class: 'muted' }, e.ipAddress || '—') },
  ], entries);
}

async function audit(view, ctx) {
  const body = admin.shell(view, ctx, 'Log Audit', 'Semua tindakan pengurus dan login pengurus yang gagal. Catatan tidak bisa diubah atau dihapus.');
  let actions = [], members = [];
  try { [actions, members] = await Promise.all([api.get('/api/admin/audit/actions'), api.get('/api/admin/team')]); }
  catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const q = ctx.query;
  const actionSel = h('select', { name: 'action' }, h('option', { value: '' }, 'Semua tindakan'),
    actions.map(a => h('option', { value: a, selected: q.get('action') === a }, actionLabel(a))));
  const actorSel = h('select', { name: 'actorId' }, h('option', { value: '' }, 'Semua pengurus'),
    members.map(m => h('option', { value: m.id, selected: q.get('actorId') === m.id }, `${m.username} (${ROLE_LABELS[m.role]})`)));
  const target = h('input', { type: 'text', name: 'targetId', value: q.get('targetId') || '', placeholder: 'ID akun / item (opsional)' });
  const filter = h('form', { class: 'toolbar' }, actionSel, actorSel, target, h('button', { class: 'btn small', type: 'submit' }, 'Saring'));
  filter.addEventListener('submit', (e) => {
    e.preventDefault();
    const p = new URLSearchParams();
    if (actionSel.value) p.set('action', actionSel.value);
    if (actorSel.value) p.set('actorId', actorSel.value);
    if (target.value.trim()) p.set('targetId', target.value.trim());
    location.hash = '#/audit' + (p.toString() ? '?' + p : '');
  });

  const list = h('div', null, loading());
  const more = h('button', { class: 'btn secondary', hidden: true }, 'Muat lebih lama');
  const entries = [];
  let beforeId = null;
  const load = async () => {
    const p = new URLSearchParams(q);
    p.set('limit', '50');
    if (beforeId) p.set('beforeId', beforeId);
    try {
      const page = await busy(more, () => api.get('/api/admin/audit?' + p), 'Memuat…');
      entries.push(...page.entries);
      beforeId = page.nextBeforeId;
      mount(list, auditTable(entries));
      more.hidden = !beforeId;
    } catch (err) { mount(list, errorNote(err, load)); }
  };
  more.addEventListener('click', load);
  mount(body, filter, list, h('div', { class: 'form-actions mt' }, more));
  await load();
}

// ---------- Boot ----------
// Re-render only when who is signed in (or their active role) changes, not on every token refresh.
let sessionKey = '';
api.onSessionChange((acc) => {
  const key = acc ? `${acc.id}:${acc.role}` : '';
  if (key === sessionKey) return;
  sessionKey = key;
  if (booted) render();
});
window.addEventListener('hashchange', render);
let booted = false;
(async () => {
  await api.restoreSession();
  booted = true;
  render();
})();
