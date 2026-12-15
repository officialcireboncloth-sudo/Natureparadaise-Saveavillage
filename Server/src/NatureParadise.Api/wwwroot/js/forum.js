// Forum pages: categories, category thread list, thread view, new thread + staff moderation tools.
import * as api from './api.js';
import {
  h, mount, note, errorNote, empty, pageHead, toast, openDialog, confirmDialog,
  fmtNum, busy, hashFor, go, icon, authorLink, timeEl, pager, formError,
} from './ui.js';
import { renderMarkdown, markdownEditor } from './markdown.js';

export const BUG_STATUS = {
  baru: ['Baru', 'blue'],
  dicek: ['Sedang dicek', 'gold'],
  diperbaiki: ['Diperbaiki', 'green'],
  ditolak: ['Ditolak', 'gray'],
};
export function bugChip(status) {
  if (!status) return null;
  const [label, color] = BUG_STATUS[status] || [status, 'gray'];
  return h('span', { class: `badge ${color} bug` }, `Bug: ${label}`);
}
const REPORT_REASONS = { spam: 'Spam', kasar: 'Kasar / tidak pantas', lainnya: 'Lainnya' };
export const reportReasonLabel = (r) => REPORT_REASONS[r] || r;

export function getCategories() {
  return api.get('/api/forum/categories', { auth: 'optional' });
}

function threadBadges(t) {
  return [
    t.isPinned ? h('span', { class: 'badge gold', title: 'Disematkan' }, icon('pin', { size: 12 }), ' Disematkan') : null,
    t.isLocked ? h('span', { class: 'badge gray', title: 'Dikunci' }, icon('lock', { size: 12 }), ' Dikunci') : null,
    t.isHidden ? h('span', { class: 'badge red' }, 'Disembunyikan') : null,
    bugChip(t.bugStatus),
  ].filter(Boolean).flatMap(b => [b, ' ']);
}

/** Shows an API error from a forum write: cooldown / write blocked / validation. */
function forumErrorText(err) {
  if (err.code === 'forum_cooldown') {
    const s = err.problem?.retryAfterSeconds;
    return s && !err.message.includes(String(s)) ? `${err.message} Coba lagi dalam ${fmtNum(s)} detik.` : err.message;
  }
  const extra = err.errors ? Object.values(err.errors).flat() : [];
  return [err.message, ...extra].join(' ');
}

const loginHref = () => '#/masuk?next=' + encodeURIComponent(location.hash.slice(1));

// ======================================================================
// Forum home
// ======================================================================
export async function home(view, ctx) {
  let cats, recent;
  try {
    [cats, recent] = await Promise.all([getCategories(), api.get('/api/forum/recent?count=8', { auth: 'optional' }).catch(() => [])]);
  } catch (err) { mount(view, pageHead('Forum'), errorNote(err, ctx.rerender)); return; }

  const rows = cats.map(c => h('tr', null,
    h('td', { 'data-label': 'Kategori' },
      h('a', { class: 'cat-name', href: `#/forum/${encodeURIComponent(c.slug)}` }, c.name), ' ',
      c.staffOnlyThreads ? h('span', { class: 'badge gold' }, 'Pengumuman') : null, ' ',
      c.isBugReports ? h('span', { class: 'badge blue' }, 'Laporan bug') : null,
      c.description ? h('div', { class: 'small-text muted' }, c.description) : null),
    h('td', { class: 'num', 'data-label': 'Thread' }, fmtNum(c.threadCount)),
    h('td', { class: 'num', 'data-label': 'Postingan' }, fmtNum(c.postCount)),
    h('td', { 'data-label': 'Terakhir' }, c.lastThread
      ? h('div', { class: 'last-thread' }, h('a', { href: `#/forum/utas/${c.lastThread.id}` }, c.lastThread.title),
        h('small', { class: 'muted' }, c.lastThread.lastPostAuthor ? `${c.lastThread.lastPostAuthor} · ` : '', timeEl(c.lastThread.lastPostAtUtc)))
      : h('span', { class: 'muted' }, 'Belum ada thread'))));

  mount(view,
    pageHead('Forum Warga', 'Ngobrol, berbagi tips bertani dan memancing, dan laporkan bug.'),
    api.isLoggedIn() ? null : note('info', h('p', null, 'Siapa saja bisa membaca forum. ', h('a', { href: loginHref() }, 'Masuk'), ' untuk membuat thread dan membalas.')),
    cats.length ? h('div', { class: 'table-wrap' }, h('table', { class: 'stack forum-cats' },
      h('thead', null, h('tr', null, h('th', null, 'Kategori'), h('th', { class: 'num' }, 'Thread'), h('th', { class: 'num' }, 'Postingan'), h('th', null, 'Thread terakhir'))),
      h('tbody', null, rows))) : empty('Belum ada kategori'),
    recent.length ? h('section', { class: 'card mt' }, h('h2', null, 'Aktivitas terbaru'), threadList(recent, { showCategory: true, cats })) : null);
}

