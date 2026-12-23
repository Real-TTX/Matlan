/* MatLan service worker: the app as a PWA – small on purpose.
   - Static files with a version (?v=<hash>, asp-append-version): from the cache first – a new version is a new address, and keeping it drops the copies
     of the other versions of that file (one copy per file, however many releases come).
   - Static files without one (the modules a script imports, icons): from the network first, the cache when there is none. The trainer's modules are part of the shell,
     so learning works offline from the first visit on.
   - Pages come from the network. The start page, the trainer, the topics, the lists and their words are kept: without a network the last copy opens;
     anything else shows the offline page with a button to try again.
   - The words to learn offline are not here but in the storage of the page (outbox.js), as are the answers that wait for the network.
   - Never touched: /api (the platform), /live (the words, the answers, the AI), a list behind a link (/d/…: its owner may switch it off at any time) and every
     request that is not a GET.
   - Signing out and erasing the account clear every kept page (pwa.js sends "ml-clear"). */
const VERSION = 'matlan-v2';
const PAGES = 'ml-pages';
// only files that exist: a missing one would be answered by the sign-in page (and fail the install)
const SHELL = ['/offline.html', '/js/offline.js', '/js/pwa.js', '/js/site.js', '/js/learn/core.js', '/js/learn/net.js', '/js/learn/outbox.js', '/js/learn/page.js',
  '/js/learn/speech.js', '/js/learn/today.js', '/js/learn/trainer.js', '/js/learn/vine.js', '/matui/matui.css', '/matui/matui.js', '/matui/matui.boot.js', '/css/app.css', '/css/learn.css',
  '/favicon.svg', '/img/icon-192.png', '/img/icon-512.png', '/img/logo/matlan-logo.svg', '/img/logo/matlan-logo-dark.svg', '/manifest.webmanifest'];
const MAX_PAGES = 60;

self.addEventListener('install', event => {
  event.waitUntil(caches.open(VERSION).then(cache => cache.addAll(SHELL)).then(() => self.skipWaiting()));
});

// an older version of the shell is gone (the kept pages stay)
self.addEventListener('activate', event => {
  event.waitUntil(caches.keys()
    .then(keys => Promise.all(keys.filter(k => k !== VERSION && k !== PAGES).map(k => caches.delete(k))))
    .then(() => self.clients.claim()));
});

self.addEventListener('message', event => {
  if (event.data === 'ml-clear') { event.waitUntil(caches.delete(PAGES)); }
});

const isStatic = url => /^\/(matui|css|js|img)\//.test(url.pathname) || ['/favicon.svg', '/manifest.webmanifest', '/offline.html'].includes(url.pathname);

// the pages worth keeping for offline
const isKept = url => /^\/(Today|Learn|Topics|Decks|Decks\/\d+|Words|Words\/\d+|Progress)$/i.test(url.pathname) && !url.searchParams.has('handler');

const isNever = url => /^\/(api|live|d)\//.test(url.pathname) || url.pathname === '/health' || url.pathname === '/sw.js';

function trim(cache, max) {
  return cache.keys().then(keys => (keys.length > max ? cache.delete(keys[0]).then(() => trim(cache, max)) : null));
}

// a versioned static file is kept, and the copies of its other versions go (the copy of the shell without ?v stays: the offline page needs it)
function keepVersioned(cache, request, url, response) {
  return cache.put(request, response).then(() => cache.keys()).then(keys => Promise.all(keys.filter(k => {
    const kept = new URL(k.url);
    return kept.pathname === url.pathname && kept.searchParams.has('v') && kept.searchParams.get('v') !== url.searchParams.get('v');
  }).map(k => cache.delete(k)))).catch(() => null);
}

self.addEventListener('fetch', event => {
  const request = event.request;
  if (request.method !== 'GET') { return; }
  const url = new URL(request.url);
  if (url.origin !== self.location.origin || isNever(url)) { return; }

  if (isKept(url)) {
    const key = url.pathname + url.search;
    event.respondWith(fetch(request).then(response => {
      // a redirect (the sign-in page answering for a page) is never kept under the address of the page
      if (response.ok && response.type === 'basic' && !response.redirected) {
        const copy = response.clone();
        event.waitUntil(caches.open(PAGES).then(cache => cache.delete(key).then(() => cache.put(key, copy)).then(() => trim(cache, MAX_PAGES))));
      }
      return response;
    }).catch(() => caches.open(PAGES).then(cache => cache.match(key).then(hit => hit || cache.match(url.pathname)))
      .then(hit => hit || (request.mode === 'navigate' ? caches.match('/offline.html') : Response.error()))));
    return;
  }

  if (request.mode === 'navigate') {
    event.respondWith(fetch(request).catch(() => caches.match('/offline.html')));
    return;
  }

  if (isStatic(url)) {
    if (url.searchParams.has('v')) {
      event.respondWith(caches.open(VERSION).then(cache => cache.match(request).then(hit => hit || fetch(request).then(response => {
        if (response.ok) { const copy = response.clone(); event.waitUntil(keepVersioned(cache, request, url, copy)); }
        return response;
      }).catch(() => cache.match(request, { ignoreSearch: true }).then(other => other || Response.error())))));
      return;
    }
    event.respondWith(fetch(request).then(response => {
      if (response.ok) { const copy = response.clone(); event.waitUntil(caches.open(VERSION).then(cache => cache.put(request, copy))); }
      return response;
    }).catch(() => caches.open(VERSION).then(cache => cache.match(request, { ignoreSearch: true })).then(hit => hit || Response.error())));
  }
});
