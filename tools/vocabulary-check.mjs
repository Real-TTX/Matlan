// Checks the built-in vocabulary (src/MatLan/Resources/Vocabulary/*.tsv): node tools/vocabulary-check.mjs [topic …]
// One line = one word: key, part of speech, the word in de en es fr it, one sentence in de en es fr it (the word marked with *…*).
import { readFileSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const folder = join(dirname(fileURLToPath(import.meta.url)), '..', 'src', 'MatLan', 'Resources', 'Vocabulary');
const topics = JSON.parse(readFileSync(join(folder, 'topics.json'), 'utf8'));
const LANGS = ['de', 'en', 'es', 'fr', 'it'];
const HEADER = ['key', 'pos', ...LANGS, ...LANGS.map(l => l + '_ex')];
const POS = new Set(['noun', 'verb', 'adj', 'adv', 'num', 'phrase', 'word']);
const ARTICLES = {
  de: /^(der|die|das) /, es: /^(el|la|los|las) /,
  fr: /^(le |la |les |l'.+ \((m|f)\)$)/, it: /^(il |lo |la |i |gli |le |l'.+ \((m|f)\)$)/,
};
const wanted = process.argv.slice(2);
const errors = [];
const keys = new Map();
const german = new Map();
let words = 0;

for (const topic of topics) {
  if (wanted.length && !wanted.includes(topic.id)) continue;
  const file = join(folder, topic.id + '.tsv');
  if (!existsSync(file)) { errors.push(`${topic.id}: file is missing`); continue; }
  const lines = readFileSync(file, 'utf8').replace(/^\uFEFF/, '').split(/\r?\n/).filter(l => l.trim());
  if (lines[0] !== HEADER.join('\t')) errors.push(`${topic.id}: the header must be ${HEADER.join('<tab>')}`);
  if (lines.length - 1 < 20) errors.push(`${topic.id}: only ${lines.length - 1} words, at least 20 are needed`);
  lines.slice(1).forEach((line, i) => {
    const at = `${topic.id}:${i + 2}`;
    const c = line.split('\t');
    if (c.length !== HEADER.length) { errors.push(`${at}: ${c.length} columns instead of ${HEADER.length}`); return; }
    const row = Object.fromEntries(HEADER.map((h, n) => [h, c[n]]));
    words++;
    for (const h of HEADER) if (!row[h] || row[h] !== row[h].trim()) errors.push(`${at}: ${h} is empty or has spaces around it`);
    if (!/^[a-z0-9-]+$/.test(row.key)) errors.push(`${at}: key ${row.key}`);
    if (!POS.has(row.pos)) errors.push(`${at}: part of speech ${row.pos}`);
    if (keys.has(row.key)) errors.push(`${at}: key ${row.key} is already in ${keys.get(row.key)}`); else keys.set(row.key, at);
    const main = row.de.split(' / ')[0].toLowerCase();
    if (german.has(main)) errors.push(`${at}: "${row.de}" is already in ${german.get(main)}`); else german.set(main, at);
    for (const l of LANGS) {
      if (row.pos === 'noun' && ARTICLES[l] && !ARTICLES[l].test(row[l].split(' / ')[0]) && row[l][0] !== row[l][0].toUpperCase())
        errors.push(`${at}: ${l} "${row[l]}" needs its article (l' with (m) or (f) behind)`);
      const stars = (row[l + '_ex'].match(/\*/g) ?? []).length;
      if (stars !== 2 || !/\*[^*\s][^*]*\*/.test(row[l + '_ex'])) errors.push(`${at}: ${l}_ex must mark the word once with *…*`);
      if (!/[.!?»”"]$/.test(row[l + '_ex'])) errors.push(`${at}: ${l}_ex has no end mark`);
      if (row[l + '_ex'].length > 110) errors.push(`${at}: ${l}_ex is too long`);
    }
  });
}
errors.forEach(e => console.log(e));
console.log(errors.length ? `${errors.length} problems` : `ok, ${words} words`);
process.exit(errors.length ? 1 : 0);
