/* The trainer: takes a package of words, cuts rounds of about twelve out of it and asks them one after the other. Every finished word goes into the outbox at once
   (outbox.js), so nothing is lost when the page is closed or the network is gone. The rules are in core.js.
   The window has two parts: the field with the question, and the answers. The twig in the field (vine.js) gets a leaf for every step. */
import { again, compare, distractors, gap, mix, plain, plan, same, shuffle, tiles } from './core.js';
import { el, get, icon, problem, t, toast, post } from './net.js';
import { flush, keepPackage, keptPackage, put, uuid, waiting } from './outbox.js';
import { canSpeak, quiet, speak, whenReady } from './speech.js';
import { vine, wreath } from './vine.js';

const root = document.getElementById('ml-learn');
const field = root.querySelector('[data-learn-question]');
const work = root.querySelector('[data-learn-work]');
const foot = root.querySelector('[data-learn-foot]');
const bar = root.querySelector('[role="progressbar"]');
const twig = vine(bar);
const say = root.querySelector('[data-learn-say]');
const soundButton = root.querySelector('[data-learn-sound]');
const { home, deck } = root.dataset;
let source = root.dataset.source;

const key = () => (deck ? `deck-${deck}` : source);
const SOUND = 'matlan:sound';

let pack = null; // the package
let round = null; // { words, steps, position, results, leaves }
let voice = false; // is there a voice for the language?
let sound = true;
let keys = null; // what the keyboard does right now
let startedAt = 0;

const can = () => ({ listen: voice && sound, choose: pack.pool.length >= 4 });
const talk = (text, slow) => { if (sound) { aloud(text, slow); } };

function aloud(text, slow) {
  if (!speak(text, pack.language.voice, slow)) { return; }
  const big = field.querySelector('.ml-speak-big');
  if (big) { big.classList.remove('is-playing'); void big.offsetWidth; big.classList.add('is-playing'); }
}

// ---- the frame ---------------------------------------------------------------------------------------------------------------

/** The question into the field, the answers beside (on a phone below) it. Without answers the field takes the whole window. */
function show(kind, question, answers = []) {
  const list = answers.filter(Boolean);
  field.replaceChildren(el('div', { class: `ml-ex ml-ex--${kind}` }, question));
  work.replaceChildren(...list);
  root.classList.toggle('is-solo', list.length === 0);
  root.classList.remove('is-done');
  root.scrollTop = 0;
}

function footer(...row) {
  const nodes = row.filter(Boolean);
  foot.hidden = nodes.length === 0;
  foot.className = 'ml-learn__foot';
  foot.replaceChildren(...nodes);
}

function progress() {
  bar.setAttribute('aria-valuenow', round ? Math.round((100 * round.position) / round.steps.length) : 0);
  twig.update(round ? round.leaves : [], round ? round.steps.length : 1);
}

const button = (label, onclick, kind = 'primary', name = null) => el('button', { type: 'button', class: `mat-btn mat-btn--${kind} mat-btn--lg`, onclick }, name && icon(name), el('span', {}, label));
const speaker = (text, big = false) => (voice ? el('button', { type: 'button', class: big ? 'ml-speak ml-speak-big' : 'ml-speak', 'aria-label': t('Js.Learn.Listen'), onclick: () => aloud(text) }, icon('speaker')) : null);
// the word the question is about: the longer, the smaller
const headword = (make, text, ...more) => el('div', { class: 'ml-word-big' }, make('strong', { class: text.length > 26 ? 'is-long' : text.length > 13 ? 'is-mid' : null }, text), ...more);
const ask = text => el('p', { class: 'ml-ask' }, text);
const foreign = (name, attributes, ...children) => el(name, { lang: pack.language.code, ...attributes }, ...children);
const own = (name, attributes, ...children) => el(name, { lang: pack.native.nativeLanguage, ...attributes }, ...children);

