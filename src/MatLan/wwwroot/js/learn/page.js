/* On every page of the app: listening to a word, the star and "I know it", the explanation of the AI – and quietly the answers that still wait on this device,
   and the words and pages for learning offline. */
import { el, get, icon, post, problem, t, toast } from './net.js';
import { flush, keepPackage, waiting } from './outbox.js';
import { canSpeak, speak, whenReady } from './speech.js';

whenReady(() => document.querySelectorAll('[data-speak]').forEach(b => { b.hidden = !canSpeak(b.dataset.speakLang); }));

document.addEventListener('click', async e => {
  const speaker = e.target.closest('[data-speak]');
  if (speaker) { speak(speaker.dataset.speak, speaker.dataset.speakLang); return; }

  const mark = e.target.closest('[data-mark]');
  if (mark) {
    const id = mark.closest('[data-word]').dataset.word;
    const on = mark.getAttribute('aria-pressed') !== 'true';
    mark.setAttribute('aria-pressed', String(on));
    const answer = await post(`/live/words/${id}/mark`, { [mark.dataset.mark]: on });
    if (!answer.ok) { mark.setAttribute('aria-pressed', String(!on)); toast(problem(answer)); }
    return;
  }

  const explain = e.target.closest('[data-explain]');
  if (explain) {
    const box = document.querySelector('[data-explain-text]');
    explain.disabled = true;
    box.hidden = false;
    box.replaceChildren(el('p', { class: 'ml-muted' }, t('Js.Wait')));
    const answer = await post(`/live/words/${explain.dataset.explain}/explain`);
    box.replaceChildren(...(answer.ok ? [el('p', {}, answer.data.text), answer.data.hook ? el('p', {}, icon('bulb'), ' ', answer.data.hook) : ''] : [el('p', {}, problem(answer))]));
    explain.disabled = false;
  }
});

// ---- for later, when the page has settled --------------------------------------------------------------------------------------

async function settle() {
  if (navigator.onLine === false) { return; }
  const before = waiting();
  if (before > 0) {
    await flush();
    // the start page was drawn before the answers arrived
    if (waiting() < before && location.pathname === '/Today') { location.reload(); return; }
  }
  if (location.pathname !== '/Today') { return; }
  // the words of today and the page of the trainer, ready for the train without a network
  const answer = await get('/live/learn/package?source=today');
  if (answer.ok) { keepPackage('today', answer.data); }
  if (navigator.serviceWorker?.controller) { fetch('/Learn', { credentials: 'same-origin' }).catch(() => { /* next time */ }); }
}
window.addEventListener('online', settle);
(window.requestIdleCallback || (f => setTimeout(f, 1500)))(settle);