function threadList(threads, { showCategory = false, cats = [] } = {}) {
  const catName = (slug) => cats.find(c => c.slug === slug)?.name || slug;
  return h('ul', { class: 'threads' }, threads.map(t => h('li', { class: `thread-row ${t.isPinned ? 'pinned' : ''} ${t.isHidden ? 'is-hidden' : ''}` },
    h('div', { class: 'thread-main' },
      h('div', { class: 'thread-badges' }, threadBadges(t)),
      h('a', { class: 'thread-title', href: `#/forum/utas/${t.id}` }, t.title),
      h('div', { class: 'small-text muted' },
        'oleh ', authorLink(t.author), ' · ', timeEl(t.createdAtUtc),
        showCategory ? [' · di ', h('a', { href: `#/forum/${encodeURIComponent(t.categorySlug)}` }, catName(t.categorySlug))] : null)),
    h('div', { class: 'thread-count' }, h('strong', null, fmtNum(t.replyCount)), h('span', null, 'balasan')),
    h('div', { class: 'thread-last small-text' }, timeEl(t.lastPostAtUtc), t.lastPostAuthor ? h('span', { class: 'muted' }, ` oleh ${t.lastPostAuthor}`) : null))));
}

// ======================================================================
// Category
// ======================================================================
export async function category(view, ctx) {
  const slug = ctx.params.slug;
  const page = Math.max(0, parseInt(ctx.query.get('hal') || '0', 10) || 0);
  const sort = ctx.query.get('urut') === 'new' ? 'new' : 'active';
  const q = ctx.query.get('q') || '';
  let res;
  try {
    const p = new URLSearchParams({ page: String(page), sort });
    if (q) p.set('q', q);
    res = await api.get(`/api/forum/categories/${encodeURIComponent(slug)}/threads?${p}`, { auth: 'optional' });
  } catch (err) {
    mount(view, h('p', { class: 'crumbs' }, h('a', { href: '#/forum' }, 'Forum')),
      err.status === 404 ? empty('Kategori tidak ditemukan', null, h('a', { class: 'btn secondary', href: '#/forum' }, 'Kembali ke Forum')) : errorNote(err, ctx.rerender));
    return;
  }
  const c = res.category || { slug, name: slug };
  document.title = `${c.name} — Forum Nature Paradise`;

  let newBtn = null;
  if (!api.isLoggedIn()) newBtn = h('a', { class: 'btn secondary', href: loginHref() }, 'Masuk untuk membuat thread');
  else if (!c.staffOnlyThreads || api.isStaff()) newBtn = h('a', { class: 'btn', href: `#/forum/${encodeURIComponent(slug)}/baru` }, 'Thread baru');

  const qInput = h('input', { type: 'search', id: 'tq', value: q, placeholder: 'Cari judul thread…' });
  const sortSel = h('select', { id: 'ts' }, h('option', { value: 'active' }, 'Aktivitas terbaru'), h('option', { value: 'new' }, 'Thread terbaru'));
  sortSel.value = sort;
  const apply = () => go(`/forum/${slug}`, { q: qInput.value.trim(), urut: sortSel.value === 'active' ? '' : sortSel.value });
  const form = h('form', { class: 'toolbar', role: 'search' },
    h('div', { class: 'field wide' }, h('label', { for: 'tq' }, 'Cari'), qInput),
    h('div', { class: 'field' }, h('label', { for: 'ts' }, 'Urutkan'), sortSel),
    h('button', { class: 'btn', type: 'submit' }, 'Cari'));
  form.addEventListener('submit', (e) => { e.preventDefault(); apply(); });
  sortSel.addEventListener('change', apply);

  mount(view,
    h('p', { class: 'crumbs' }, h('a', { href: '#/forum' }, 'Forum'), ' › ', c.name),
    pageHead(c.name, c.description || null, newBtn),
    c.staffOnlyThreads && !api.isStaff() ? note('info', h('p', null, 'Thread di kategori ini hanya dibuat oleh pengurus desa. Anda tetap bisa membalas.')) : null,
    c.isBugReports ? note('game', h('p', null, 'Saat melaporkan bug, tulis versi game, langkah untuk mengulanginya, dan apa yang Anda harapkan terjadi.')) : null,
    form,
    res.threads.length ? h('div', { class: 'card flush' }, threadList(res.threads))
      : empty(q ? 'Tidak ada thread yang cocok' : 'Belum ada thread', q ? 'Coba kata kunci lain.' : 'Mulai obrolan pertama di kategori ini.'),
    pager(res.page, res.total, res.pageSize || 20, p => hashFor(`/forum/${slug}`, { q, urut: sort === 'active' ? '' : sort, hal: p || '' })));
}