function sentence(word, filled = true) {
  const cut = gap(word.example);
  if (!word.example) { return null; }
  if (!cut) { return foreign('p', { class: 'ml-sentence' }, plain(word.example)); }
  return foreign('p', { class: 'ml-sentence' }, cut.before, filled ? el('mark', {}, cut.word) : el('span', { class: 'ml-gap', role: 'img', 'aria-label': t('Js.Learn.Gap') }), cut.after);
}

// ---- the exercises -----------------------------------------------------------------------------------------------------------
// each draws itself and calls done({ right, almost, self }) once

function intro(word, next) {
  show('intro', [ask(t('Js.Learn.New')), headword(foreign, word.term, speaker(word.term))], [
    own('p', { class: 'ml-meaning' }, word.meaning),
    word.example && el('div', { class: 'ml-example' }, sentence(word), own('p', { class: 'ml-muted' }, word.exampleMeaning)),
    word.note && el('p', { class: 'ml-note' }, icon('bulb'), el('span', {}, word.note))]);
  const go = button(t('Js.Learn.Go'), next);
  footer(button(t('Js.Learn.Know'), () => { known(word); next(); }, 'ghost'), go);
  keys = { Enter: next };
  go.focus({ preventScroll: true });
  talk(word.term);
}

// "I know it already": never asked again; it leaves the round
function known(word) {
  round.steps = round.steps.filter((s, i) => i <= round.position || s.word.id !== word.id);
  round.words = round.words.filter(w => w.id !== word.id);
  pack.words = pack.words.filter(w => w.id !== word.id);
  post(`/live/words/${word.id}/mark`, { known: true }).then(a => { if (!a.ok) { toast(problem(a)); } });
}

/** Four answers to choose from. side: what the buttons show, 'term' or 'meaning'. */
function choice(word, side, kind, question, done) {
  const right = word[side];
  const options = shuffle([right, ...distractors(word, pack.pool, side)]);
  const list = el('div', { class: 'ml-options', role: 'group' });
  let over = false;
  const pick = i => {
    if (over || !options[i]) { return; }
    over = true;
    const ok = options[i] === right;
    [...list.children].forEach((b, k) => { b.disabled = true; if (options[k] === right) { b.classList.add('is-right'); b.append(icon('check')); } else if (k === i) { b.classList.add('is-wrong'); b.append(icon('x')); } });
    done({ right: ok });
  };
  const make = side === 'term' ? foreign : own;
  options.forEach((o, i) => list.append(make('button', { type: 'button', class: 'ml-option', onclick: () => pick(i) }, el('kbd', { 'aria-hidden': 'true' }, String(i + 1)), el('span', {}, o))));
  show(kind, question, [list]);
  footer(button(t('Js.Learn.Skip'), () => { if (!over) { over = true; [...list.children].forEach((b, k) => { b.disabled = true; if (options[k] === right) { b.classList.add('is-right'); } }); done({ right: false }); } }, 'ghost'));
  keys = Object.fromEntries(options.map((_, i) => [String(i + 1), () => pick(i)]));
}

function choose(word, done) {
  choice(word, 'meaning', 'choose', [ask(t('Js.Learn.Ask.Choose')), headword(foreign, word.term, speaker(word.term)), sentence(word)], done);
  talk(word.term);
}

function back(word, done) {
  choice(word, 'term', 'back', [ask(t('Js.Learn.Ask.Back')), headword(own, word.meaning)], done);
}

function cloze(word, done) {
  choice(word, 'term', 'cloze', [ask(t('Js.Learn.Ask.Cloze')), el('div', { class: 'ml-example ml-example--big' }, sentence(word, false), own('p', { class: 'ml-muted' }, word.exampleMeaning))], done);
}

function listen(word, done) {
  choice(word, 'meaning', 'listen', [ask(t('Js.Learn.Ask.Listen')), el('div', { class: 'ml-listen' }, speaker(word.term, true),
    el('button', { type: 'button', class: 'ml-speak', 'aria-label': t('Js.Learn.Slow'), title: t('Js.Learn.Slow'), onclick: () => aloud(word.term, true) }, icon('turtle')))], done);
  talk(word.term);
}

