// API client + session handling.
// The refresh token rotates on every use and reusing an old one revokes every session, so:
//  - only one refresh runs at a time in this tab (callers share one promise),
//  - across tabs the refresh is serialized with the Web Locks API (when available) and always uses
//    the latest token from storage, so another tab's rotation is picked up instead of reusing a stale token.

const STORE_KEY = 'np.refreshToken';
const REFRESH_MARGIN_MS = 60_000;

const session = {
  accessToken: null,
  accessExpiresAt: 0,
  refreshToken: null,
  remember: false,
  account: null,
};

let refreshPromise = null;
let refreshTimer = null;
const listeners = new Set();

export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.detail || problem?.title || `Terjadi kesalahan (${status}).`);
    this.status = status;
    this.code = problem?.code || null;
    this.title = problem?.title || null;
    this.errors = problem?.errors || null;
    this.problem = problem || {};
  }
}

export function onSessionChange(fn) { listeners.add(fn); return () => listeners.delete(fn); }
function emit() { for (const fn of listeners) { try { fn(getAccount()); } catch (e) { console.error(e); } } }

export function getAccount() { return session.account; }
export function isLoggedIn() { return !!session.account; }
// 'role' is the role active in this session: staff roles only after a two-step login on the web.
export function isOwner() { return session.account?.role === 'Owner'; }
export function isAdmin() { const r = session.account?.role; return r === 'Admin' || r === 'Owner'; }
/** Staff = Admin or Moderator (forum moderation, articles, media, gallery). */
export function isStaff() { const r = session.account?.role; return r === 'Admin' || r === 'Moderator' || r === 'Owner'; }

function readStoredToken() {
  // A tab that logged in without "Ingat saya" keeps its own token in sessionStorage; prefer it.
  const temp = sessionStorage.getItem(STORE_KEY);
  if (temp) return { token: temp, remember: false };
  const local = localStorage.getItem(STORE_KEY);
  if (local) return { token: local, remember: true };
  return null;
}

function storeToken(token, remember) {
  // Set before removing anything, so other tabs never observe a "logged out" gap.
  if (remember) {
    localStorage.setItem(STORE_KEY, token);
    sessionStorage.removeItem(STORE_KEY);
  } else {
    sessionStorage.setItem(STORE_KEY, token);
  }
}

function forgetToken(remember) {
  sessionStorage.removeItem(STORE_KEY);
  if (remember) localStorage.removeItem(STORE_KEY);
}

function applyAuth(auth, remember) {
  session.accessToken = auth.accessToken;
  session.accessExpiresAt = Date.parse(fixUtc(auth.accessTokenExpiresAtUtc)) || (Date.now() + 14 * 60_000);
  session.refreshToken = auth.refreshToken;
  session.remember = remember;
  session.account = auth.account;
  storeToken(auth.refreshToken, remember);
  scheduleRefresh();
  emit();
}

function clearSession(notify = true) {
  session.accessToken = null;
  session.accessExpiresAt = 0;
  session.refreshToken = null;
  session.account = null;
  forgetToken(session.remember);
  clearTimeout(refreshTimer);
  reauthToken = null;
  if (notify) emit();
}

// Staff sessions end after 30 minutes without activity (the server enforces it too). The background
// refresh below would otherwise keep an unattended staff session alive forever.
export const STAFF_IDLE_MS = 30 * 60_000;
let lastActivity = Date.now();
for (const type of ['pointerdown', 'keydown', 'scroll', 'touchstart']) {
  window.addEventListener(type, () => { lastActivity = Date.now(); }, { passive: true, capture: true });
}
export function staffIdleExpired() { return isStaff() && Date.now() - lastActivity > STAFF_IDLE_MS; }
/** Ends the session locally and on the server (for an idle staff session). */
export async function endIdleSession() {
  const token = session.refreshToken;
  clearSession();
  if (token) { try { await api('POST', '/api/auth/logout', { refreshToken: token }, { auth: false }); } catch { /* gone already */ } }
}

