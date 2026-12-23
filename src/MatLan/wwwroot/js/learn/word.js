/* A word of an own list: with one side filled in, the AI fills in the rest. What the person typed stays. */
import { post, problem, t } from './net.js';

const form = document.querySelector('[data-word-form]');
const button = form.querySelector('[data-word-fill]');
const field = name => form.elements[name];

button?.addEventListener('click', async () => {
  const state = form.querySelector('[data-word-fill-state]');
  const text = field('Term').value.trim() || field('Meaning').value.trim();
  if (!text) { state.textContent = t('Js.Fill.First'); field('Term').focus(); return; }
  button.disabled = true;
  state.textContent = t('Js.Wait');
  const answer = await post('/live/ai/word', { text });
  button.disabled = false;
  if (!answer.ok) { state.textContent = problem(answer); return; }
  const w = answer.data;
  for (const [name, value] of [['Term', w.term], ['Meaning', w.meaning], ['Example', w.example], ['ExampleMeaning', w.exampleMeaning], ['Pos', w.partOfSpeech]]) {
    if (value && !field(name).value.trim()) { field(name).value = value; field(name).dispatchEvent(new Event('input', { bubbles: true })); }
  }
  state.textContent = t('Js.Fill.Done');
});