// ======================================================================
// New thread
// ======================================================================
export async function newThread(view, ctx) {
  const slug = ctx.params.slug;
  let cats;
  try { cats = await getCategories(); } catch (err) { mount(view, errorNote(err, ctx.rerender)); return; }
  const c = cats.find(x => x.slug === slug);
  if (!c) { mount(view, empty('Kategori tidak ditemukan', null, h('a', { class: 'btn secondary', href: '#/forum' }, 'Kembali ke Forum'))); return; }
  if (c.staffOnlyThreads && !api.isStaff()) {
    mount(view, empty('Khusus pengurus', 'Thread di kategori ini hanya bisa dibuat oleh pengurus desa.', h('a', { class: 'btn secondary', href: `#/forum/${encodeURIComponent(slug)}` }, 'Kembali')));
    return;
  }
  const err = formError();
  const title = h('input', { type: 'text', name: 'title', id: 'nt_title', maxlength: 120, required: true, autofocus: true, placeholder: c.isBugReports ? 'mis. Ikan tidak muncul di Danau saat hujan' : 'Judul thread' });
  const editor = markdownEditor({ name: 'body', rows: 10, maxlength: 10000, id: 'nt_body', placeholder: c.isBugReports ? 'Versi game, langkah-langkah, dan apa yang terjadi…' : 'Tulis isi thread…' });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Kirim thread');
  const form = h('form', { class: 'form card', novalidate: true },
    err.el,
    h('div', { class: 'field' }, h('label', { for: 'nt_title' }, 'Judul'), title, h('span', { class: 'hint' }, '5–120 karakter.'), h('span', { class: 'error', 'data-error-for': 'title' })),
    h('div', { class: 'field' }, h('label', { for: 'nt_body' }, 'Isi'), editor.el, h('span', { class: 'error', 'data-error-for': 'body' })),
    h('div', { class: 'form-actions' }, submit, h('a', { class: 'btn secondary', href: `#/forum/${encodeURIComponent(slug)}` }, 'Batal')));
  const setErr = (name, msg) => { const s = form.querySelector(`[data-error-for="${name}"]`); if (s) s.textContent = msg; };
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide(); setErr('title', ''); setErr('body', '');
    const t = title.value.trim(), b = editor.textarea.value.trim();
    let bad = false;
    if (t.length < 5 || t.length > 120) { setErr('title', 'Judul harus 5–120 karakter.'); bad = true; }
    if (b.length < 2) { setErr('body', 'Isi minimal 2 karakter.'); bad = true; }
    if (bad) return;
    try {
      const thread = await busy(submit, () => api.post(`/api/forum/categories/${encodeURIComponent(slug)}/threads`, { title: t, body: b }), 'Mengirim…');
      toast('Thread dibuat.');
      go(`/forum/utas/${thread.id}`);
    } catch (ex) {
      for (const [k, v] of Object.entries(ex.errors || {})) setErr(k, [].concat(v).join(' '));
      err.show(ex.code === 'forum_cooldown' ? forumErrorText(ex) : ex.message);
    }
  });
  mount(view,
    h('p', { class: 'crumbs' }, h('a', { href: '#/forum' }, 'Forum'), ' › ', h('a', { href: `#/forum/${encodeURIComponent(slug)}` }, c.name), ' › Thread baru'),
    pageHead('Thread baru', `di ${c.name}`),
    form);
}

