// Panel Pengurus: staff (Admin/Moderator) pages — articles, media, gallery, forum reports, moderation log —
// plus admin-only portal pages: forum categories, game releases, portal settings.
import * as api from './api.js';
import {
  h, mount, note, errorNote, empty, table, toast, openDialog, confirmDialog,
  fmtNum, fmtDateTime, fmtDate, field, formError, showFieldErrors, clearFieldErrors, setFieldError, busy, hashFor, go,
  authorLink, fmtBytes, safeImg,
} from './ui.js';
import { shell, withReauth } from './admin.js';
import { renderMarkdown, markdownHint } from './markdown.js';
import { getCategories, muteDialog, reportReasonLabel, promptText } from './forum.js';

const KINDS = { news: 'Kabar Desa', guide: 'Panduan', feature: 'Fitur (Kenali Game)' };
const KIND_ROUTE = { news: '/kabar', guide: '/panduan', feature: '/kenali-game' };
const IMAGE_TYPES = ['image/png', 'image/jpeg', 'image/webp'];
const MAX_UPLOAD = 2 * 1024 * 1024;

const intInput = (name, value, attrs = {}) => h('input', { type: 'number', name, value: value ?? '', step: 1, inputmode: 'numeric', ...attrs });

/** Shows validation errors (field-level where possible) for a form + error box. */
function showErrors(form, err, ex) {
  const rest = showFieldErrors(form, ex);
  err.show(ex, rest);
}

/** Uploads one image file, validating type and size first. Returns the Media object. */
async function uploadImage(file) {
  if (!IMAGE_TYPES.includes(file.type)) throw new Error('Hanya gambar PNG, JPG, atau WebP.');
  if (file.size > MAX_UPLOAD) throw new Error(`Ukuran ${fmtBytes(file.size)} melebihi batas 2 MB.`);
  const fd = new FormData();
  fd.append('file', file, file.name);
  try {
    return await api.upload('/api/staff/media', fd);
  } catch (err) {
    if (err.status === 413) throw new Error('File terlalu besar (maksimal 2 MB).');
    if (err.status === 415) throw new Error(err.problem?.detail || 'Jenis file tidak didukung. Gunakan PNG, JPG, atau WebP.');
    throw err;
  }
}