/** What was typed against the answer; another word of the list with the same meaning is right as well. */
function judge(given, answer, word) {
  const verdict = compare(given, answer, pack.language.code);
  const others = word && verdict !== 'right' ? pack.pool.filter(p => p.id !== word.id && same(p.meaning, word.meaning)) : [];
  return others.some(p => compare(given, p.term, pack.language.code) === 'right') ? 'right' : verdict;
}

/** Writing: the word itself, or the missing word of its sentence. */
function type(word, done, answer = word.term, question = [ask(t('Js.Learn.Ask.Type', pack.language.name)), headword(own, word.meaning)]) {
  const input = foreign('input', { class: 'mat-input ml-type', type: 'text', autocomplete: 'off', autocapitalize: 'off', autocorrect: 'off', spellcheck: 'false', enterkeyhint: 'done', 'aria-label': t('Js.Learn.Answer'), maxlength: 200 });
  let over = false;
  const finish = given => {
    if (over) { return; }
    over = true;
    input.readOnly = true;
    letters?.remove();
    const verdict = given === null ? 'wrong' : judge(given, answer, answer === word.term ? word : null);
    input.classList.add(verdict === 'right' ? 'is-right' : verdict === 'almost' ? 'is-almost' : 'is-wrong');
    done({ right: verdict !== 'wrong', almost: verdict === 'almost', answer, typed: Boolean(given) });
  };
  const put1 = letter => { const at = input.selectionStart ?? input.value.length; input.setRangeText(letter, at, input.selectionEnd ?? at, 'end'); input.focus(); update(); };
  const letters = pack.language.letters ? el('div', { class: 'ml-letters' }, [...pack.language.letters].filter(c => c.trim()).map(c => el('button', { type: 'button', tabindex: '-1', onclick: () => put1(c) }, c))) : null;
  const check = button(t('Js.Learn.Check'), () => finish(input.value));
  const update = () => { check.disabled = !input.value.trim(); };
  input.addEventListener('input', update);
  show('type', question, [el('form', { class: 'ml-write', onsubmit: e => { e.preventDefault(); if (input.value.trim()) { finish(input.value); } } }, input, letters)]);
  footer(button(t('Js.Learn.Skip'), () => finish(null), 'ghost'), check);
  update();
  keys = {};
  input.focus({ preventScroll: true });
}

function gapped(word, done) {
  const cut = gap(word.example);
  type(word, done, cut.word, [ask(t('Js.Learn.Ask.Cloze')), el('div', { class: 'ml-example ml-example--big' }, sentence(word, false), own('p', { class: 'ml-muted' }, `${word.exampleMeaning} (${word.meaning})`))]);
}

function order(word, done) {
  const right = tiles(word.example);
  const laid = [];
  const line = foreign('div', { class: 'ml-line' });
  const bank = foreign('div', { class: 'ml-bank' });
  let over = false;
  const check = button(t('Js.Learn.Check'), () => finish());
  const finish = () => {
    if (over) { return; }
    over = true;
    const given = laid.map(b => b.textContent).join(' ');
    const ok = given === right.join(' ');
    [...line.children, ...bank.children].forEach(b => { b.disabled = true; });
    line.classList.add(ok ? 'is-right' : 'is-wrong');
    done({ right: ok, answer: right.join(' '), spoken: right.join(' ') });
  };
  const draw = () => { check.disabled = bank.children.length > 0; };
  mix(right).forEach(w => {
    const b = el('button', { type: 'button', class: 'ml-tile' }, w);
    b.addEventListener('click', () => {
      const i = laid.indexOf(b);
      if (i >= 0) { laid.splice(i, 1); bank.append(b); } else { laid.push(b); line.append(b); }
      b.focus({ preventScroll: true });
      draw();
    });
    bank.append(b);
  });
  show('order', [ask(t('Js.Learn.Ask.Order')), own('p', { class: 'ml-meaning' }, word.exampleMeaning || word.meaning)], [line, bank]);
  footer(button(t('Js.Learn.Skip'), finish, 'ghost'), check);
  draw();
  keys = { Enter: () => { if (!check.disabled) { finish(); } } };
}