// ======================================================================
// Thread
// ======================================================================
export async function thread(view, ctx) {
  const id = ctx.params.id;
  const halRaw = ctx.query.get('hal');
  const page = halRaw === 'akhir' ? -1 : Math.max(0, parseInt(halRaw || '0', 10) || 0);
  const focusPost = ctx.query.get('post');
  let res, cats;
  try {
    [res, cats] = await Promise.all([
      api.get(`/api/forum/threads/${encodeURIComponent(id)}?page=${page}`, { auth: 'optional' }),
      getCategories().catch(() => []),
    ]);
  } catch (err) {
    mount(view, h('p', { class: 'crumbs' }, h('a', { href: '#/forum' }, 'Forum')),
      err.status === 404 ? empty('Thread tidak ditemukan', 'Mungkin sudah dihapus atau disembunyikan.', h('a', { class: 'btn secondary', href: '#/forum' }, 'Kembali ke Forum')) : errorNote(err, ctx.rerender));
    return;
  }
  const t = res.thread;
  const staff = api.isStaff();
  const me = api.getAccount();
  const cat = cats.find(c => c.slug === t.categorySlug) || { slug: t.categorySlug, name: t.categorySlug };
  document.title = `${t.title} — Forum Nature Paradise`;

  const reload = (params = {}) => {
    const target = hashFor(`/forum/utas/${id}`, { hal: res.page || '', ...params });
    if (location.hash === target) ctx.rerender(); else location.hash = target;
  };

  const posts = h('div', { class: 'posts' }, res.posts.map(p => postEl(p, { t, staff, me, reload })));

  // Reply area
  let replyArea;
  if (!api.isLoggedIn()) {
    replyArea = h('div', { class: 'card reply-box center' }, h('p', null, 'Ingin ikut ngobrol?'), h('a', { class: 'btn', href: loginHref() }, 'Masuk untuk membalas'));
  } else if (!res.canReply) {
    replyArea = note('info', h('p', null, res.replyBlockedReason || (t.isLocked ? 'Thread ini dikunci.' : 'Anda belum bisa membalas thread ini.')));
  } else {
    const err = formError();
    const editor = markdownEditor({ name: 'body', rows: 5, maxlength: 10000, placeholder: 'Tulis balasan…', id: 'reply_body' });
    const submit = h('button', { class: 'btn', type: 'submit' }, 'Kirim balasan');
    const form = h('form', { class: 'card reply-box form', novalidate: true },
      h('h2', null, 'Balas'), err.el, editor.el, h('div', { class: 'form-actions' }, submit));
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      err.hide();
      const body = editor.textarea.value.trim();
      if (body.length < 2) { err.show('Balasan minimal 2 karakter.'); return; }
      try {
        const post = await busy(submit, () => api.post(`/api/forum/threads/${encodeURIComponent(id)}/posts`, { body }), 'Mengirim…');
        editor.reset();
        toast('Balasan terkirim.');
        location.hash = hashFor(`/forum/utas/${id}`, { hal: 'akhir', post: post?.id });
      } catch (ex) { err.show(forumErrorText(ex)); }
    });
    replyArea = form;
  }

  mount(view,
    h('p', { class: 'crumbs' }, h('a', { href: '#/forum' }, 'Forum'), ' › ', h('a', { href: `#/forum/${encodeURIComponent(cat.slug)}` }, cat.name)),
    h('header', { class: 'thread-head' },
      h('div', { class: 'thread-badges' }, threadBadges(t)),
      h('h1', null, t.title),
      h('p', { class: 'muted small-text' }, 'Dibuka oleh ', authorLink(t.author), ' · ', timeEl(t.createdAtUtc), ` · ${fmtNum(t.replyCount)} balasan`)),
    staff ? staffTools(t, cats, reload) : null,
    pager(res.page, res.total, res.pageSize || 20, p => hashFor(`/forum/utas/${id}`, { hal: p || '' })),
    posts,
    pager(res.page, res.total, res.pageSize || 20, p => hashFor(`/forum/utas/${id}`, { hal: p || '' })),
    replyArea);

  if (focusPost) {
    requestAnimationFrame(() => setTimeout(() => {
      const el = document.getElementById(`post-${focusPost}`);
      if (el) { el.scrollIntoView({ behavior: 'smooth', block: 'center' }); el.classList.add('flash'); }
    }, 50));
  }
}