// ======================================================================
// Artikel
// ======================================================================
export async function articles(view, ctx) {
  const kind = KINDS[ctx.query.get('jenis')] ? ctx.query.get('jenis') : '';
  const body = shell(view, ctx, 'Artikel', 'Kabar Desa, bab Panduan, dan fitur di halaman Kenali Game.',
    h('a', { class: 'btn', href: hashFor('/pengurus/artikel/edit', { kind: kind || 'news' }) }, 'Artikel baru'));
  let rows;
  try { rows = await api.get('/api/staff/articles' + (kind ? `?kind=${kind}` : '')); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const del = async (a, btn) => {
    if (!await confirmDialog('Hapus artikel?', `"${a.title}" akan dihapus permanen dan tidak bisa dikembalikan.`, { confirmText: 'Hapus', danger: true })) return;
    try { await busy(btn, () => api.del(`/api/staff/articles/${a.id}`), '…'); toast('Artikel dihapus.'); ctx.rerender(); } catch (err) { toast(err.message, 'error'); }
  };

  mount(body,
    h('div', { class: 'tabs' },
      h('a', { href: '#/pengurus/artikel', class: kind ? '' : 'active' }, 'Semua'),
      Object.entries(KINDS).map(([k, l]) => h('a', { href: hashFor('/pengurus/artikel', { jenis: k }), class: kind === k ? 'active' : '' }, l))),
    rows.length ? table([
      { label: 'Judul', render: a => h('span', null, h('a', { href: hashFor('/pengurus/artikel/edit', { id: a.id }) }, h('strong', null, a.title)), h('br'), h('small', { class: 'muted' }, a.slug)) },
      { label: 'Jenis', render: a => KINDS[a.kind] || a.kind },
      { label: 'Status', render: a => a.published ? h('span', { class: 'badge green' }, 'Terbit') : h('span', { class: 'badge gray' }, 'Draf') },
      { label: 'Urutan', cls: 'num', render: a => fmtNum(a.sortOrder) },
      { label: 'Diperbarui', render: a => h('span', { class: 'small-text nowrap' }, fmtDateTime(a.updatedAtUtc)) },
      { label: '', cls: 'actions', render: a => {
        const d = h('button', { class: 'btn small danger', type: 'button' }, 'Hapus');
        d.addEventListener('click', () => del(a, d));
        return h('span', null,
          h('a', { class: 'btn small', href: hashFor('/pengurus/artikel/edit', { id: a.id }) }, 'Sunting'),
          h('a', { class: 'btn small secondary', href: `#${KIND_ROUTE[a.kind] || '/kabar'}/${encodeURIComponent(a.slug)}` }, 'Lihat'), d);
      } },
    ], rows) : empty('Belum ada artikel', 'Tulis kabar, panduan, atau fitur pertama.'));
}

export async function articleEditor(view, ctx) {
  const id = ctx.query.get('id');
  const body = shell(view, ctx, id ? 'Sunting artikel' : 'Artikel baru', 'Isi ditulis dengan Markdown sederhana. Pratinjau tampil di samping.',
    h('a', { class: 'btn secondary', href: '#/pengurus/artikel' }, '‹ Daftar artikel'));
  let a, media;
  try {
    [a, media] = await Promise.all([
      id ? api.get(`/api/staff/articles/${encodeURIComponent(id)}`) : Promise.resolve(null),
      api.get('/api/staff/media').catch(() => []),
    ]);
  } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  a = a || { kind: KINDS[ctx.query.get('kind')] ? ctx.query.get('kind') : 'news', slug: '', title: '', summary: '', body: '', coverMediaId: null, sortOrder: 0, published: false };
  let images = (media || []).filter(m => IMAGE_TYPES.includes(m.contentType));

  const err = formError();
  const kind = h('select', { name: 'kind' }, Object.entries(KINDS).map(([k, l]) => h('option', { value: k }, l)));
  kind.value = a.kind;
  const title = h('input', { type: 'text', name: 'title', value: a.title, maxlength: 150, required: true });
  const slug = h('input', { type: 'text', name: 'slug', value: a.slug, maxlength: 100, placeholder: 'otomatis dari judul' });
  const summary = h('textarea', { name: 'summary', maxlength: 300, rows: 2 });
  summary.value = a.summary || '';
  const sortOrder = intInput('sortOrder', a.sortOrder ?? 0);
  const published = h('input', { type: 'checkbox', name: 'published', checked: !!a.published });
  const text = h('textarea', { name: 'body', rows: 18, class: 'mono', id: 'art_body' });
  text.value = a.body || '';
  const preview = h('div', { class: 'md-preview live' });
  const drawPreview = () => mount(preview, h('h1', null, title.value || 'Judul artikel'), summary.value ? h('p', { class: 'lead' }, summary.value) : null, renderMarkdown(text.value));
  [text, title, summary].forEach(i => i.addEventListener('input', drawPreview));
  drawPreview();

  // Cover picker
  let coverId = a.coverMediaId || null;
  const coverSel = h('select', { name: 'coverMediaId', id: 'art_cover' });
  const coverPrev = h('div', { class: 'cover-preview' });
  const drawCoverOptions = () => {
    mount(coverSel, h('option', { value: '' }, 'Tanpa sampul'), images.map(m => h('option', { value: m.id }, `${m.originalName} (${fmtBytes(m.sizeBytes)})`)));
    coverSel.value = coverId || '';
    const m = images.find(x => x.id === coverId);
    mount(coverPrev, m ? safeImg(m.url, { alt: 'Sampul' }) : (coverId && a.coverUrl ? safeImg(a.coverUrl, { alt: 'Sampul' }) : h('span', { class: 'muted small-text' }, 'Belum ada sampul')));
  };
  coverSel.addEventListener('change', () => { coverId = coverSel.value || null; drawCoverOptions(); });
  const fileInput = h('input', { type: 'file', accept: IMAGE_TYPES.join(','), class: 'visually-hidden', id: 'art_upload' });
  const uploadBtn = h('label', { class: 'btn small secondary', for: 'art_upload' }, 'Unggah gambar baru');
  fileInput.addEventListener('change', async () => {
    const file = fileInput.files[0];
    fileInput.value = '';
    if (!file) return;
    try {
      uploadBtn.textContent = 'Mengunggah…';
      const m = await uploadImage(file);
      images = [m, ...images];
      coverId = m.id;
      drawCoverOptions();
      toast('Gambar diunggah dan dipilih sebagai sampul.');
    } catch (ex) { toast(ex.message, 'error'); } finally { uploadBtn.textContent = 'Unggah gambar baru'; }
  });
  drawCoverOptions();

  const submit = h('button', { class: 'btn', type: 'submit' }, id ? 'Simpan perubahan' : 'Simpan artikel');
  const delBtn = id ? h('button', { class: 'btn danger', type: 'button' }, 'Hapus') : null;
  delBtn?.addEventListener('click', async () => {
    if (!await confirmDialog('Hapus artikel?', `"${a.title}" akan dihapus permanen dan tidak bisa dikembalikan.`, { confirmText: 'Hapus', danger: true })) return;
    try { await busy(delBtn, () => api.del(`/api/staff/articles/${id}`), '…'); toast('Artikel dihapus.'); go('/pengurus/artikel'); } catch (ex) { toast(ex.message, 'error'); }
  });

  const form = h('form', { class: 'form', novalidate: true },
    err.el,
    h('div', { class: 'form-grid' },
      field('Jenis', kind),
      field('Urutan', sortOrder, 'Untuk Panduan/Fitur: urutan bab (kecil dulu).')),
    field('Judul', title),
    field('Slug (alamat)', slug, 'Huruf kecil, angka, dan tanda minus. Kosongkan untuk dibuat otomatis.'),
    field('Ringkasan', summary, 'Tampil di daftar dan di bawah judul.'),
    h('div', { class: 'field' }, h('label', { for: 'art_cover' }, 'Sampul'),
      h('div', { class: 'cover-pick' }, coverPrev, h('div', { class: 'cover-pick-controls' }, coverSel, h('div', null, uploadBtn, fileInput),
        h('span', { class: 'hint' }, 'PNG, JPG, atau WebP, maksimal 2 MB.'))),
      h('span', { class: 'error', 'data-error-for': 'coverMediaId' })),
    h('label', { class: 'check' }, published, 'Terbitkan (terlihat oleh semua orang)'),
    h('div', { class: 'editor-split' },
      h('div', { class: 'field' }, h('label', { for: 'art_body' }, 'Isi (Markdown)'), text, markdownHint(), h('span', { class: 'error', 'data-error-for': 'body' })),
      h('div', { class: 'field' }, h('span', { class: 'label' }, 'Pratinjau'), preview)),
    h('div', { class: 'form-actions' }, submit, delBtn,
      id ? h('a', { class: 'btn ghost', href: `#${KIND_ROUTE[a.kind] || '/kabar'}/${encodeURIComponent(a.slug)}` }, 'Lihat di portal') : null));

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide(); clearFieldErrors(form);
    if (!title.value.trim()) return setFieldError(form, 'title', 'Judul wajib diisi.');
    if (slug.value.trim() && !/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(slug.value.trim())) return setFieldError(form, 'slug', 'Slug hanya huruf kecil, angka dan tanda minus, mis. panen-raya.');
    if (!/^-?\d+$/.test(sortOrder.value.trim() || '0')) return setFieldError(form, 'sortOrder', 'Isi bilangan bulat.');
    const payload = {
      kind: kind.value, slug: slug.value.trim() || null, title: title.value.trim(), summary: summary.value.trim(), body: text.value,
      coverMediaId: coverId, sortOrder: parseInt(sortOrder.value || '0', 10), published: published.checked,
    };
    try {
      const saved = await busy(submit, () => id ? api.put(`/api/staff/articles/${id}`, payload) : api.post('/api/staff/articles', payload), 'Menyimpan…');
      toast(payload.published ? 'Artikel disimpan dan terbit.' : 'Artikel disimpan sebagai draf.');
      if (!id && saved?.id) go('/pengurus/artikel/edit', { id: saved.id });
      else ctx.rerender();
    } catch (ex) { showErrors(form, err, ex); }
  });

  mount(body, h('div', { class: 'card' }, form));
}