/** A flash card: think, turn it, rate yourself. */
function card(word, done) {
  const cover = el('button', { type: 'button', class: 'ml-turn', onclick: () => turn() }, icon('eye'), el('span', {}, t('Js.Learn.Show')));
  show('card', [ask(t('Js.Learn.Ask.Card')), headword(foreign, word.term, speaker(word.term))], [cover]);
  footer();
  talk(word.term);
  const turn = () => {
    work.replaceChildren(el('div', { class: 'ml-turned' }, own('p', { class: 'ml-meaning' }, word.meaning), word.example && el('div', { class: 'ml-example' }, sentence(word), own('p', { class: 'ml-muted' }, word.exampleMeaning))));
    const rate = n => done({ right: n > 1, self: n, silent: true });
    footer(el('div', { class: 'ml-rates' }, [1, 2, 3, 4].map(n => el('button', { type: 'button', class: `ml-rate ml-rate--${n}`, onclick: () => rate(n) }, el('kbd', { 'aria-hidden': 'true' }, String(n)), el('span', {}, t(`Js.Learn.Rate.${n}`))))));
    keys = { 1: () => rate(1), 2: () => rate(2), 3: () => rate(3), 4: () => rate(4), Enter: () => rate(3) };
  };
  cover.focus({ preventScroll: true });
  keys = { Enter: turn, ' ': turn };
}

const EXERCISES = { choose, back, cloze, listen, type, gap: gapped, order, card };

// ---- a round -----------------------------------------------------------------------------------------------------------------

function result(word) {
  if (!round.results.has(word.id)) { round.results.set(word.id, { mistakes: 0, almost: false, self: null, milliseconds: 0 }); }
  return round.results.get(word.id);
}

function step() {
  progress();
  const now = round.steps[round.position];
  if (!now) { finish(); return; }
  quiet();
  if (now.kind === 'intro') { intro(now.word, () => { round.leaves[round.position] = 'new'; next(); }); return; }
  startedAt = performance.now();
  EXERCISES[now.kind](now.word, outcome => answered(now, outcome));
}

function next() {
  const now = round.steps[round.position];
  round.position++;
  // the last time this word was asked in the round: the result is complete
  if (now.kind !== 'intro' && !round.steps.slice(round.position).some(s => s.word.id === now.word.id)) { store(now.word); }
  step();
}

function store(word) {
  const r = round.results.get(word.id);
  if (!r) { return; }
  put(pack.learner, { token: uuid(), wordId: word.id, mistakes: r.mistakes, almost: r.almost, self: r.self, milliseconds: Math.round(r.milliseconds), at: new Date().toISOString() });
  pack.words = pack.words.filter(w => w.id !== word.id);
  flush();
}