function scheduleRefresh() {
  clearTimeout(refreshTimer);
  if (!session.refreshToken) return;
  const delay = Math.max(5_000, session.accessExpiresAt - Date.now() - REFRESH_MARGIN_MS);
  refreshTimer = setTimeout(() => {
    if (staffIdleExpired()) { endIdleSession(); return; }
    refresh().catch(() => {});
  }, delay);
}

/** Dates from the API may lack a zone designator; they are always UTC. */
export function fixUtc(s) {
  if (!s || typeof s !== 'string') return s;
  return /[zZ]|[+-]\d\d:?\d\d$/.test(s) ? s : s + 'Z';
}

async function withRefreshLock(fn) {
  if (navigator.locks?.request) return navigator.locks.request('np-refresh', fn);
  return fn();
}

/** Refreshes the session. Concurrent callers share one in-flight request. */
export function refresh() {
  if (!refreshPromise) {
    refreshPromise = withRefreshLock(async () => {
      const stored = readStoredToken();
      const token = stored?.token || session.refreshToken;
      const remember = stored ? stored.remember : session.remember;
      if (!token) { clearSession(); throw new ApiError(401, { detail: 'Sesi berakhir. Silakan masuk lagi.', code: 'no_session' }); }
      // Another tab may have rotated the token and already holds a fresh access token pair; we still
      // need our own access token, so we refresh with the newest stored token (never a stale one).
      let res;
      try {
        res = await fetch('/api/auth/refresh', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
          body: JSON.stringify({ refreshToken: token }),
        });
      } catch {
        throw new ApiError(0, { detail: 'Tidak dapat terhubung ke server. Periksa koneksi Anda.', code: 'network' });
      }
      const body = await parseBody(res);
      if (!res.ok) {
        // 401/400 = token invalid/revoked → session over. Other failures (429, 5xx) keep the session.
        if (res.status === 401 || res.status === 400 || res.status === 403) clearSession();
        throw toError(res, body);
      }
      applyAuth(body, remember);
      return body;
    }).finally(() => { refreshPromise = null; });
  }
  return refreshPromise;
}

async function parseBody(res) {
  if (res.status === 204) return null;
  const text = await res.text();
  if (!text) return null;
  try { return JSON.parse(text); } catch { return { detail: text }; }
}

function toError(res, body) {
  const problem = (body && typeof body === 'object') ? { ...body } : {};
  if (!problem.detail) {
    if (res.status === 429) problem.detail = 'Terlalu banyak percobaan. Tunggu sebentar lalu coba lagi.';
    else if (res.status === 401) problem.detail = 'Sesi berakhir. Silakan masuk lagi.';
    else if (res.status === 403) problem.detail = 'Anda tidak punya akses ke fitur ini.';
    else if (res.status === 404) problem.detail = 'Data tidak ditemukan.';
    else if (res.status >= 500) problem.detail = 'Server sedang bermasalah. Coba lagi nanti.';
    else if (problem.code === 'validation_failed' || problem.errors) problem.detail = 'Periksa kembali isian Anda.';
  }
  return new ApiError(res.status, problem);
}

async function ensureFreshToken() {
  if (!session.refreshToken) return;
  if (!session.accessToken || Date.now() > session.accessExpiresAt - REFRESH_MARGIN_MS) {
    try { await refresh(); } catch (e) { if (e.status === 401) return; throw e; }
  }
}

/**
 * Calls the API. `auth`: true = needs login; 'optional' = send the token when logged in.
 */
