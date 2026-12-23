/* The rules of the trainer without a page around them: comparing what somebody typed, making the exercises of a word, planning a round.
   No DOM, no network – tested with node (tests/js). */

const ARTICLES = {
  de: ['der', 'die', 'das', 'ein', 'eine', 'den', 'dem', 'einen'],
  en: ['the', 'a', 'an', 'to'],
  es: ['el', 'la', 'los', 'las', 'un', 'una', 'unos', 'unas'],
  fr: ['le', 'la', 'les', 'l', 'un', 'une', 'des'],
  it: ['il', 'lo', 'la', 'i', 'gli', 'le', 'l', 'un', 'uno', 'una'],
  pt: ['o', 'a', 'os', 'as', 'um', 'uma'],
  nl: ['de', 'het', 'een'],
};

// letters that do not come apart into a letter and an accent
const PLAIN = { ß: 'ss', æ: 'ae', œ: 'oe', ø: 'o', đ: 'd', ł: 'l', ı: 'i', ð: 'd', þ: 'th' };

/** Lower case, one kind of apostrophe, no punctuation, single spaces. */
export function normalise(text) {
  return String(text || '').normalize('NFC').toLocaleLowerCase().replace(/[’‘`´]/g, "'").replace(/[.,;:!?¿¡"„“”«»…]/g, ' ').replace(/\s+/g, ' ').trim();
}

/** The same text without its accents ("está" → "esta", "ä" → "a"). */
export function withoutAccents(text) {
  return text.normalize('NFD').replace(/\p{Mn}/gu, '').replace(/[ßæœøđłıðþ]/g, c => PLAIN[c]);
}

/** What counts as right: the parts of "a / b", each with and without what stands in brackets. */
export function alternatives(answer) {
  const found = new Set();
  for (const part of String(answer || '').split(/\s*[/|]\s*/)) {
    const full = normalise(part.replace(/[()]/g, ' '));
    const short = normalise(part.replace(/\([^)]*\)/g, ' '));
    if (short) { found.add(short); }
    if (full) { found.add(full); }
  }
  return [...found];
}

/** The word without the article before it ("la manzana" → "manzana", "l'eau" → "eau"). */
export function withoutArticle(text, language) {
  const articles = ARTICLES[language] || [];
  const split = /^([^\s']+)(?:\s+|')(.+)$/.exec(text);
  return split && articles.includes(split[1]) ? split[2] : text;
}

/** How many letters have to change; two swapped neighbours count once. */
export function distance(a, b) {
  const m = a.length;
  const n = b.length;
  if (Math.abs(m - n) > 3) { return 9; }
  const d = Array.from({ length: m + 1 }, (_, i) => [i, ...new Array(n).fill(0)]);
  for (let j = 0; j <= n; j++) { d[0][j] = j; }
  for (let i = 1; i <= m; i++) {
    for (let j = 1; j <= n; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      d[i][j] = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + cost);
      if (i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) { d[i][j] = Math.min(d[i][j], d[i - 2][j - 2] + 1); }
    }
  }
  return d[m][n];
}

/**
 * 'right', 'almost' (an accent, the article or a letter is off) or 'wrong'.
 * German keyboards without umlauts: "ae" for "ä" is right.
 */
export function compare(given, answer, language) {
  const said = normalise(given);
  if (!said) { return 'wrong'; }
  const options = alternatives(answer);
  const umlauts = s => (language === 'de' ? s.replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss') : s);
  if (options.some(o => o === said || umlauts(o) === umlauts(said))) { return 'right'; }
  // "to" before an English verb may be left out
  if (language === 'en' && options.some(o => o.replace(/^to /, '') === said.replace(/^to /, ''))) { return 'right'; }
  const bare = s => withoutAccents(withoutArticle(s, language)).replace(/[-']/g, ' ').replace(/\s+/g, ' ').trim();
  const mine = bare(said);
  for (const option of options) {
    const wanted = bare(option);
    if (mine === wanted || bare(umlauts(said)) === bare(umlauts(option))) { return 'almost'; }
    const allowed = wanted.length >= 9 ? 2 : wanted.length >= 5 ? 1 : 0;
    if (allowed > 0 && distance(mine, wanted) <= allowed) { return 'almost'; }
  }
  return 'wrong';
}

/** The sentence cut at its word: "Como una *manzana*." → { before, word, after }, or null. */
export function gap(example) {
  const parts = String(example || '').split('*');
  return parts.length === 3 && parts[1].trim() ? { before: parts[0], word: parts[1], after: parts[2] } : null;
}

export const plain = example => String(example || '').replace(/\*/g, '');

/** The tiles of a sentence to put in order (3 to 9), or null. The capital letter of the first word would give it away, except where nouns have one. */
export function tiles(example) {
  const words = plain(example).trim().split(/\s+/).filter(Boolean);
  return words.length >= 3 && words.length <= 9 ? words : null;
}

export function shuffle(list, random = Math.random) {
  const out = [...list];
  for (let i = out.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1));
    [out[i], out[j]] = [out[j], out[i]];
  }
  return out;
}

/** The tiles in another order than the right one. */
export function mix(words, random = Math.random) {
  for (let i = 0; i < 8; i++) {
    const mixed = shuffle(words, random);
    if (mixed.some((w, k) => w !== words[k])) { return mixed; }
  }
  return [...words].reverse();
}

/** Do two answers mean the same (one shared alternative)? Then the one must not stand as a wrong answer beside the other. */
export function same(a, b) {
  const one = alternatives(a);
  return alternatives(b).some(x => one.includes(x));
}

/**
 * Three wrong answers for a word: the same kind of word first, then the same list, never one that would also be right.
 * field: 'meaning' or 'term' – what the buttons show.
 */
export function distractors(word, pool, field, count = 3, random = Math.random) {
  const other = field === 'meaning' ? 'term' : 'meaning';
  const chosen = [];
  const candidates = shuffle(pool, random)
    .filter(p => p.id !== word.id && !same(p[field], word[field]) && !same(p[other], word[other]))
    .map(p => ({ p, rank: (p.pos && p.pos === word.pos ? 0 : 2) + (p.deck === word.deck ? 0 : 1) }))
    .sort((a, b) => a.rank - b.rank);
  for (const { p } of candidates) {
    if (chosen.length === count) { break; }
    if (!chosen.some(c => same(c, p[field]))) { chosen.push(p[field]); }
  }
  return chosen;
}

/**
 * The exercise for a word that is repeated, by how well it sits: a fresh one is recognised, a growing one is produced with help, a firm one is written.
 * can: { listen, choose } – is there a voice, are there enough other words?
 */
export function exercise(word, can, random = Math.random) {
  const options = [];
  if (word.strength <= 1) {
    if (can.choose) { options.push('choose', 'back'); if (gap(word.example)) { options.push('cloze'); } if (can.listen) { options.push('listen'); } }
    options.push('type');
  } else if (word.strength === 2) {
    options.push('type');
    if (tiles(word.example)) { options.push('order'); }
    if (gap(word.example)) { options.push('gap'); }
    if (can.listen && can.choose) { options.push('listen'); }
  } else {
    options.push('type');
    if (gap(word.example)) { options.push('gap'); }
  }
  return options[Math.floor(random() * options.length)];
}

export const ROUND = 12;
export const NEW_PER_ROUND = 5;

/**
 * The words of the next round: the repetitions first, at most five new ones among them.
 * A new word is shown, recognised and then recalled, with other words between; a repeated one is asked once.
 */
export function plan(words, can, cards, random = Math.random) {
  const fresh = words.filter(w => w.strength === 0);
  const known = words.filter(w => w.strength > 0);
  // with little to repeat a round takes more new ones, and one or two are not left over for a round of their own
  const some = Math.max(NEW_PER_ROUND, Math.min(NEW_PER_ROUND + 1, ROUND - known.length));
  const news = fresh.slice(0, fresh.length - some <= 2 ? fresh.length : some);
  const repeats = known.slice(0, ROUND - news.length);
  if (cards) {
    const both = shuffle([...repeats, ...news], random).map(word => ({ word, kind: 'card' }));
    return { words: [...repeats, ...news], steps: spread(news.map(word => ({ word, kind: 'intro' })), both) };
  }

  const asked = shuffle(repeats, random).map(word => ({ word, kind: exercise(word, can, random) }));
  // new words in twos: shown, recognised right after, recalled once the others had their turn
  const first = [];
  const last = [];
  for (let i = 0; i < news.length; i += 2) {
    const pair = news.slice(i, i + 2);
    pair.forEach(word => first.push({ word, kind: 'intro' }));
    if (can.choose) { shuffle(pair, random).forEach(word => first.push({ word, kind: 'choose' })); }
  }
  news.forEach((word, i) => last.push({ word, kind: can.choose && i % 2 ? 'back' : 'type' }));
  const middle = Math.ceil(asked.length / 2);
  return { words: [...repeats, ...news], steps: [...asked.slice(0, middle), ...first, ...asked.slice(middle), ...last] };
}

// every intro stands somewhere before the card of its word
function spread(intros, cards) {
  const out = [];
  for (const card of cards) {
    const intro = intros.find(i => i.word.id === card.word.id);
    if (intro) { out.push(intro); }
    out.push(card);
  }
  // a new word is not asked right after it was shown: its card moves two places back
  for (let i = out.length - 2; i >= 0; i--) {
    if (out[i].kind === 'intro' && out[i + 1].word.id === out[i].word.id) {
      const [card] = out.splice(i + 1, 1);
      out.splice(Math.min(out.length, i + 3), 0, card);
    }
  }
  return out;
}

/** After a mistake the word comes again a little later, in the simplest form that still asks for it. */
export function again(steps, position, step, can) {
  const kind = step.kind === 'card' ? 'card' : step.kind === 'choose' || step.kind === 'back' || step.kind === 'listen' || step.kind === 'cloze' ? (can.choose ? 'choose' : 'type') : 'type';
  const at = Math.min(steps.length, position + 4);
  return [...steps.slice(0, at), { word: step.word, kind, again: true }, ...steps.slice(at)];
}