function answered(now, outcome) {
  const r = result(now.word);
  r.milliseconds += Math.min(120000, performance.now() - startedAt);
  round.leaves[round.position] = outcome.right ? (outcome.almost ? 'almost' : 'right') : 'wrong';
  const count = () => {
    if (outcome.self) { r.self ??= outcome.self; }
    if (outcome.right) { r.almost ||= Boolean(outcome.almost); } else { r.mistakes++; round.steps = again(round.steps, round.position, now, can()); }
  };
  if (outcome.silent) { count(); next(); return; }
  twig.update(round.leaves, round.steps.length);
  reveal(now);

  const answer = outcome.answer || now.word.term;
  const spoken = outcome.spoken || now.word.term;
  const text = outcome.right ? (outcome.almost ? t('Js.Learn.Almost', answer) : t('Js.Learn.Right')) : t('Js.Learn.Wrong', now.kind === 'choose' || now.kind === 'listen' ? now.word.meaning : answer);
  let left = false;
  let timer = 0;
  const go = () => { if (!left) { left = true; clearTimeout(timer); count(); next(); } };
  const continueButton = button(t('Js.Learn.Go'), go);
  // a typed answer the trainer does not know, but the person is sure of: their word counts
  const mine = !outcome.right && outcome.typed ? button(t('Js.Learn.Count'), () => { outcome.right = true; round.leaves[round.position] = 'right'; go(); }, 'ghost') : null;
  footer(el('div', { class: 'ml-verdict' }, icon(outcome.right ? 'check-circle' : 'x-circle'), el('strong', {}, text), field.querySelector('.ml-speak') ? null : speaker(spoken)), mine, continueButton);
  foot.classList.add(outcome.right ? (outcome.almost ? 'is-almost' : 'is-right') : 'is-wrong');
  say.textContent = text;
  keys = { Enter: go, ' ': go };
  continueButton.focus({ preventScroll: true });
  if (now.kind !== 'choose' && now.kind !== 'listen' && now.kind !== 'card') { talk(spoken); }
  if (outcome.right && !outcome.almost) { timer = setTimeout(go, 1100); }
}

/** After the answer the field shows what was asked for: the word in its gap, the word that was heard, the word in its sentence. */
function reveal(now) {
  const hole = field.querySelector('.ml-gap');
  if (hole) { hole.replaceWith(el('mark', { class: 'ml-filled' }, gap(now.word.example).word)); }
  if (now.kind === 'listen') { field.querySelector('.ml-listen').after(foreign('p', { class: 'ml-heard' }, now.word.term)); }
  if (now.kind === 'back' || now.kind === 'type') { const said = sentence(now.word); if (said) { said.classList.add('ml-late'); field.firstChild.append(said); } }
}

function start() {
  const planned = plan(pack.words, can(), pack.mode === 'cards');
  if (!planned.steps.length) { empty(); return; }
  round = { ...planned, position: 0, results: new Map(), leaves: [] };
  step();
}

// ---- the end -----------------------------------------------------------------------------------------------------------------

async function finish() {
  quiet();
  keys = null;
  const results = [...round.results.entries()];
  const missed = round.words.filter(w => round.results.get(w.id)?.mistakes > 0);
  const right = results.filter(([, r]) => r.mistakes === 0).length;
  const count = results.length;
  const leaves = round.leaves.filter(kind => kind !== 'new');
  round = null;
  footer();
  bar.setAttribute('aria-valuenow', 100);
  const goal = el('p', { class: 'ml-done__goal', role: 'status' });
  // the leaves of the round as a wreath around the number of words
  const prize = el('div', { class: 'ml-prize' }, el('span', { class: 'ml-prize__text' }, el('strong', {}, String(count)), el('small', {}, t(count === 1 ? 'Js.Learn.Done.Word' : 'Js.Learn.Done.Words'))));
  if (leaves.length) { prize.prepend(wreath(leaves)); }
  show('done', [prize, el('h2', {}, t('Js.Learn.Done')), count > 0 && el('p', {}, t('Js.Learn.Done.Right', Math.round((100 * right) / count))), goal],
    [missed.length > 0 && el('div', { class: 'ml-done__missed' }, el('h3', {}, t('Js.Learn.Done.Again')), el('ul', {}, missed.map(w => el('li', {}, foreign('strong', {}, w.term), own('span', {}, w.meaning)))))]);
  root.classList.add('is-done');

  const day = await flush();
  if (day) {
    goal.textContent = day.done >= day.goal ? t('Js.Learn.Done.Reached') + (day.streak > 1 ? ` · ${t('Js.Learn.Streak', day.streak)}` : '') : t('Js.Learn.Done.Goal', day.done, day.goal);
    goal.classList.toggle('is-reached', day.done >= day.goal);
  } else if (waiting() > 0) {
    goal.textContent = t('Js.Learn.Done.Offline');
  }

  // the next round is there at once: from what is left of the package, else fresh from the server
  const more = pack.words.length > 0 || (day && (day.due > 0 || day.newLeft > 0)) || source === 'more';
  const leave = el('a', { class: `mat-btn mat-btn--${more ? 'secondary' : 'primary'} mat-btn--lg`, href: home }, t('Js.Learn.Done.Home'));
  const nextRound = more ? button(t('Js.Learn.Done.More'), () => { if (pack.words.length) { start(); } else { load(); } }, 'primary', 'play') : null;
  footer(leave, nextRound);
  (nextRound || leave).focus({ preventScroll: true });
}