function postEl(p, { t, staff, me, reload }) {
  const bodyHolder = h('div', { class: 'post-body' });
  const drawBody = () => {
    if (p.isHidden) {
      mount(bodyHolder,
        h('p', { class: 'hidden-note' }, `Postingan disembunyikan${p.hiddenReason ? ': ' + p.hiddenReason : '.'}`),
        p.body != null ? h('div', { class: 'hidden-body' }, renderMarkdown(p.body)) : null);
    } else mount(bodyHolder, renderMarkdown(p.body || ''));
  };
  drawBody();

  const likeBtn = h('button', { type: 'button', class: `like-btn ${p.likedByMe ? 'liked' : ''}`, 'aria-pressed': String(!!p.likedByMe),
    disabled: !api.isLoggedIn() || p.isHidden ? true : null, title: api.isLoggedIn() ? (p.likedByMe ? 'Batal suka' : 'Suka') : 'Masuk untuk menyukai' },
  icon('heart', { size: 16 }), h('span', null, fmtNum(p.likeCount)));
  likeBtn.addEventListener('click', async () => {
    try {
      const r = await busy(likeBtn, () => p.likedByMe ? api.del(`/api/forum/posts/${p.id}/like`) : api.post(`/api/forum/posts/${p.id}/like`, {}));
      p.likeCount = r.likeCount; p.likedByMe = r.likedByMe;
      likeBtn.classList.toggle('liked', p.likedByMe);
      likeBtn.setAttribute('aria-pressed', String(p.likedByMe));
      likeBtn.title = p.likedByMe ? 'Batal suka' : 'Suka';
      likeBtn.lastChild.textContent = fmtNum(p.likeCount);
    } catch (err) { toast(err.message, 'error'); }
  });

  const actions = h('div', { class: 'post-actions' }, likeBtn);
  const isMine = me && p.author?.id === me.id;
  if (api.isLoggedIn() && !isMine && !p.isHidden) actions.appendChild(h('button', { type: 'button', class: 'link-btn', onclick: () => reportDialog(p) }, icon('flag', { size: 14 }), 'Laporkan'));
  if (p.canEdit && !p.isHidden) actions.appendChild(h('button', { type: 'button', class: 'link-btn', onclick: () => startEdit() }, 'Sunting'));
  if (p.canDelete && !p.isHidden) actions.appendChild(h('button', { type: 'button', class: 'link-btn danger', onclick: () => doDelete() }, 'Hapus'));
  if (staff) {
    actions.appendChild(h('button', { type: 'button', class: 'link-btn staff', onclick: () => hidePost() }, p.isHidden ? 'Tampilkan' : 'Sembunyikan'));
    if (!isMine && p.author) actions.appendChild(h('button', { type: 'button', class: 'link-btn staff', onclick: () => muteDialog(p.author) }, 'Bisukan penulis'));
  }

  const startEdit = () => {
    const editor = markdownEditor({ value: p.body || '', rows: 6, maxlength: 10000 });
    const errBox = formError();
    const save = h('button', { class: 'btn small', type: 'button' }, 'Simpan');
    const cancel = h('button', { class: 'btn small secondary', type: 'button', onclick: () => { drawBody(); actions.hidden = false; } }, 'Batal');
    save.addEventListener('click', async () => {
      errBox.hide();
      const body = editor.textarea.value.trim();
      if (body.length < 2) { errBox.show('Isi minimal 2 karakter.'); return; }
      try {
        const updated = await busy(save, () => api.put(`/api/forum/posts/${p.id}`, { body }), 'Menyimpan…');
        Object.assign(p, updated || { body });
        drawBody();
        actions.hidden = false;
        if (p.editedAtUtc) mount(editedEl, ' · disunting');
        toast('Postingan diperbarui.');
      } catch (err) { errBox.show(forumErrorText(err)); }
    });
    actions.hidden = true;
    mount(bodyHolder, h('div', { class: 'form' }, errBox.el, editor.el, h('div', { class: 'form-actions' }, save, cancel)));
    editor.textarea.focus();
  };

  const doDelete = async () => {
    const ok = await confirmDialog(p.isOpening ? 'Hapus thread?' : 'Hapus postingan?',
      p.isOpening ? 'Ini postingan pembuka. Menghapusnya akan menyembunyikan seluruh thread.' : 'Postingan akan disembunyikan dari forum.',
      { confirmText: 'Hapus', danger: true });
    if (!ok) return;
    try {
      await api.del(`/api/forum/posts/${p.id}`);
      toast(p.isOpening ? 'Thread dihapus.' : 'Postingan dihapus.');
      if (p.isOpening && !staff) go(`/forum/${t.categorySlug}`); else reload();
    } catch (err) { toast(err.message, 'error'); }
  };

  const hidePost = async () => {
    const hiding = !p.isHidden;
    let reason = '';
    if (hiding) {
      reason = await promptText('Sembunyikan postingan', 'Alasan (terlihat oleh semua warga)', { placeholder: 'mis. Spam', confirmText: 'Sembunyikan', required: true });
      if (reason == null) return;
    } else if (!await confirmDialog('Tampilkan postingan?', 'Postingan akan terlihat lagi oleh semua warga.', { confirmText: 'Tampilkan' })) return;
    try {
      await api.post(`/api/staff/forum/posts/${p.id}/hide`, { hidden: hiding, reason });
      toast(hiding ? 'Postingan disembunyikan.' : 'Postingan ditampilkan lagi.');
      reload();
    } catch (err) { toast(err.message, 'error'); }
  };

  const editedEl = h('span', null, p.editedAtUtc ? ' · disunting' : '');
  return h('article', { class: `post ${p.isHidden ? 'hidden-post' : ''} ${p.isOpening ? 'opening' : ''}`, id: `post-${p.id}` },
    h('aside', { class: 'post-author' },
      h('span', { class: 'avatar', 'aria-hidden': 'true' }, (p.author?.username || '?').slice(0, 1)),
      h('div', null, authorLink(p.author))),
    h('div', { class: 'post-main' },
      h('div', { class: 'post-meta small-text muted' }, timeEl(p.createdAtUtc), editedEl, p.isOpening ? ' · pembuka' : ''),
      bodyHolder,
      actions));
}

