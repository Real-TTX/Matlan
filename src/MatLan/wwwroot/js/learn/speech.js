/* Reading aloud with the voices of the device (nothing is sent by MatLan; which voices there are is up to the browser and the system). */

const synth = window.speechSynthesis || null;
let voices = [];
const waiting = [];

function load() {
  voices = synth ? synth.getVoices() : [];
  if (voices.length) { waiting.splice(0).forEach(f => f()); }
}
if (synth) {
  load();
  if (synth.addEventListener) { synth.addEventListener('voiceschanged', load); }
}

/** Calls back once the voices are known (some browsers load them late), or after a second without any. */
export function whenReady(callback) {
  if (!synth) { return; }
  if (voices.length) { callback(); return; }
  let done = false;
  const once = () => { if (!done) { done = true; callback(); } };
  waiting.push(once);
  setTimeout(once, 1000);
}

function voiceFor(tag) {
  const wanted = tag.toLowerCase();
  const short = wanted.split('-')[0];
  const of = v => v.lang.toLowerCase().replace('_', '-');
  const all = voices.filter(v => of(v) === wanted).concat(voices.filter(v => of(v) !== wanted && of(v).split('-')[0] === short));
  // the better voices of a system carry these words in their name
  return all.find(v => /natural|premium|enhanced|google|neural|siri/i.test(v.name)) || all[0] || null;
}

export const canSpeak = tag => Boolean(synth && tag && voiceFor(tag));

export function speak(text, tag, slow = false) {
  if (!canSpeak(tag)) { return false; }
  synth.cancel();
  // one form is enough for the ear: "der Kollege / die Kollegin" → the first, without brackets
  const say = new SpeechSynthesisUtterance(String(text).split(' / ')[0].replace(/\([^)]*\)/g, ' ').replace(/\*/g, '').trim());
  say.voice = voiceFor(tag);
  say.lang = say.voice.lang;
  say.rate = slow ? 0.6 : 0.95;
  synth.speak(say);
  return true;
}

export const quiet = () => { if (synth) { synth.cancel(); } };
