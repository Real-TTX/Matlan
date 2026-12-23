import assert from 'node:assert/strict';
import { test } from 'node:test';
import { again, alternatives, compare, distance, distractors, exercise, gap, mix, plan, same, shuffle, tiles } from '../../src/MatLan/wwwroot/js/learn/core.js';

const all = { listen: true, choose: true };
const word = (id, strength = 0, extra = {}) => ({ id, term: `term${id}`, meaning: `meaning${id}`, pos: 'n', deck: 1, strength, example: 'Uno dos *tres* cuatro.', ...extra });

// a small generator with a seed: the tests are the same every time
function seeded(seed) { return () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648; }; }

test('what counts as right', () => {
  assert.equal(compare('la manzana', 'la manzana', 'es'), 'right');
  assert.equal(compare('  La  Manzana. ', 'la manzana', 'es'), 'right');
  assert.equal(compare('como estas', '¿Cómo estás?', 'es'), 'almost');
  assert.equal(compare('¿cómo estás', '¿Cómo estás?', 'es'), 'right');
  assert.equal(compare('la comida', 'el almuerzo / la comida', 'es'), 'right');
  assert.equal(compare('épouse', "l'épouse (f)", 'fr'), 'almost');
  assert.equal(compare("l’épouse", "l'épouse (f)", 'fr'), 'right');
  assert.equal(compare('run', 'to run', 'en'), 'right');
  assert.equal(compare('Tuer', 'die Tür', 'de'), 'almost');
  assert.equal(compare('die Tuer', 'die Tür', 'de'), 'right');
});

test('a missing or wrong article, an accent and a typo are almost right', () => {
  assert.equal(compare('manzana', 'la manzana', 'es'), 'almost');
  assert.equal(compare('el manzana', 'la manzana', 'es'), 'almost');
  assert.equal(compare('eau', "l'eau", 'fr'), 'almost');
  assert.equal(compare('la manzna', 'la manzana', 'es'), 'almost');
  assert.equal(compare('Strasse', 'die Straße', 'de'), 'almost');
});

test('short words forgive nothing, other words are wrong', () => {
  assert.equal(compare('no', 'nos', 'es'), 'wrong');
  assert.equal(compare('pera', 'la manzana', 'es'), 'wrong');
  assert.equal(compare('', 'hola', 'es'), 'wrong');
  assert.equal(compare('?!', 'hola', 'es'), 'wrong');
  assert.equal(compare('the', 'the house', 'en'), 'wrong');
});

test('distance counts swapped neighbours once', () => {
  assert.equal(distance('house', 'huose'), 1);
  assert.equal(distance('house', 'house'), 0);
  assert.equal(distance('a', 'abcdef'), 9);
});

test('alternatives and the same meaning', () => {
  assert.deepEqual(alternatives('auf Wiedersehen / tschüss'), ['auf wiedersehen', 'tschüss']);
  assert.ok(same('bonjour', 'bonjour'));
  assert.ok(same('das Mädchen / die Tochter', 'die Tochter'));
  assert.ok(!same('das Haus', 'der Hund'));
});

test('the gap of a sentence and its tiles', () => {
  assert.deepEqual(gap('Como una *manzana* cada día.'), { before: 'Como una ', word: 'manzana', after: ' cada día.' });
  assert.equal(gap('No word here.'), null);
  assert.equal(gap('*'), null);
  assert.deepEqual(tiles('Como una *manzana*.'), ['Como', 'una', 'manzana.']);
  assert.equal(tiles('Zu kurz'), null);
  assert.equal(tiles('one two three four five six seven eight nine ten'), null);
  for (let i = 0; i < 50; i++) { assert.notDeepEqual(mix(['a', 'b', 'c']), ['a', 'b', 'c']); }
  assert.deepEqual(mix(['a', 'a', 'a']), ['a', 'a', 'a']);
});

