/* The start page: the wreath of the day, and after a round the page anew – one the browser kept (back button, offline copy) may be older than what was learned. */
import { wreath } from './vine.js';

window.addEventListener('pageshow', e => { if (e.persisted && navigator.onLine !== false) { location.reload(); } });

for (const host of document.querySelectorAll('[data-wreath]')) {
  const [done, goal] = host.dataset.wreath.split('/').map(Number);
  // a leaf for a word, as long as they can be told apart
  const places = Math.max(16, Math.min(28, goal));
  const full = done >= goal ? places : Math.min(places - 1, Math.ceil((places * done) / goal));
  host.prepend(wreath(Array.from({ length: places }, (_, i) => (i < full ? 'right' : 'open'))));
}