// ======================================================================
// Media
// ======================================================================
export async function media(view, ctx) {
  const body = shell(view, ctx, 'Media', 'Gambar untuk sampul artikel dan galeri. PNG, JPG, atau WebP, maksimal 2 MB.');
  let list;
  try { list = await api.get('/api/staff/media'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const fileInput = h('input', { type: 'file', accept: IMAGE_TYPES.join(','), id: 'media_file', multiple: true });
  const uploadBtn = h('button', { class: 'btn', type: 'submit' }, 'Unggah');
  const err = formError();
  const form = h('form', { class: 'card form upload-form', novalidate: true },
    err.el,
    h('div', { class: 'field' }, h('label', { for: 'media_file' }, 'Pilih gambar'), fileInput),
    h('div', { class: 'form-actions' }, uploadBtn));
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hide();
    const files = [...fileInput.files];
    if (!files.length) { err.show('Pilih minimal satu gambar.'); return; }
    const failed = [];
    await busy(uploadBtn, async () => {
      for (const f of files) {
        try { await uploadImage(f); } catch (ex) { failed.push(`${f.name}: ${ex.message}`); }
      }
    }, 'Mengunggah…');
    if (failed.length) err.show('Sebagian gambar gagal diunggah.', failed);
    if (failed.length < files.length) { toast(`${fmtNum(files.length - failed.length)} gambar diunggah.`); if (!failed.length) ctx.rerender(); }
  });

  const del = async (m, btn) => {
    if (!await confirmDialog('Hapus gambar?', `"${m.originalName}" akan dihapus permanen.`, { confirmText: 'Hapus', danger: true })) return;
    try { await busy(btn, () => api.del(`/api/staff/media/${m.id}`), '…'); toast('Gambar dihapus.'); ctx.rerender(); } catch (ex) {
      toast(ex.code === 'media_in_use' ? (ex.message || 'Gambar masih dipakai artikel atau galeri.') : ex.message, 'error');
    }
  };
  const copy = async (m) => {
    try { await navigator.clipboard.writeText(new URL(m.url, location.origin).href); toast('Alamat gambar disalin.'); } catch { toast('Gagal menyalin alamat.', 'error'); }
  };

  mount(body, form,
    list.length ? h('div', { class: 'grid media' }, list.map(m => {
      const d = h('button', { class: 'btn small danger', type: 'button' }, 'Hapus');
      d.addEventListener('click', () => del(m, d));
      return h('figure', { class: 'media-card' },
        h('div', { class: 'thumb' }, safeImg(m.url, { alt: m.originalName }) || h('span', { class: 'muted' }, m.contentType)),
        h('figcaption', null,
          h('strong', { title: m.originalName }, m.originalName),
          h('small', { class: 'muted' }, `${fmtBytes(m.sizeBytes)} · ${fmtDate(m.createdAtUtc)}`),
          h('div', { class: 'form-actions' }, h('button', { class: 'btn small secondary', type: 'button', onclick: () => copy(m) }, 'Salin alamat'), d)));
    })) : empty('Belum ada gambar', 'Unggah gambar untuk dipakai di artikel dan galeri.'));
}