test('a wrong answer is never also right', () => {
  const pool = [{ id: 1, term: 'bonjour', meaning: 'guten Morgen', pos: 'x', deck: 1 }, { id: 2, term: 'bonjour', meaning: 'guten Tag', pos: 'x', deck: 1 },
    { id: 3, term: 'salut', meaning: 'hallo', pos: 'x', deck: 1 }, { id: 4, term: 'merci', meaning: 'danke', pos: 'x', deck: 1 }, { id: 5, term: 'coucou', meaning: 'hallo', pos: 'x', deck: 1 }, { id: 6, term: 'oui', meaning: 'ja', pos: 'x', deck: 1 }];
  for (let i = 0; i < 40; i++) {
    const wrong = distractors(pool[0], pool, 'meaning');
    assert.ok(!wrong.includes('guten Tag'));
    assert.equal(new Set(wrong).size, 3);
  }
});

test('wrong answers are of the same kind first', () => {
  const pool = [...Array(5)].map((_, i) => word(i + 10)).concat([...Array(5)].map((_, i) => word(i + 20, 0, { pos: 'v' })));
  const wrong = distractors(word(1), pool, 'term');
  assert.ok(wrong.every(t => /^term1\d$/.test(t)), wrong.join());
});

test('a new word is shown, recognised and then recalled', () => {
  const { steps, words } = plan([1, 2, 3, 4, 5, 6, 7, 8].map(i => word(i)), all, false, seeded(1));
  assert.equal(words.length, 8);
  for (const w of words) {
    const kinds = steps.filter(s => s.word.id === w.id).map(s => s.kind);
    assert.equal(kinds[0], 'intro');
    assert.equal(kinds[1], 'choose');
    assert.ok(['type', 'back'].includes(kinds[2]));
    assert.equal(kinds.length, 3);
  }
});

test('a round has about twelve words, at most five new among repetitions', () => {
  const words = [...Array(30)].map((_, i) => word(i + 1, i < 20 ? 2 : 0));
  const round = plan(words, all, false, seeded(2));
  assert.equal(round.words.length, 12);
  assert.equal(round.words.filter(w => w.strength === 0).length, 5);
  assert.equal(plan([], all, false).steps.length, 0);
});

test('without a voice nothing is heard, without other words nothing is chosen', () => {
  const random = seeded(3);
  for (let i = 0; i < 200; i++) {
    const w = word(1, 1 + (i % 3));
    assert.notEqual(exercise(w, { listen: false, choose: true }, random), 'listen');
    assert.ok(['type', 'order', 'gap'].includes(exercise(w, { listen: true, choose: false }, random)));
    assert.equal(exercise({ ...w, strength: 3, example: '' }, all, random), 'type');
  }
});

test('flash cards: every card once, the new ones after they were shown', () => {
  const round = plan([word(1), word(2), word(3, 1), word(4, 3)], all, true, seeded(4));
  assert.equal(round.steps.filter(s => s.kind === 'card').length, 4);
  for (const id of [1, 2]) {
    assert.ok(round.steps.findIndex(s => s.word.id === id && s.kind === 'intro') < round.steps.findIndex(s => s.word.id === id && s.kind === 'card'));
  }
});

test('a mistake brings the word back a little later', () => {
  const steps = [...Array(8)].map((_, i) => ({ word: word(i), kind: 'type' }));
  const later = again(steps, 2, steps[2], all);
  assert.equal(later.length, 9);
  assert.equal(later[6].word.id, 2);
  assert.equal(again(steps, 7, steps[7], all).at(-1).word.id, 7);
  assert.equal(again([{ word: word(1), kind: 'back' }], 0, { word: word(1), kind: 'back' }, { choose: false }).at(-1).kind, 'type');
});

test('shuffle keeps everything', () => {
  assert.deepEqual(shuffle([1, 2, 3, 4], seeded(5)).sort(), [1, 2, 3, 4]);
});
