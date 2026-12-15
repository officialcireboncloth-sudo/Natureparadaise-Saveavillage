// Small, safe Markdown renderer. Builds DOM nodes only (never innerHTML).
// Supports: "## " / "### " headings, paragraphs, "- " bullet lists, "1. " numbered lists,
// **bold**, *italic*, `code`, [text](https://… | http://… | #/…) links and line breaks.
import { h } from './ui.js';

const INLINE = [
  { type: 'code', re: /`([^`\n]+)`/ },
  { type: 'link', re: /\[([^\]\n]+)\]\(([^)\s]+)\)/ },
  { type: 'bold', re: /\*\*(?=\S)([\s\S]*?\S)\*\*/ },
  { type: 'italic', re: /\*(?=\S)([^*\n]*?\S)\*/ },
];

/** Returns the URL if it is safe to link to (http, https or an in-portal "#/" route), else null. */
export function safeUrl(url) {
  const u = String(url || '').trim();
  if (u.startsWith('#/')) return u;
  if (!/^https?:\/\//i.test(u)) return null;
  try {
    const parsed = new URL(u);
    return (parsed.protocol === 'http:' || parsed.protocol === 'https:') ? parsed.href : null;
  } catch { return null; }
}

function inline(text, depth = 0) {
  const out = [];
  let rest = text;
  while (rest) {
    let best = null;
    if (depth < 6) {
      for (const p of INLINE) {
        const m = p.re.exec(rest);
        if (m && (!best || m.index < best.m.index)) best = { p, m };
      }
    }
    if (!best) { out.push(rest); break; }
    const { p, m } = best;
    if (m.index > 0) out.push(rest.slice(0, m.index));
    if (p.type === 'code') out.push(h('code', null, m[1]));
    else if (p.type === 'bold') out.push(h('strong', null, inline(m[1], depth + 1)));
    else if (p.type === 'italic') out.push(h('em', null, inline(m[1], depth + 1)));
    else if (p.type === 'link') {
      const href = safeUrl(m[2]);
      if (!href) out.push(m[0]);
      else if (href.startsWith('#/')) out.push(h('a', { href }, inline(m[1], depth + 1)));
      else out.push(h('a', { href, target: '_blank', rel: 'noopener noreferrer' }, inline(m[1], depth + 1)));
    }
    rest = rest.slice(m.index + m[0].length);
  }
  return out;
}

/** Inline content with single newlines turned into <br>. */
function inlineLines(lines) {
  const out = [];
  lines.forEach((l, i) => { if (i) out.push(h('br')); out.push(...inline(l)); });
  return out;
}

const UL_RE = /^\s*[-*+]\s+(.*)$/;
const OL_RE = /^\s*\d{1,3}[.)]\s+(.*)$/;
const H_RE = /^(#{1,4})\s+(.*)$/;

/** Renders Markdown text into a <div class="md"> element. */
export function renderMarkdown(src, { className = 'md' } = {}) {
  const root = h('div', { class: className });
  const lines = String(src ?? '').replace(/\r\n?/g, '\n').split('\n');
  let i = 0;
  while (i < lines.length) {
    const line = lines[i];
    if (!line.trim()) { i++; continue; }

    const hm = H_RE.exec(line);
    if (hm) {
      // "# " and "## " both become <h2> (the page already has an <h1>); "###"+ becomes <h3>.
      root.appendChild(h(hm[1].length <= 2 ? 'h2' : 'h3', null, inline(hm[2].trim())));
      i++;
      continue;
    }

    if (UL_RE.test(line) || OL_RE.test(line)) {
      const ordered = !UL_RE.test(line);
      const re = ordered ? OL_RE : UL_RE;
      const list = h(ordered ? 'ol' : 'ul');
      while (i < lines.length && re.test(lines[i])) {
        const itemLines = [re.exec(lines[i])[1]];
        i++;
        // Indented continuation lines belong to the current item.
        while (i < lines.length && /^\s{2,}\S/.test(lines[i]) && !UL_RE.test(lines[i]) && !OL_RE.test(lines[i])) {
          itemLines.push(lines[i].trim());
          i++;
        }
        list.appendChild(h('li', null, inlineLines(itemLines)));
      }
      root.appendChild(list);
      continue;
    }

    const para = [];
    while (i < lines.length && lines[i].trim() && !H_RE.test(lines[i]) && !UL_RE.test(lines[i]) && !OL_RE.test(lines[i])) {
      para.push(lines[i].trim());
      i++;
    }
    root.appendChild(h('p', null, inlineLines(para)));
  }
  return root;
}

/** Plain-text excerpt of Markdown (for previews). */
export function markdownExcerpt(src, max = 160) {
  const text = String(src ?? '')
    .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
    .replace(/[*`#>]/g, '')
    .replace(/\s+/g, ' ')
    .trim();
  return text.length > max ? text.slice(0, max - 1).trimEnd() + '…' : text;
}

/** Short formatting hint shown under Markdown text areas. */
export function markdownHint() {
  return h('span', { class: 'md-hint' },
    'Format: ', h('code', null, '**tebal**'), ' ', h('code', null, '*miring*'), ' ', h('code', null, '`kode`'), ' ',
    h('code', null, '[tautan](https://…)'), ' ', h('code', null, '- daftar'), ' ', h('code', null, '## Judul'));
}

/**
 * A textarea with "Tulis" / "Pratinjau" tabs. Returns {el, textarea, reset()}.
 */
export function markdownEditor({ name = 'body', value = '', placeholder = '', rows = 6, maxlength, id } = {}) {
  const textarea = h('textarea', { name, rows, placeholder, maxlength, id: id || `md_${Math.random().toString(36).slice(2)}` });
  textarea.value = value;
  const preview = h('div', { class: 'md-preview', hidden: true });
  const writeBtn = h('button', { type: 'button', class: 'active', 'aria-pressed': 'true' }, 'Tulis');
  const prevBtn = h('button', { type: 'button', 'aria-pressed': 'false' }, 'Pratinjau');
  const show = (previewing) => {
    writeBtn.classList.toggle('active', !previewing);
    prevBtn.classList.toggle('active', previewing);
    writeBtn.setAttribute('aria-pressed', String(!previewing));
    prevBtn.setAttribute('aria-pressed', String(previewing));
    textarea.hidden = previewing;
    preview.hidden = !previewing;
    if (previewing) {
      preview.replaceChildren(textarea.value.trim() ? renderMarkdown(textarea.value) : h('p', { class: 'muted' }, 'Belum ada isi untuk dipratinjau.'));
    } else textarea.focus();
  };
  writeBtn.addEventListener('click', () => show(false));
  prevBtn.addEventListener('click', () => show(true));
  const el = h('div', { class: 'md-editor' },
    h('div', { class: 'md-tabs' }, writeBtn, prevBtn),
    textarea, preview, markdownHint());
  return { el, textarea, reset() { textarea.value = ''; show(false); } };
}
