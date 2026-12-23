/* What the trainer keeps on this device: the answers until the server has them (every answer has a token of its own, the server takes each one once), and the
   packages of words for learning offline. Everything carries the user, so somebody else on the same device never sends or sees it. */
import { post } from './net.js';

const user = document.documentElement.dataset.user || '0';
const OUTBOX = `matlan:${user}:outbox`;
const PACKAGE = `matlan:${user}:package`;

function read(key, fallback) { try { return JSON.parse(localStorage.getItem(key)) || fallback; } catch { return fallback; } }
function write(key, value) { try { localStorage.setItem(key, JSON.stringify(value)); return true; } catch { return false; } }

export const uuid = () => (crypto.randomUUID ? crypto.randomUUID() : '10000000-1000-4000-8000-100000000000'.replace(/[018]/g, c => (+c ^ (crypto.getRandomValues(new Uint8Array(1))[0] & (15 >> (+c / 4)))).toString(16)));

export const waiting = () => read(OUTBOX, []).length;

/** Puts an answer in the box. Another tab may write too: read again right before writing. */
export function put(learner, result) { write(OUTBOX, [...read(OUTBOX, []), { learner, result }]); }

let running = null;

/** Sends what is in the box; answers the day of the last learner sent, or null when nothing could be sent. */
export function flush() {
  running ??= send().finally(() => { running = null; });
  return running;
}

async function send() {
  let day = null;
  for (let round = 0; round < 20; round++) {
    const box = read(OUTBOX, []);
    if (!box.length) { return day; }
    const learner = box[0].learner;
    const batch = box.filter(e => e.learner === learner).slice(0, 200);
    const answer = await post('/live/learn/results', { learner, results: batch.map(e => e.result) });
    // 404: the language was deleted, 400 without an expired page: the server will never take it
    if (!answer.ok && !(answer.status === 404 || (answer.status === 400 && !answer.data?.expired))) { return null; }
    const sent = new Set(batch.map(e => e.result.token));
    write(OUTBOX, read(OUTBOX, []).filter(e => !sent.has(e.result.token)));
    day = answer.data?.day || day;
  }
  return day;
}

export function keepPackage(key, data) { const all = read(PACKAGE, {}); all[key] = { at: Date.now(), data }; write(PACKAGE, all); }

/** The package kept for offline, without the words answered since. */
export function keptPackage(key) {
  const kept = read(PACKAGE, {})[key];
  if (!kept) { return null; }
  const done = new Set(read(OUTBOX, []).map(e => e.result.wordId));
  return { ...kept.data, words: kept.data.words.filter(w => !done.has(w.id)) };
}
