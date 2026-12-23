/* MatLan without a network – small on purpose (a classic script: it also runs on the offline page, which the service worker serves from its cache).
   - A page of the app shows "Offline" in the top bar (#ml-offline, in _Layout and _LayoutPublic) while the device has no network; a click tries again.
   - The offline page (offline.html, shown by the service worker when a page cannot be loaded) shows the language the person used last, tries again
     by itself as soon as the network is back, and by its button.
   - The trainer works offline by itself (outbox.js keeps the words and the answers on this device and sends them when the network is back). */
(function () {
  'use strict';

  var root = document.documentElement;
  var LANG_KEY = 'ml-lang';
  var TEXTS = (function () { try { return JSON.parse(document.getElementById('ml-texts').textContent); } catch (e) { return {}; } })();
  function t(key) { return TEXTS[key] || key; }

  // ---- the badge in the top bar of an app page
  var mark = document.getElementById('ml-offline');
  function badge() {
    if (!mark) { return; }
    var off = navigator.onLine === false;
    mark.hidden = !off;
    if (off) {
      var text = mark.querySelector('[data-offline-text]');
      if (text) { text.textContent = t('Js.Offline.Badge'); }
      mark.title = t('Js.Offline.Now');
    }
  }
  if (mark) {
    mark.addEventListener('click', function () { if (navigator.onLine === false) { badge(); } else { location.reload(); } });
    window.addEventListener('online', badge);
    window.addEventListener('offline', badge);
    badge();
  }

  // ---- the offline page
  var page = document.getElementById('ml-offline-page');
  if (page) {
    // The page cannot ask the server for the language: it takes the one the app had (remembered below), else the browser's.
    var stored = '';
    try { stored = localStorage.getItem(LANG_KEY) || ''; } catch (e) { stored = ''; }
    var lang = stored === 'de' || stored === 'en' ? stored : ((navigator.language || 'en').slice(0, 2).toLowerCase() === 'de' ? 'de' : 'en');
    root.lang = lang;
    // Every text is there in English and German; the other language is hidden (without this script only the English one shows).
    var parts = page.querySelectorAll('[lang]');
    for (var i = 0; i < parts.length; i++) { parts[i].hidden = parts[i].getAttribute('lang') !== lang; }

    var retry = document.getElementById('ml-retry');
    var status = document.getElementById('ml-retry-status');
    var busy = false;
    // Back to the page that could not be loaded (the service worker answered its address with this page), else to the start page.
    var back = function () {
      var here = location.pathname + location.search;
      location.replace(here !== '/offline.html' ? here : (document.referrer.indexOf(location.origin + '/') === 0 ? document.referrer : '/Today'));
    };
    var attempt = function () {
      if (busy) { return; }
      busy = true;
      retry.disabled = true;
      status.hidden = true;
      fetch('/health', { cache: 'no-store' })
        .then(function (r) { if (r.ok) { back(); } else { throw new Error(String(r.status)); } })
        .catch(function () { status.hidden = false; })
        .then(function () { busy = false; retry.disabled = false; });
    };
    retry.addEventListener('click', attempt);
    window.addEventListener('online', attempt);
  }

  // ---- remember the language of the person for the offline page (an app page carries #ml-texts and the language on <html>)
  var current = root.getAttribute('lang');
  if (current && !page && document.getElementById('ml-texts')) {
    try { localStorage.setItem(LANG_KEY, current.slice(0, 2).toLowerCase()); } catch (e) { /* private mode */ }
  }
})();
