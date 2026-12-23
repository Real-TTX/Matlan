/* Many words at once: a source (list, photo, topic, text) becomes a proposal; the ticked words go to the list. */
import { el, post, problem, t } from './net.js';

const form = document.querySelector('[data-add]');
const $ = s => form.querySelector(s);
const source = $('[data-add-source]');
const outcome = $('[data-add-result]');
const error = $('[data-add-error]');
const go = $('[data-add-go]');
const save = $('[data-add-save]');
const all = $('[data-add-all]');
const list = $('.ml-proposal');
const files = {};
let kind = 'list';
let words = [];

form.querySelectorAll('[data-add-kind]').forEach(b => b.addEventListener('click', () => {
  kind = b.dataset.addKind;
  form.querySelectorAll('[data-add-kind]').forEach(x => x.setAttribute('aria-pressed', String(x === b)));
  form.querySelectorAll('[data-add-panel]').forEach(p => { p.hidden = p.dataset.addPanel !== kind; });
  error.hidden = true;
  $(`[data-add-panel="${kind}"]`).querySelector('textarea, input:not([type=file])')?.focus();
}));

form.querySelectorAll('[data-add-file]').forEach(input => input.addEventListener('change', () => {
  const file = input.files[0];
  files[input.dataset.addFile] = file;
  input.closest('.mat-dropzone').querySelector('[data-add-file-name]').textContent = file?.name || '';
  if (file) { propose(); }
}));

function fail(text) { error.querySelector('.mat-alert__body').textContent = text; error.hidden = false; }

/** A photo of a phone is several megabytes: 2000 pixels are plenty to read a page. */
async function smaller(file) {
  try {
    const picture = await createImageBitmap(file, { imageOrientation: 'from-image' });
    const scale = Math.min(1, 2000 / Math.max(picture.width, picture.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(picture.width * scale);
    canvas.height = Math.round(picture.height * scale);
    canvas.getContext('2d').drawImage(picture, 0, 0, canvas.width, canvas.height);
    return await new Promise(resolve => canvas.toBlob(b => resolve(b || file), 'image/jpeg', 0.85));
  } catch { return file; }
}

async function propose() {
  error.hidden = true;
  const text = kind === 'photo' ? '' : form.elements[{ list: 'AddList', topic: 'AddTopic', text: 'AddText' }[kind]].value.trim();
  const file = files[kind];
  if (kind === 'photo' && !file) { fail(t('Js.Add.NoPhoto')); return; }
  if (!text && !file) { fail(t('Js.Add.Empty')); return; }
  const body = new FormData();
  body.append('kind', kind);
  body.append('text', text);
  if (file) { body.append('file', kind === 'photo' ? await smaller(file) : file, file.name); }
  const label = go.querySelector('span');
  const before = label.textContent;
  go.disabled = true;
  go.classList.add('is-loading');
  if (kind !== 'list') { label.textContent = t('Js.Add.Reading'); }
  const answer = await post('/live/words/propose', body);
  go.disabled = false;
  go.classList.remove('is-loading');
  label.textContent = before;
  if (!answer.ok) { fail(problem(answer)); return; }
  words = answer.data.words;
  draw();
}

function draw() {
  list.replaceChildren(...words.map((w, i) => el('li', {}, el('label', {}, el('input', { type: 'checkbox', checked: true, 'data-i': i }), el('strong', {}, w.term), el('span', {}, w.meaning), w.example ? el('small', {}, w.example.replace(/\*/g, '')) : null))));
  source.hidden = true;
  outcome.hidden = false;
  all.checked = true;
  count();
  outcome.querySelector('h2').focus();
}

const chosen = () => [...list.querySelectorAll('input:checked')].map(b => words[Number(b.dataset.i)]);

function count() {
  const n = chosen().length;
  save.disabled = n === 0;
  save.querySelector('span').textContent = n === 1 ? t('Js.Add.Save.One') : t('Js.Add.Save', n);
  all.checked = n === words.length;
  all.indeterminate = n > 0 && n < words.length;
}

go.addEventListener('click', propose);
list.addEventListener('change', count);
all.addEventListener('change', () => { list.querySelectorAll('input').forEach(b => { b.checked = all.checked; }); count(); });
$('[data-add-back]').addEventListener('click', () => { outcome.hidden = true; source.hidden = false; form.querySelectorAll('[data-add-file]').forEach(i => { i.value = ''; }); for (const k of Object.keys(files)) { delete files[k]; } form.querySelectorAll('[data-add-file-name]').forEach(n => { n.textContent = ''; }); });
form.addEventListener('keydown', e => { if (e.key === 'Enter' && e.target.matches('input:not([type=checkbox])')) { e.preventDefault(); propose(); } });
form.addEventListener('submit', () => { form.elements.Words.value = JSON.stringify(chosen()); });