// ======================================================================
// Galeri
// ======================================================================
export async function gallery(view, ctx) {
  const body = shell(view, ctx, 'Galeri', 'Gambar di halaman Kenali Game. Gambar pertama juga menjadi latar panel "Kenali Game" di Beranda.');
  let items, list;
  try { [items, list] = await Promise.all([api.get('/api/gallery', { auth: false }), api.get('/api/staff/media')]); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const images = list.filter(m => IMAGE_TYPES.includes(m.contentType));

  const err = formError();
  const mediaSel = h('select', { name: 'mediaId' }, h('option', { value: '' }, '— pilih gambar —'), images.map(m => h('option', { value: m.id }, m.originalName)));
  const thumb = h('div', { class: 'cover-preview' }, h('span', { class: 'muted small-text' }, 'Pilih gambar'));
  mediaSel.addEventListener('change', () => { const m = images.find(x => x.id === mediaSel.value); mount(thumb, m ? safeImg(m.url) : h('span', { class: 'muted small-text' }, 'Pilih gambar')); });
  const caption = h('input', { type: 'text', name: 'caption', maxlength: 200, placeholder: 'mis. Panen raya di musim gugur' });
  const sortOrder = intInput('sortOrder', (items.reduce((mx, g) => Math.max(mx, g.sortOrder), 0) || 0) + 10);
  const add = h('button', { class: 'btn', type: 'submit' }, 'Tambah ke galeri');
  const form = h('form', { class: 'card form', novalidate: true },
    h('h2', null, 'Tambah gambar'), err.el,
    h('div', { class: 'cover-pick' }, thumb, h('div', { class: 'cover-pick-controls' }, field('Gambar', mediaSel, images.length ? null : 'Unggah gambar dulu di menu Media.'))),
    h('div', { class: 'form-grid' }, field('Keterangan', caption), field('Urutan', sortOrder)),
    h('div', { class: 'form-actions' }, add, h('a', { class: 'btn secondary', href: '#/pengurus/media' }, 'Kelola media')));
  form.addEventListener('submit', async (e) => {
    e.preventDefault(); err.hide(); clearFieldErrors(form);
    if (!mediaSel.value) return setFieldError(form, 'mediaId', 'Pilih gambar.');
    try {
      await busy(add, () => api.post('/api/staff/gallery', { mediaId: mediaSel.value, caption: caption.value.trim(), sortOrder: parseInt(sortOrder.value || '0', 10) }), 'Menyimpan…');
      toast('Gambar ditambahkan ke galeri.'); ctx.rerender();
    } catch (ex) { showErrors(form, err, ex); }
  });

  const row = (g) => {
    const cap = h('input', { type: 'text', value: g.caption || '', maxlength: 200, 'aria-label': 'Keterangan' });
    const so = intInput('sortOrder', g.sortOrder, { 'aria-label': 'Urutan' });
    const save = h('button', { class: 'btn small', type: 'button' }, 'Simpan');
    const del = h('button', { class: 'btn small danger', type: 'button' }, 'Hapus');
    save.addEventListener('click', async () => {
      try {
        await busy(save, () => api.put(`/api/staff/gallery/${g.id}`, { mediaId: g.mediaId, caption: cap.value.trim(), sortOrder: parseInt(so.value || '0', 10) }), '…');
        toast('Galeri diperbarui.'); ctx.rerender();
      } catch (ex) { toast([ex.message, ...Object.values(ex.errors || {}).flat()].join(' '), 'error'); }
    });
    del.addEventListener('click', async () => {
      if (!await confirmDialog('Hapus dari galeri?', 'Gambar dikeluarkan dari galeri (file gambarnya tetap ada di Media).', { confirmText: 'Hapus', danger: true })) return;
      try { await busy(del, () => api.del(`/api/staff/gallery/${g.id}`), '…'); toast('Dihapus dari galeri.'); ctx.rerender(); } catch (ex) { toast(ex.message, 'error'); }
    });
    return h('figure', { class: 'media-card' },
      h('div', { class: 'thumb' }, safeImg(g.url, { alt: g.caption || '' })),
      h('figcaption', { class: 'form' }, cap, h('div', { class: 'form-actions' }, h('label', { class: 'small-text' }, 'Urutan'), so, save, del)));
  };

  mount(body, form, items.length ? h('div', { class: 'grid media' }, items.map(row)) : empty('Galeri masih kosong'));
}

// ======================================================================
// Laporan Forum
// ======================================================================
export async function reports(view, ctx) {
  const closed = ctx.query.get('status') === 'selesai';
  const body = shell(view, ctx, 'Laporan Forum', 'Postingan yang dilaporkan warga.');
  let rows;
  try { rows = await api.get(`/api/staff/forum/reports?open=${closed ? 'false' : 'true'}`); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const resolve = async (r, hidePost, btn) => {
    const resolution = await promptText(hidePost ? 'Sembunyikan postingan' : 'Tidak melanggar',
      'Alasan (tampil di postingan bila disembunyikan, dan dicatat di log)',
      { value: hidePost ? `Melanggar aturan: ${reportReasonLabel(r.reason).toLowerCase()}` : 'Tidak melanggar aturan', confirmText: hidePost ? 'Sembunyikan' : 'Tutup laporan', required: true, danger: hidePost });
    if (resolution == null) return;
    try {
      await busy(btn, () => api.post(`/api/staff/forum/reports/${r.id}/resolve`, { resolution, hidePost }), '…');
      toast(hidePost ? 'Postingan disembunyikan, laporan ditutup.' : 'Laporan ditutup.');
      ctx.rerender();
    } catch (ex) { toast(ex.message, 'error'); }
  };

  const card = (r) => {
    const hideBtn = h('button', { class: 'btn small danger', type: 'button' }, 'Sembunyikan postingan');
    const okBtn = h('button', { class: 'btn small secondary', type: 'button' }, 'Tidak melanggar');
    hideBtn.addEventListener('click', () => resolve(r, true, hideBtn));
    okBtn.addEventListener('click', () => resolve(r, false, okBtn));
    return h('article', { class: 'card report' },
      h('div', { class: 'card-head' },
        h('h3', null, h('a', { href: hashFor(`/forum/utas/${r.threadId}`, { post: r.postId }) }, r.threadTitle)),
        h('span', { class: 'badge red' }, reportReasonLabel(r.reason))),
      h('blockquote', { class: 'excerpt' }, r.postExcerpt || '—'),
      h('p', { class: 'small-text muted' }, 'Penulis: ', authorLink(r.postAuthor), ' · dilaporkan oleh ', authorLink(r.reporter, { badge: false }), ' · ', fmtDateTime(r.createdAtUtc)),
      r.note ? h('p', { class: 'small-text' }, h('strong', null, 'Catatan pelapor: '), r.note) : null,
      closed
        ? h('p', { class: 'small-text' }, h('span', { class: 'badge green' }, 'Selesai'), ` ${fmtDateTime(r.resolvedAtUtc)} · ${r.resolution || ''}`)
        : h('div', { class: 'form-actions' }, hideBtn, okBtn,
          r.postAuthor && r.postAuthor.id !== api.getAccount()?.id ? h('button', { class: 'btn small secondary', type: 'button', onclick: () => muteDialog(r.postAuthor) }, 'Bisukan penulis') : null,
          h('a', { class: 'btn small ghost', href: hashFor(`/forum/utas/${r.threadId}`, { post: r.postId }) }, 'Buka thread')));
  };

  mount(body,
    h('div', { class: 'tabs' },
      h('a', { href: '#/pengurus/laporan', class: closed ? '' : 'active' }, 'Terbuka'),
      h('a', { href: '#/pengurus/laporan?status=selesai', class: closed ? 'active' : '' }, 'Selesai')),
    rows.length ? h('div', { class: 'reports' }, rows.map(card)) : empty(closed ? 'Belum ada laporan yang selesai' : 'Tidak ada laporan terbuka', closed ? null : 'Forum desa sedang damai.'));
}

// ======================================================================
// Laporan Stream & Pesan (statuses, comments and private messages)
// ======================================================================
const SOCIAL_KIND = { status: 'Status', comment: 'Komentar', message: 'Pesan pribadi', groupmessage: 'Pesan grup' };

export async function socialReports(view, ctx) {
  const closed = ctx.query.get('status') === 'selesai';
  const body = shell(view, ctx, 'Laporan Stream & Pesan', 'Status, komentar, dan pesan pribadi yang dilaporkan warga. Pesan pribadi hanya terlihat di sini bila dilaporkan penerimanya.');
  let rows;
  try { rows = await api.get(`/api/staff/social/reports?open=${closed ? 'false' : 'true'}`); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }

  const resolve = async (r, hide, btn) => {
    const resolution = await promptText(hide ? 'Sembunyikan' : 'Tidak melanggar', 'Alasan (dicatat di log moderasi)',
      { value: hide ? `Melanggar aturan: ${reportReasonLabel(r.reason).toLowerCase()}` : 'Tidak melanggar aturan', confirmText: hide ? 'Sembunyikan' : 'Tutup laporan', required: true, danger: hide });
    if (resolution == null) return;
    try {
      await busy(btn, () => api.post(`/api/staff/social/reports/${r.id}/resolve`, { hide, resolution }), '…');
      toast(hide ? 'Disembunyikan, laporan ditutup.' : 'Laporan ditutup.');
      ctx.rerender();
    } catch (ex) { toast(ex.message, 'error'); }
  };

  const card = (r) => {
    const hideBtn = h('button', { class: 'btn small danger', type: 'button' }, 'Sembunyikan');
    const okBtn = h('button', { class: 'btn small secondary', type: 'button' }, 'Tidak melanggar');
    hideBtn.addEventListener('click', () => resolve(r, true, hideBtn));
    okBtn.addEventListener('click', () => resolve(r, false, okBtn));
    return h('article', { class: 'card report' },
      h('div', { class: 'card-head' },
        h('h3', null, SOCIAL_KIND[r.targetType] || r.targetType, r.contentHidden ? ' (sudah disembunyikan)' : ''),
        h('span', { class: 'badge red' }, reportReasonLabel(r.reason))),
      h('blockquote', { class: 'excerpt' }, r.excerpt || '—'),
      h('p', { class: 'small-text muted' }, 'Penulis: ', authorLink(r.targetAuthor), ' · dilaporkan oleh ', authorLink(r.reporter, { badge: false }), ' · ', fmtDateTime(r.createdAtUtc)),
      r.note ? h('p', { class: 'small-text' }, h('strong', null, 'Catatan pelapor: '), r.note) : null,
      closed
        ? h('p', { class: 'small-text' }, h('span', { class: 'badge green' }, 'Selesai'), ` ${fmtDateTime(r.resolvedAtUtc)} · ${r.resolution || ''}`)
        : h('div', { class: 'form-actions' }, hideBtn, okBtn,
          r.targetAuthor && r.targetAuthor.id !== api.getAccount()?.id ? h('button', { class: 'btn small secondary', type: 'button', onclick: () => muteDialog(r.targetAuthor) }, 'Bisukan penulis') : null,
          h('a', { class: 'btn small ghost', href: `/#/warga/${encodeURIComponent(r.targetAuthor.username)}`, target: '_blank', rel: 'noopener' }, 'Profil penulis')));
  };

  mount(body,
    h('div', { class: 'tabs' },
      h('a', { href: '#/pengurus/laporan-stream', class: closed ? '' : 'active' }, 'Terbuka'),
      h('a', { href: '#/pengurus/laporan-stream?status=selesai', class: closed ? 'active' : '' }, 'Selesai')),
    rows.length ? h('div', { class: 'reports' }, rows.map(card)) : empty(closed ? 'Belum ada laporan yang selesai' : 'Tidak ada laporan terbuka', closed ? null : 'Stream desa sedang damai.'));
}

// ======================================================================
// Log Moderasi
// ======================================================================
const ACTIONS = {
  thread_moderate: 'Moderasi thread', post_hide: 'Sembunyikan postingan', post_unhide: 'Tampilkan postingan',
  post_edit: 'Sunting postingan', post_delete: 'Hapus postingan', mute: 'Bisukan', unmute: 'Cabut bisukan',
  report_resolve: 'Selesaikan laporan', role_change: 'Ubah peran', ban: 'Blokir akun', unban: 'Buka blokir',
  status_delete: 'Hapus status', comment_delete: 'Hapus komentar', social_report_resolve: 'Selesaikan laporan stream', social_hide: 'Sembunyikan (stream/pesan)', social_unhide: 'Tampilkan (stream/pesan)',
  article_create: 'Artikel baru', article_update: 'Sunting artikel', article_delete: 'Hapus artikel',
  media_delete: 'Hapus media', gallery_add: 'Tambah galeri', gallery_update: 'Sunting galeri', gallery_delete: 'Hapus dari galeri',
  category_create: 'Kategori baru', category_update: 'Sunting kategori', category_delete: 'Hapus kategori',
  release_create: 'Rilis baru', release_update: 'Sunting rilis', release_delete: 'Hapus rilis',
  portal_settings: 'Pengaturan portal', economy_settings: 'Pengaturan ekonomi', catalog_price: 'Harga katalog', catalog_import: 'Impor katalog',
  gold_adjust: 'Penyesuaian Gold', treasury_spend: 'Belanja Kas Desa', flag_resolve: 'Selesaikan tanda',
};
const TARGETS = { thread: 'Thread', post: 'Postingan', account: 'Akun', article: 'Artikel', media: 'Media', gallery: 'Galeri', category: 'Kategori', release: 'Rilis', settings: 'Pengaturan', item: 'Barang', flag: 'Tanda', treasury: 'Kas Desa', catalog: 'Katalog' };
export async function modLog(view, ctx) {
  const body = shell(view, ctx, 'Log Moderasi', '100 tindakan pengurus terakhir.', h('button', { class: 'btn secondary small', onclick: ctx.rerender }, 'Muat ulang'));
  let rows;
  try { rows = await api.get('/api/staff/moderation-log?limit=100'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  mount(body, rows.length ? table([
    { label: 'Waktu', render: r => h('span', { class: 'nowrap small-text' }, fmtDateTime(r.createdAtUtc)) },
    { label: 'Pengurus', render: r => authorLink(r.actor, { badge: false }) },
    { label: 'Tindakan', render: r => h('span', { class: 'badge' }, ACTIONS[r.action] || r.action) },
    { label: 'Sasaran', render: r => r.targetType === 'thread' && r.targetId ? h('a', { href: `#/forum/utas/${r.targetId}` }, 'Thread')
      : h('span', { class: 'small-text muted', title: r.targetId || '' }, `${TARGETS[r.targetType] || r.targetType || ''} ${r.targetId ? String(r.targetId).slice(0, 8) : ''}`) },
    { label: 'Catatan', render: r => h('span', { class: 'small-text' }, r.note || '—') },
  ], rows) : empty('Belum ada tindakan moderasi'));
}

// ======================================================================
// Admin: Kategori Forum
// ======================================================================
export async function forumCategories(view, ctx) {
  const newBtn = h('button', { class: 'btn', type: 'button' }, 'Kategori baru');
  const body = shell(view, ctx, 'Kategori Forum', 'Susunan kategori di halaman Forum.', newBtn);
  let cats;
  try { cats = await getCategories(); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  newBtn.addEventListener('click', () => categoryDialog(null, cats, ctx));

  const del = async (c, btn) => {
    if (!await confirmDialog(`Hapus kategori ${c.name}?`, 'Kategori hanya bisa dihapus jika sudah kosong (tidak ada thread).', { confirmText: 'Hapus', danger: true })) return;
    try { await busy(btn, () => api.del(`/api/admin/forum/categories/${c.id}`), '…'); toast('Kategori dihapus.'); ctx.rerender(); } catch (ex) {
      toast(ex.code === 'category_not_empty' ? (ex.message || 'Kategori masih berisi thread. Pindahkan dulu thread-nya.') : ex.message, 'error');
    }
  };
  mount(body, cats.length ? table([
    { label: 'Urutan', cls: 'num', render: c => fmtNum(c.sortOrder) },
    { label: 'Kategori', render: c => h('span', null, h('a', { href: `#/forum/${encodeURIComponent(c.slug)}` }, h('strong', null, c.name)), h('br'), h('small', { class: 'muted' }, c.slug)) },
    { label: 'Keterangan', render: c => h('span', { class: 'small-text' }, c.description || '—') },
    { label: 'Sifat', render: c => h('span', null, c.staffOnlyThreads ? h('span', { class: 'badge gold' }, 'Thread khusus pengurus') : null, ' ', c.isBugReports ? h('span', { class: 'badge blue' }, 'Laporan bug') : null) },
    { label: 'Thread', cls: 'num', render: c => fmtNum(c.threadCount) },
    { label: '', cls: 'actions', render: c => {
      const d = h('button', { class: 'btn small danger', type: 'button' }, 'Hapus');
      d.addEventListener('click', () => del(c, d));
      return h('span', null, h('button', { class: 'btn small', type: 'button', onclick: () => categoryDialog(c, cats, ctx) }, 'Sunting'), d);
    } },
  ], cats) : empty('Belum ada kategori'));
}

function categoryDialog(c, cats, ctx) {
  const err = formError();
  const name = h('input', { type: 'text', name: 'name', value: c?.name || '', maxlength: 60, autofocus: true });
  const slug = h('input', { type: 'text', name: 'slug', value: c?.slug || '', maxlength: 60, placeholder: 'mis. tips-bertani' });
  const desc = h('textarea', { name: 'description', maxlength: 300, rows: 2 });
  desc.value = c?.description || '';
  const sortOrder = intInput('sortOrder', c?.sortOrder ?? ((cats.reduce((m, x) => Math.max(m, x.sortOrder), 0) || 0) + 10));
  const staffOnly = h('input', { type: 'checkbox', name: 'staffOnlyThreads', checked: !!c?.staffOnlyThreads });
  const bugs = h('input', { type: 'checkbox', name: 'isBugReports', checked: !!c?.isBugReports });
  let slugTouched = !!c;
  slug.addEventListener('input', () => { slugTouched = true; });
  name.addEventListener('input', () => { if (!slugTouched) slug.value = slugify(name.value); });
  const form = h('form', { class: 'form', novalidate: true }, err.el,
    field('Nama', name), field('Slug', slug, 'Huruf kecil, angka, dan tanda minus.'), field('Keterangan', desc), field('Urutan', sortOrder),
    h('label', { class: 'check' }, staffOnly, 'Hanya pengurus yang bisa membuat thread (pengumuman)'),
    h('label', { class: 'check' }, bugs, 'Kategori laporan bug (thread punya status bug)'));
  return openDialog(c ? `Sunting kategori ${c.name}` : 'Kategori baru', (close) => {
    const save = h('button', { class: 'btn', type: 'button' }, 'Simpan');
    const run = async () => {
      err.hide(); clearFieldErrors(form);
      if (!name.value.trim()) return setFieldError(form, 'name', 'Nama wajib diisi.');
      if (!/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(slug.value.trim())) return setFieldError(form, 'slug', 'Slug hanya huruf kecil, angka, dan tanda minus.');
      const payload = { slug: slug.value.trim(), name: name.value.trim(), description: desc.value.trim(), sortOrder: parseInt(sortOrder.value || '0', 10), staffOnlyThreads: staffOnly.checked, isBugReports: bugs.checked };
      try {
        await busy(save, () => c ? api.put(`/api/admin/forum/categories/${c.id}`, payload) : api.post('/api/admin/forum/categories', payload), 'Menyimpan…');
        close(true);
      } catch (ex) { showErrors(form, err, ex); }
    };
    save.addEventListener('click', run);
    form.addEventListener('submit', (e) => { e.preventDefault(); run(); });
    return { body: form, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), save] };
  }).then(ok => { if (ok) { toast('Kategori disimpan.'); ctx.rerender(); } });
}

function slugify(s) {
  return s.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 60);
}

// ======================================================================
// Admin: Rilis Game
// ======================================================================
export async function releases(view, ctx) {
  const newBtn = h('button', { class: 'btn', type: 'button' }, 'Rilis baru');
  const body = shell(view, ctx, 'Rilis Game', 'Versi game yang bisa diunduh di halaman Download.', newBtn);
  let rows;
  try { rows = await api.get('/api/admin/releases'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  newBtn.addEventListener('click', () => releaseDialog(null, ctx));
  const del = async (r, btn) => {
    if (!await confirmDialog(`Hapus rilis ${r.version}?`, 'Rilis ini tidak lagi tampil di halaman Download. Tindakan ini tidak bisa dibatalkan.', { confirmText: 'Hapus', danger: true })) return;
    try { await busy(btn, () => withReauth(headers => api.del(`/api/admin/releases/${r.id}`, { headers })), '…'); toast('Rilis dihapus.'); ctx.rerender(); } catch (ex) { toast(ex.message, 'error'); }
  };
  mount(body,
    note('info', h('p', null, 'Rilis terbit terbaru tampil sebagai unduhan utama. Untuk memaksa pemain memperbarui game, atur ', h('a', { href: '#/admin/portal' }, 'versi minimum game'), '.')),
    rows.length ? table([
      { label: 'Versi', render: r => h('strong', null, r.version) },
      { label: 'Platform', render: r => r.platform === 'windows' ? 'Windows' : r.platform },
      { label: 'Status', render: r => r.published ? h('span', { class: 'badge green' }, 'Terbit') : h('span', { class: 'badge gray' }, 'Draf') },
      { label: 'Ukuran', cls: 'num', render: r => fmtBytes(r.sizeBytes) },
      { label: 'Dibuat', render: r => h('span', { class: 'small-text nowrap' }, fmtDateTime(r.createdAtUtc)) },
      { label: 'Tautan', render: r => /^https:\/\//i.test(r.downloadUrl || '') ? h('a', { href: r.downloadUrl, target: '_blank', rel: 'noopener noreferrer', class: 'small-text' }, 'Buka') : '—' },
      { label: '', cls: 'actions', render: r => {
        const d = h('button', { class: 'btn small danger', type: 'button' }, 'Hapus');
        d.addEventListener('click', () => del(r, d));
        return h('span', null, h('button', { class: 'btn small', type: 'button', onclick: () => releaseDialog(r, ctx) }, 'Sunting'), d);
      } },
    ], rows) : empty('Belum ada rilis', 'Tambahkan rilis pertama agar pemain bisa mengunduh game.'));
}

function releaseDialog(r, ctx) {
  const err = formError();
  const version = h('input', { type: 'text', name: 'version', value: r?.version || '', maxlength: 30, placeholder: 'mis. 1.2.0', autofocus: true });
  const url = h('input', { type: 'url', name: 'downloadUrl', value: r?.downloadUrl || '', placeholder: 'https://…/NatureParadise-1.2.0.zip' });
  const size = intInput('sizeBytes', r?.sizeBytes ?? '', { min: 0 });
  const sha = h('input', { type: 'text', name: 'sha256', value: r?.sha256 || '', maxlength: 64, class: 'mono', placeholder: '64 karakter heksadesimal (opsional)' });
  const notes = h('textarea', { name: 'notes', rows: 6 });
  notes.value = r?.notes || '';
  const published = h('input', { type: 'checkbox', name: 'published', checked: r ? !!r.published : true });
  const form = h('form', { class: 'form', novalidate: true }, err.el,
    field('Versi', version), field('Tautan unduhan (https)', url), field('Ukuran (byte)', size, 'Dipakai untuk menampilkan ukuran dalam MB.'),
    field('SHA-256', sha), h('div', { class: 'field' }, h('label', { for: 'rel_notes' }, 'Catatan rilis (Markdown)'), Object.assign(notes, { id: 'rel_notes' }), markdownHint(), h('span', { class: 'error', 'data-error-for': 'notes' })),
    h('label', { class: 'check' }, published, 'Terbitkan'));
  const p = openDialog(r ? `Sunting rilis ${r.version}` : 'Rilis baru', (close) => {
    const save = h('button', { class: 'btn', type: 'button' }, 'Simpan');
    const run = async () => {
      err.hide(); clearFieldErrors(form);
      let bad = false;
      if (!version.value.trim()) { setFieldError(form, 'version', 'Versi wajib diisi.'); bad = true; }
      if (!/^https:\/\/\S+$/i.test(url.value.trim())) { setFieldError(form, 'downloadUrl', 'Tautan harus diawali https://'); bad = true; }
      if (!/^\d+$/.test(size.value.trim())) { setFieldError(form, 'sizeBytes', 'Isi ukuran dalam byte.'); bad = true; }
      if (sha.value.trim() && !/^[0-9a-fA-F]{64}$/.test(sha.value.trim())) { setFieldError(form, 'sha256', 'SHA-256 harus 64 karakter heksadesimal.'); bad = true; }
      if (bad) return;
      const payload = { version: version.value.trim(), platform: 'windows', downloadUrl: url.value.trim(), sizeBytes: parseInt(size.value, 10), sha256: sha.value.trim().toLowerCase() || null, notes: notes.value, published: published.checked };
      try {
        await busy(save, () => r ? api.put(`/api/admin/releases/${r.id}`, payload) : api.post('/api/admin/releases', payload), 'Menyimpan…');
        close(true);
      } catch (ex) { showErrors(form, err, ex); }
    };
    save.addEventListener('click', run);
    form.addEventListener('submit', (e) => { e.preventDefault(); run(); });
    return { body: form, actions: [h('button', { class: 'btn secondary', type: 'button', onclick: () => close() }, 'Batal'), save] };
  }).then(ok => { if (ok) { toast('Rilis disimpan.'); ctx.rerender(); } });
  document.querySelector('body > dialog:last-of-type')?.classList.add('wide');
  return p;
}

// ======================================================================
// Admin: Pengaturan Portal
// ======================================================================
export async function portalSettings(view, ctx) {
  const body = shell(view, ctx, 'Pengaturan Portal', 'Versi minimum game dan aturan anti-spam forum.');
  let s;
  try { s = await api.get('/api/admin/portal-settings'); } catch (err) { mount(body, errorNote(err, ctx.rerender)); return; }
  const err = formError();
  const minVersion = h('input', { type: 'text', name: 'minGameVersion', value: s.minGameVersion || '', maxlength: 30, placeholder: 'kosong = tidak ada batas' });
  const age = intInput('forumMinAccountAgeHours', s.forumMinAccountAgeHours, { min: 0 });
  const tcd = intInput('threadCooldownSeconds', s.threadCooldownSeconds, { min: 0 });
  const rcd = intInput('replyCooldownSeconds', s.replyCooldownSeconds, { min: 0 });
  const submit = h('button', { class: 'btn', type: 'submit' }, 'Simpan pengaturan');
  const form = h('form', { class: 'form card', novalidate: true }, err.el,
    h('h2', null, 'Versi game'),
    field('Versi minimum game', minVersion, 'Game dengan versi lebih lama dari ini akan diminta memperbarui dan tidak bisa masuk sampai diperbarui. Kosongkan jika tidak ingin memaksa pembaruan.'),
    h('h2', null, 'Forum'),
    h('div', { class: 'form-grid' },
      field('Umur akun minimal (jam)', age, 'Akun baru harus menunggu selama ini sebelum boleh menulis di forum. 0 = langsung boleh.'),
      field('Jeda antar-thread (detik)', tcd, 'Waktu tunggu sebelum warga boleh membuat thread lagi.'),
      field('Jeda antar-balasan (detik)', rcd, 'Waktu tunggu antar-balasan.')),
    h('div', { class: 'form-actions' }, submit));
  form.addEventListener('submit', async (e) => {
    e.preventDefault(); err.hide(); clearFieldErrors(form);
    let bad = false;
    for (const inp of [age, tcd, rcd]) if (!/^\d+$/.test(inp.value.trim())) { setFieldError(form, inp.name, 'Isi bilangan bulat ≥ 0.'); bad = true; }
    const v = minVersion.value.trim();
    if (v && !/^\d+(\.\d+){0,3}$/.test(v)) { setFieldError(form, 'minGameVersion', 'Format versi seperti 1.2.0.'); bad = true; }
    if (bad) return;
    if (v && v !== (s.minGameVersion || '') && !await confirmDialog('Paksa pembaruan game?', `Pemain dengan versi game di bawah ${v} tidak bisa masuk sampai memperbarui game. Pastikan versi ${v} sudah tersedia di halaman Download.`, { confirmText: 'Ya, simpan' })) return;
    const payload = { ...s, minGameVersion: v, forumMinAccountAgeHours: parseInt(age.value, 10), threadCooldownSeconds: parseInt(tcd.value, 10), replyCooldownSeconds: parseInt(rcd.value, 10) };
    try {
      await busy(submit, () => api.put('/api/admin/portal-settings', payload), 'Menyimpan…');
      toast('Pengaturan portal disimpan.'); ctx.rerender();
    } catch (ex) { showErrors(form, err, ex); }
  });
  mount(body, form);
}
