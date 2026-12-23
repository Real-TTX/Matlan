/* The start page after a round: a page the browser kept (back button, offline copy) may be older than what was learned, so it is loaded again when it comes back. */
window.addEventListener('pageshow', e => { if (e.persisted && navigator.onLine !== false) { location.reload(); } });
