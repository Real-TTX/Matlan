/* Small helpers of the pages (no inline script: the CSP forbids it).
   - [data-print]        prints the page
   - [data-auto-submit]  a file input that sends its form as soon as a file is chosen
   - [data-web-share]    the share sheet of the device (shown only where the browser has one)
   - [data-select-all]   a read-only field (the address of a link) selects all of its text when it gets the focus, ready to copy */
(function () {
  'use strict';
  document.addEventListener('click', function (e) {
    var print = e.target.closest('[data-print]');
    if (print) { e.preventDefault(); window.print(); return; }
    var share = e.target.closest('[data-web-share]');
    if (share && navigator.share) {
      e.preventDefault();
      navigator.share({ title: share.getAttribute('data-share-title') || document.title, text: share.getAttribute('data-share-text') || '', url: share.getAttribute('data-share-url') || location.href }).catch(function () { /* cancelled */ });
    }
  });
  document.addEventListener('change', function (e) {
    var input = e.target.closest('[data-auto-submit]');
    if (input && input.files && input.files.length && input.form) { input.form.submit(); }
  });
  document.addEventListener('focusin', function (e) {
    var field = e.target.closest && e.target.closest('[data-select-all]');
    if (field && typeof field.select === 'function') { window.setTimeout(function () { field.select(); }, 0); }
  });
  if (navigator.share) {
    document.querySelectorAll('[data-web-share]').forEach(function (b) { b.hidden = false; });
  }
})();