/** Small dialog asking for one line of text. Resolves to the text or null. */
export function promptText(title, label, { placeholder = '', confirmText = 'Simpan', required = false, value = '', multiline = false, danger = false } = {}) {
  const input = multiline ? h('textarea', { id: 'pt_input', maxlength: 500, placeholder }) : h('input', { type: 'text', id: 'pt_input', maxlength: 200, placeholder, autofocus: true });
  input.value = value;
  const errEl = h('span', { class: 'error' });
  return openDialog(title, (close) => {
    const ok = () => {
      const v = input.value.trim();
      if (required && !v) { errEl.textContent = 'Wajib diisi.'; input.classList.add('invalid'); return; }
      close(v);
    };
    input.addEventListener('keydown', (e) => { if (e.key === 'Enter' && !multiline) { e.preventDefault(); ok(); } });
    return {
      body: h('div', { class: 'field' }, h('label', { for: 'pt_input' }, label), input, errEl),
      actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close(null) }, 'Batal'),
        h('button', { class: `btn ${danger ? 'danger' : ''}`, type: 'button', onclick: ok }, confirmText)],
    };
  }).then(v => (v === undefined ? null : v));
}

function reportDialog(p) {
  const radios = Object.entries(REPORT_REASONS).map(([value, label], i) =>
    h('label', { class: 'check' }, h('input', { type: 'radio', name: 'reason', value, checked: i === 0 }), label));
  const noteInput = h('textarea', { id: 'rp_note', maxlength: 500, placeholder: 'Keterangan tambahan (opsional)' });
  const errEl = h('div', { class: 'note error', hidden: true, role: 'alert' });
  return openDialog('Laporkan postingan', (close) => {
    const send = h('button', { class: 'btn danger', type: 'button' }, 'Kirim laporan');
    send.addEventListener('click', async () => {
      errEl.hidden = true;
      const reason = radios.map(r => r.querySelector('input')).find(i => i.checked)?.value || 'lainnya';
      try {
        await busy(send, () => api.post(`/api/forum/posts/${p.id}/report`, { reason, note: noteInput.value.trim() }), 'Mengirim…');
        close(true);
      } catch (err) {
        if (err.code === 'already_reported') { toast(err.message || 'Anda sudah melaporkan postingan ini.', 'error'); close(false); return; }
        mount(errEl, h('div', null, h('p', null, err.message)));
        errEl.hidden = false;
      }
    });
    return {
      body: [h('p', null, 'Pengurus desa akan memeriksa postingan ini. Pilih alasan:'),
        h('div', { class: 'radio-group', role: 'radiogroup' }, radios),
        h('div', { class: 'field' }, h('label', { for: 'rp_note' }, 'Keterangan'), noteInput), errEl],
      actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close(false) }, 'Batal'), send],
    };
  }).then(ok => { if (ok) toast('Terima kasih, laporan terkirim ke pengurus.'); });
}

