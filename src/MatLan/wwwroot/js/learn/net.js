/* Requests of the scripts: JSON in and out, the antiforgery token of the page in the header. */

const texts = (() => { try { return JSON.parse(document.getElementById('ml-texts').textContent); } catch { return {}; } })();

/** A text of the catalog (keys that start with "Js."), with its {0}, {1} filled in. */
export function t(key, ...args) { return args.reduce((s, a, i) => s.replaceAll(`{${i}}`, a), texts[key] || key); }

const token = () => document.querySelector('form[data-page-token] input[name="__RequestVerificationToken"]')?.value || '';

/** { ok, status, data }; status 0: no network. Never throws. */
export async function request(url, options = {}) {
  try {
    const response = await fetch(url, { credentials: 'same-origin', ...options, headers: { Accept: 'application/json', ...options.headers } });
    // the sign-in page answering in place of the data: the session is over
    if (response.redirected) { return { ok: false, status: 401, data: null }; }
    const data = (response.headers.get('Content-Type') || '').includes('json') ? await response.json() : null;
    return { ok: response.ok, status: response.status, data };
  } catch {
    return { ok: false, status: 0, data: null };
  }
}

export const get = url => request(url, { cache: 'no-store' });

export function post(url, body) {
  const form = body instanceof FormData;
  return request(url, { method: 'POST', body: form ? body : JSON.stringify(body ?? {}), headers: { RequestVerificationToken: token(), ...(form ? {} : { 'Content-Type': 'application/json' }) } });
}

/** What to show when a request failed. */
export const problem = answer => answer.data?.error || t(answer.status === 0 ? 'Js.Offline.Now' : 'Js.Mark.Failed');

export function toast(message, tone = 'danger') {
  if (window.MatUi?.toast) { window.MatUi.toast(message, { tone }); }
}

/** An element: el('button', { class: 'x', type: 'button', onclick: f }, child, 'text'). Text is never parsed as HTML. */
export function el(name, attributes = {}, ...children) {
  const node = document.createElement(name);
  for (const [key, value] of Object.entries(attributes)) {
    if (value === null || value === undefined || value === false) { continue; }
    if (key.startsWith('on')) { node.addEventListener(key.slice(2), value); } else { node.setAttribute(key, value === true ? '' : value); }
  }
  node.append(...children.flat().filter(c => c !== null && c !== undefined && c !== false));
  return node;
}

/** An icon of the sprite of the page. */
export function icon(name) {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('class', 'mat-icon');
  svg.setAttribute('aria-hidden', 'true');
  const use = document.createElementNS('http://www.w3.org/2000/svg', 'use');
  use.setAttribute('href', `#mat-i-${name}`);
  svg.append(use);
  return svg;
}