export async function api(method, path, body, { auth = true, headers: extraHeaders } = {}) {
  if (auth) await ensureFreshToken();
  if (auth === true && !session.accessToken) {
    throw new ApiError(401, { detail: 'Silakan masuk terlebih dahulu.', code: 'not_logged_in' });
  }

  const doFetch = async () => {
    const headers = { Accept: 'application/json', ...(extraHeaders || {}) };
    // FormData (file uploads) is sent as-is so the browser sets the multipart boundary itself.
    const isForm = typeof FormData !== 'undefined' && body instanceof FormData;
    if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json';
    if (auth && session.accessToken) headers.Authorization = `Bearer ${session.accessToken}`;
    try {
      return await fetch(path, { method, headers, body: body === undefined ? undefined : (isForm ? body : JSON.stringify(body)) });
    } catch {
      throw new ApiError(0, { detail: 'Tidak dapat terhubung ke server. Periksa koneksi Anda.', code: 'network' });
    }
  };

  let res = await doFetch();
  if (res.status === 401 && auth && session.refreshToken) {
    try { await refresh(); } catch (e) { throw e.status === 401 ? toError(res, null) : e; }
    res = await doFetch();
  }
  const data = await parseBody(res);
  if (!res.ok) {
    if (res.status === 401 && auth === true) clearSession();
    throw toError(res, data);
  }
  return data;
}

export const get = (path, opts) => api('GET', path, undefined, opts);
export const post = (path, body, opts) => api('POST', path, body ?? {}, opts);
export const put = (path, body, opts) => api('PUT', path, body, opts);
export const del = (path, opts) => api('DELETE', path, undefined, opts);
/** Uploads a FormData body (multipart/form-data). */
export const upload = (path, formData, opts) => api('POST', path, formData, opts);

// ---------- Auth actions ----------

/**
 * Signs in. Staff accounts with two-step verification get {twoFactorRequired, challengeToken} back instead of a
 * session; finish with loginTwoFactor(). Returns {account} on success.
 */
export async function login(loginName, password, remember) {
  const auth = await api('POST', '/api/auth/login', { login: loginName, password, client: 'web' }, { auth: false });
  if (auth?.twoFactorRequired) return { twoFactorRequired: true, challengeToken: auth.challengeToken };
  applyAuth(auth, remember);
  return { account: auth.account };
}

export async function loginTwoFactor(challengeToken, code, remember) {
  const auth = await api('POST', '/api/auth/login/2fa', { challengeToken, code }, { auth: false });
  applyAuth(auth, remember);
  return { account: auth.account };
}

// ---------- Re-confirmation for sensitive admin actions ----------
let reauthToken = null;
let reauthExpiresAt = 0;
/** Exchanges password + two-step code for a short-lived token sent as X-Reauth-Token. */
export async function reauth(password, code) {
  const res = await api('POST', '/api/auth/reauth', { password, code });
  reauthToken = res.reauthToken;
  reauthExpiresAt = (Date.parse(fixUtc(res.expiresAtUtc)) || (Date.now() + 5 * 60_000)) - 15_000;
  return reauthToken;
}
export function currentReauthToken() { return reauthToken && Date.now() < reauthExpiresAt ? reauthToken : null; }
export function forgetReauth() { reauthToken = null; reauthExpiresAt = 0; }

export async function register(username, email, password, remember) {
  const auth = await api('POST', '/api/auth/register', { username, email, password, client: 'web' }, { auth: false });
  applyAuth(auth, remember);
  return auth.account;
}

export async function logout() {
  const token = session.refreshToken;
  clearSession();
  if (token) {
    try { await api('POST', '/api/auth/logout', { refreshToken: token }, { auth: false }); } catch { /* already logged out locally */ }
  }
}

export async function logoutAll() {
  await api('POST', '/api/auth/logout-all', {});
  clearSession();
}

/** Restores the session from a stored refresh token (if any). */
export async function restoreSession() {
  const stored = readStoredToken();
  if (!stored) return null;
  session.refreshToken = stored.token;
  session.remember = stored.remember;
  try {
    await refresh();
    const me = await get('/api/account/me');
    if (me) { session.account = { ...session.account, ...me }; emit(); }
    return session.account;
  } catch (e) {
    if (e.status === 0 || e.status === 429 || e.status >= 500) {
      // Keep the token for a later retry, but nobody is logged in right now.
      session.account = null;
      emit();
    }
    return null;
  }
}

// When another tab logs out (token removed from localStorage), follow it.
window.addEventListener('storage', (ev) => {
  if (ev.key === STORE_KEY && ev.storageArea === localStorage && !ev.newValue && session.remember && session.account) {
    clearSession();
  }
});
