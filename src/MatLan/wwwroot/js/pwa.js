/* MatLan as an app (PWA): the service worker, the install button and the clean-up when somebody signs out.
   - The service worker (sw.js) keeps the shell of the app, the trainer and the pages opened last for offline use.
   - "Install the app": the browser offers it by an event; the button (data-pwa-install, in the user menu) is shown only when the browser can do it.
   - Signing out clears the copies of pages the service worker kept on this device; so does it the words of the trainer; answers that
     could not be sent yet stay for the same person. Erasing the account clears everything. */
(function () {
  'use strict';

  if ('serviceWorker' in navigator && window.isSecureContext) {
    window.addEventListener('load', function () { navigator.serviceWorker.register('/sw.js').catch(function () { /* the app works without it */ }); });
  }

  var deferred = null;
  window.addEventListener('beforeinstallprompt', function (e) {
    e.preventDefault();
    deferred = e;
    Array.prototype.forEach.call(document.querySelectorAll('[data-pwa-install]'), function (b) { b.hidden = false; });
  });
  window.addEventListener('appinstalled', function () {
    deferred = null;
    Array.prototype.forEach.call(document.querySelectorAll('[data-pwa-install]'), function (b) { b.hidden = true; });
  });
  document.addEventListener('click', function (e) {
    var button = e.target.closest && e.target.closest('[data-pwa-install]');
    if (!button || !deferred) { return; }
    deferred.prompt();
    deferred.userChoice.finally(function () { deferred = null; button.hidden = true; });
  });

  // what this device kept of the account (outbox.js: localStorage "matlan:<user>:package" and "matlan:<user>:outbox"): the pages and the words, and (when the
  // account is gone) also the answers that wait
  function clearDevice(everything) {
    if (window.caches) { caches.delete('ml-pages'); }
    if (navigator.serviceWorker && navigator.serviceWorker.controller) { navigator.serviceWorker.controller.postMessage('ml-clear'); }
    try {
      var keys = [];
      for (var i = 0; i < localStorage.length; i++) {
        var key = localStorage.key(i);
        if (key && /^matlan:\d+:/.test(key) && (everything || !/:outbox$/.test(key))) { keys.push(key); }
      }
      keys.forEach(function (k) { localStorage.removeItem(k); });
    } catch (err) { /* no storage */ }
  }

  document.addEventListener('submit', function (e) {
    var form = e.target;
    if (!form || !form.matches || !form.matches('[data-logout]')) { return; }
    clearDevice(false);
  });

  // the account was erased (the page after it carries data-ml-clear-device)
  if (document.querySelector('[data-ml-clear-device]')) { clearDevice(true); }
})();