/** Staff: mute (or unmute) an account in the forum. author = {id, username}. */
export function muteDialog(author, onDone) {
  const hours = h('select', { id: 'mute_hours' },
    [[1, '1 jam'], [24, '1 hari'], [72, '3 hari'], [168, '1 minggu'], [720, '30 hari'], [0, 'Cabut bisukan']].map(([v, l]) => h('option', { value: v }, l)));
  hours.value = '24';
  const reason = h('input', { type: 'text', id: 'mute_reason', maxlength: 200, placeholder: 'mis. Spam berulang' });
  const errEl = h('div', { class: 'note error', hidden: true, role: 'alert' });
  return openDialog(`Bisukan ${author.username} di forum`, (close) => {
    const saveBtn = h('button', { class: 'btn danger', type: 'button' }, 'Simpan');
    saveBtn.addEventListener('click', async () => {
      errEl.hidden = true;
      const n = parseInt(hours.value, 10);
      if (n > 0 && !reason.value.trim()) { mount(errEl, h('div', null, h('p', null, 'Alasan wajib diisi.'))); errEl.hidden = false; return; }
      try {
        await busy(saveBtn, () => api.post(`/api/staff/forum/mute/${author.id}`, { hours: n, reason: reason.value.trim() }), 'Menyimpan…');
        close(n);
      } catch (err) { mount(errEl, h('div', null, h('p', null, forumErrorText(err)))); errEl.hidden = false; }
    });
    return {
      body: [h('p', null, 'Warga yang dibisukan tetap bisa membaca, tetapi tidak bisa membuat thread atau membalas.'),
        h('div', { class: 'field' }, h('label', { for: 'mute_hours' }, 'Lama'), hours),
        h('div', { class: 'field' }, h('label', { for: 'mute_reason' }, 'Alasan'), reason), errEl],
      actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), saveBtn],
    };
  }).then(n => {
    if (n === undefined) return;
    toast(n === 0 ? `Bisukan ${author.username} dicabut.` : `${author.username} dibisukan selama ${hours.selectedOptions[0]?.textContent}.`);
    onDone?.();
  });
}

