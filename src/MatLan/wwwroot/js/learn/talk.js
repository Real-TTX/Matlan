/* A conversation: the messages with translation, correction and words to keep; and the scenes, where starting takes a moment. */
import { el, icon, post, problem, t, toast } from './net.js';
import { canSpeak, speak, whenReady } from './speech.js';

// ---- the scenes: one click, then wait for the first message
const scenes = document.querySelector('[data-scenes]');
scenes?.addEventListener('submit', e => {
  const chosen = e.submitter;
  // disabled after the form has been read, so the chosen scene is sent
  setTimeout(() => scenes.querySelectorAll('button').forEach(b => { b.disabled = true; if (b === chosen) { b.querySelector('strong').textContent = t('Js.Wait'); } }));
});
window.addEventListener('pageshow', e => { if (e.persisted && scenes) { location.reload(); } });

// ---- one conversation
const box = document.querySelector('[data-talk]');
if (box) {
  const { voice, language, native } = box.dataset;
  const list = box.querySelector('[data-talk-messages]');
  const ideas = box.querySelector('[data-talk-ideas]');
  const form = box.querySelector('[data-talk-say]');
  const input = form.querySelector('textarea');
  const send = form.querySelector('button');
  let speaking = false;

  const tool = (name, label, onclick) => el('button', { type: 'button', class: 'mat-btn mat-btn--ghost mat-btn--icon mat-btn--sm', 'aria-label': label, 'data-tip': label, onclick }, icon(name));

  function keep(word) {
    const chip = el('button', { type: 'button', class: 'ml-chip', 'aria-label': t('Js.Talk.Keep', word.term), onclick: async () => {
      chip.disabled = true;
      const answer = await post('/live/words/keep', word);
      if (answer.ok) { chip.replaceChildren(icon('check'), el('strong', { lang: language }, word.term)); toast(t('Js.Talk.Kept'), 'success'); } else { chip.disabled = false; toast(problem(answer)); }
    } }, icon('plus'), el('strong', { lang: language }, word.term), el('span', { lang: native }, word.meaning));
    return chip;
  }

  function draw(m) {
    const bubble = el('div', { class: 'ml-msg__bubble' }, el('p', { lang: language }, m.text));
    const item = el('li', { class: `ml-msg ml-msg--${m.from === 'me' ? 'me' : 'ai'}` }, el('span', { class: 'mat-sr-only' }, m.from === 'me' ? t('Js.Talk.You') : ''), bubble);
    if (m.from !== 'me') {
      const tools = el('div', { class: 'ml-msg__tools' });
      if (speaking) { tools.append(tool('speaker', t('Js.Learn.Listen'), () => speak(m.text, voice))); }
      if (m.meaning) {
        const meaning = el('p', { class: 'ml-msg__meaning', lang: native, hidden: true }, m.meaning);
        bubble.append(meaning);
        const b = tool('languages', t('Js.Talk.Translate'), () => { meaning.hidden = !meaning.hidden; b.setAttribute('aria-pressed', String(!meaning.hidden)); });
        tools.append(b);
      }
      (m.words || []).forEach(w => tools.append(keep(w)));
      item.append(tools);
    } else if (m.correction?.better) {
      item.append(el('div', { class: 'ml-msg__fix' }, el('strong', {}, t('Js.Talk.Better'), ' ', el('span', { lang: language }, m.correction.better)), m.correction.why ? el('span', { lang: native }, m.correction.why) : null));
    }
    return item;
  }

  function offer(m) {
    ideas.replaceChildren(...((m?.from !== 'me' && m?.ideas) || []).map(i => el('button', { type: 'button', class: 'ml-chip', lang: language, onclick: () => { input.value = i; grow(); input.focus(); } }, i)));
  }

  function grow() { input.style.height = 'auto'; input.style.height = `${input.scrollHeight + 2}px`; send.disabled = !input.value.trim(); }
  const down = () => window.scrollTo({ top: document.documentElement.scrollHeight, behavior: 'smooth' });

  const messages = JSON.parse(document.getElementById('ml-talk-messages').textContent);
  const paint = () => { list.replaceChildren(...messages.map(draw)); offer(messages.at(-1)); };
  paint();
  whenReady(() => { speaking = canSpeak(voice); if (speaking) { paint(); } });
  grow();
  if (messages.length > 1) { window.scrollTo(0, document.documentElement.scrollHeight); }

  input.addEventListener('input', grow);
  input.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); form.requestSubmit(); } });
  form.addEventListener('submit', async e => {
    e.preventDefault();
    const text = input.value.trim();
    if (!text || input.readOnly) { return; }
    const mine = draw({ from: 'me', text });
    const dots = el('li', { class: 'ml-dots' }, t('Js.Talk.Thinking'));
    list.append(mine, dots);
    ideas.replaceChildren();
    input.value = '';
    input.readOnly = true;
    grow();
    down();
    const answer = await post(`/live/talk/${box.dataset.talk}`, { text });
    dots.remove();
    mine.remove();
    input.readOnly = false;
    if (answer.ok) {
      messages.push(...answer.data.messages);
      list.append(...answer.data.messages.map(draw));
      offer(messages.at(-1));
    } else {
      input.value = text;
      grow();
      offer(messages.at(-1));
      toast(problem(answer));
    }
    input.focus();
    down();
  });
}