function empty() {
  footer();
  round = null;
  progress();
  const more = !deck && source !== 'more' && navigator.onLine !== false;
  show('done', [el('span', { class: 'ml-done__icon' }, icon('check')), el('h2', {}, t('Js.Learn.Empty')), el('p', {}, t('Js.Learn.Empty.Text'))]);
  root.classList.add('is-done');
  footer(el('a', { class: `mat-btn mat-btn--${more ? 'secondary' : 'primary'} mat-btn--lg`, href: home }, t('Js.Learn.Done.Home')), more ? button(t('Js.Learn.Empty.More'), () => { source = 'more'; load(); }, 'primary', 'plus') : null);
}

function failed(answer) {
  footer();
  show('done', [el('span', { class: 'ml-done__icon' }, icon('cloud-off')), el('h2', {}, t(answer.status === 0 ? 'Js.Learn.Offline' : 'Js.Learn.Failed'))]);
  root.classList.add('is-done');
  footer(el('a', { class: 'mat-btn mat-btn--secondary mat-btn--lg', href: home }, t('Js.Learn.Done.Home')), button(t('Js.Learn.Retry'), load, 'primary', 'refresh'));
}

// ---- the start ---------------------------------------------------------------------------------------------------------------

async function load() {
  // what is still in the box first, so the server does not hand out words that are done
  if (waiting() > 0) { await flush(); }
  const answer = await get(`/live/learn/package?source=${source}${deck ? `&deck=${deck}` : ''}`);
  if (answer.status === 401) { location.reload(); return; }
  pack = answer.ok ? answer.data : keptPackage(key());
  if (!pack) { failed(answer); return; }
  if (answer.ok) { keepPackage(key(), pack); }
  sound = pack.sound && localStorage.getItem(SOUND) !== 'off';
  whenReady(() => {
    voice = canSpeak(pack.language.voice);
    soundButton.hidden = !voice || !pack.sound;
    soundButton.setAttribute('aria-pressed', String(sound));
  });
  // a moment for the voices, so the first word can be heard
  setTimeout(start, voice || !window.speechSynthesis ? 0 : 150);
}

soundButton.addEventListener('click', () => {
  sound = !sound;
  try { localStorage.setItem(SOUND, sound ? 'on' : 'off'); } catch { /* private mode */ }
  soundButton.setAttribute('aria-pressed', String(sound));
  if (!sound) { quiet(); }
});

document.addEventListener('keydown', e => {
  if (e.altKey || e.ctrlKey || e.metaKey || e.repeat || !keys?.[e.key]) { return; }
  const at = e.target.closest?.('button, a, input, textarea');
  // a focused button does its own click on Enter and Space, a field takes its letters
  if (at && (at.matches('input, textarea') ? !at.readOnly : (e.key === 'Enter' || e.key === ' '))) { return; }
  e.preventDefault();
  keys[e.key]();
});

// leaving in the middle of a round: what is finished is stored already
root.querySelector('[data-learn-close]').addEventListener('click', async e => {
  if (!round || round.position === 0) { return; }
  e.preventDefault();
  if (await window.MatUi.confirm(t('Js.Learn.Leave'), { ok: t('Js.Learn.Leave.Ok') })) { location.href = home; }
});
window.addEventListener('online', flush);
window.addEventListener('pagehide', quiet);

load();