function staffTools(t, cats, reload) {
  const noteInput = h('input', { type: 'text', id: 'st_note', maxlength: 200, placeholder: 'Catatan untuk log moderasi (opsional)' });
  const apply = async (btn, change, msg, confirm) => {
    if (confirm && !await confirmDialog(confirm[0], confirm[1], { confirmText: confirm[2] || 'Ya, lanjutkan', danger: !!confirm[3] })) return;
    try {
      await busy(btn, () => api.post(`/api/staff/forum/threads/${t.id}`, { ...change, note: noteInput.value.trim() || null }), '…');
      toast(msg);
      reload();
    } catch (err) { toast(forumErrorText(err), 'error'); }
  };
  const btn = (label, cls, fn) => { const b = h('button', { type: 'button', class: `btn small ${cls}` }, label); b.addEventListener('click', () => fn(b)); return b; };

  const moveSel = h('select', { id: 'st_move', 'aria-label': 'Pindah ke kategori' }, cats.map(c => h('option', { value: c.id }, c.name)));
  const current = cats.find(c => c.slug === t.categorySlug);
  if (current) moveSel.value = String(current.id);
  const moveBtn = btn('Pindahkan', 'secondary', (b) => {
    const target = cats.find(c => String(c.id) === moveSel.value);
    if (!target || target.slug === t.categorySlug) { toast('Pilih kategori lain.', 'error'); return; }
    apply(b, { categoryId: target.id }, `Thread dipindah ke ${target.name}.`, ['Pindahkan thread?', `Thread akan dipindah ke "${target.name}".`, 'Pindahkan']);
  });

  let bugRow = null;
  if (t.bugStatus != null) {
    const bugSel = h('select', { id: 'st_bug', 'aria-label': 'Status bug' }, Object.entries(BUG_STATUS).map(([v, [l]]) => h('option', { value: v }, l)));
    bugSel.value = t.bugStatus;
    bugRow = h('div', { class: 'staff-row' }, h('label', { for: 'st_bug' }, 'Status bug'), bugSel,
      btn('Simpan status', 'secondary', (b) => apply(b, { bugStatus: bugSel.value }, `Status bug: ${BUG_STATUS[bugSel.value][0]}.`)));
  }

  return h('details', { class: 'card staff-tools' },
    h('summary', null, 'Alat pengurus'),
    h('div', { class: 'staff-row' },
      btn(t.isPinned ? 'Lepas sematan' : 'Sematkan', 'secondary', (b) => apply(b, { pinned: !t.isPinned }, t.isPinned ? 'Sematan dilepas.' : 'Thread disematkan.')),
      btn(t.isLocked ? 'Buka kunci' : 'Kunci', 'secondary', (b) => apply(b, { locked: !t.isLocked }, t.isLocked ? 'Thread dibuka.' : 'Thread dikunci.',
        t.isLocked ? null : ['Kunci thread?', 'Warga tidak bisa membalas lagi.', 'Kunci'])),
      btn(t.isHidden ? 'Tampilkan thread' : 'Sembunyikan thread', t.isHidden ? 'secondary' : 'danger', (b) => apply(b, { hidden: !t.isHidden }, t.isHidden ? 'Thread ditampilkan.' : 'Thread disembunyikan.',
        t.isHidden ? null : ['Sembunyikan thread?', 'Thread tidak akan terlihat oleh warga.', 'Sembunyikan', true]))),
    h('div', { class: 'staff-row' }, h('label', { for: 'st_move' }, 'Kategori'), moveSel, moveBtn),
    bugRow,
    h('div', { class: 'staff-row' }, h('label', { for: 'st_note' }, 'Catatan'), noteInput));
}


