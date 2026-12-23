#!/usr/bin/env node
/* The whole of MatLan in a browser, against a running app on an EMPTY database whose AI is tests/e2e/fake-ai.mjs:
     node tests/e2e/fake-ai.mjs &
     MATAI_URL=http://localhost:7097/v1 MATAI_KEY=x … dotnet run --project src/MatLan --no-launch-profile
     NODE_PATH=<folder with playwright-core> node tests/e2e/flow.js http://localhost:8070 <folder for the pictures> [--docs]
   Console errors, page errors and failed requests count as failures. --docs also writes the pictures of the README to docs/images. */
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright-core');

const base = (process.argv[2] || 'http://localhost:8070').replace(/\/$/, '');
const out = process.argv[3] || path.join(require('node:os').tmpdir(), 'matlan-flow');
const docs = process.argv.includes('--docs') ? path.join(__dirname, '..', '..', 'docs', 'images') : null;
fs.mkdirSync(out, { recursive: true });
if (docs) { fs.mkdirSync(docs, { recursive: true }); }

// Playwright's own headless shell, never an installed Edge or Chrome (on Windows a fresh profile of those costs the account a failed sign-in)
function shell() {
  const home = process.env.PLAYWRIGHT_BROWSERS_PATH || (process.platform === 'win32' ? path.join(process.env.LOCALAPPDATA, 'ms-playwright') : path.join(process.env.HOME, '.cache', 'ms-playwright'));
  const dir = fs.readdirSync(home).filter(d => d.startsWith('chromium_headless_shell')).sort().pop();
  const find = d => { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); const hit = e.isDirectory() ? find(p) : /^(chrome-)?headless[-_]shell(\.exe)?$/i.test(e.name) ? p : null; if (hit) { return hit; } } return null; };
  return find(path.join(home, dir));
}

const problems = [];
let allowed = null; // a request that is meant to fail
let checks = 0;
const ok = (condition, what) => { checks++; if (!condition) { problems.push(what); console.log('  FAILED', what); } };
const step = name => console.log('-', name);

async function open(browser, options) {
  const context = await browser.newContext({ locale: 'de-DE', timezoneId: 'Europe/Berlin', viewport: { width: 1280, height: 860 }, ...options });
  context.setDefaultTimeout(9000);
  const page = await context.newPage();
  page.on('console', m => { if (m.type() === 'error' && !allowed) { problems.push(`console: ${m.text().slice(0, 300)} @ ${page.url()}`); } });
  page.on('pageerror', e => problems.push(`page error: ${e.message} @ ${page.url()}`));
  page.on('response', r => { if (r.status() >= 400 && !(allowed && r.url().includes(allowed))) { problems.push(`${r.status()} ${r.url()}`); } });
  // the kinds of exercises that need a voice: the headless shell has none
  await page.addInitScript(() => {
    const voice = { name: 'Test', lang: 'es-ES', default: true, localService: true, voiceURI: 'test' };
    Object.defineProperty(window, 'speechSynthesis', { value: { getVoices: () => [voice], speak: u => { window.spoken = u.text; }, cancel() {}, addEventListener() {} } });
    window.SpeechSynthesisUtterance = class { constructor(text) { this.text = text; } };
  });
  return { context, page };
}

const shot = async (page, name, doc) => {
  await page.waitForTimeout(350);
  await page.screenshot({ path: path.join(out, `${name}.png`) });
  if (docs && doc) { await page.screenshot({ path: path.join(docs, `${doc}.png`) }); }
};
const wide = async page => ok(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `the page is wider than the window: ${page.url()}`);

/** Learns until the round is over, right or (every n-th time) wrong; answers which exercises came. strength: pretends that the words sit this well. */
async function learn(page, { address = '/Learn', wrongEvery = 6, strength = null, pictures = null } = {}) {
  let pack = null;
  await page.route('**/live/learn/package**', async route => {
    const response = await route.fetch();
    const data = await response.json();
    if (strength !== null) { data.words.forEach(w => { w.strength = strength; }); }
    pack ??= data;
    await route.fulfill({ response, json: data });
  });
  await page.goto(base + address);
  await page.waitForSelector('.ml-ex');
  const seen = {};
  let asked = 0;
  for (let i = 0; i < 80 && !(await page.locator('.ml-ex--done').count()); i++) {
    const now = await page.evaluate(() => {
      const has = s => Boolean(document.querySelector(s));
      return { kind: has('.ml-ex--intro') ? 'intro' : has('.ml-ex--card') ? 'card' : has('.ml-options') ? (has('.ml-listen') ? 'listen' : has('.ml-gap') ? 'cloze' : 'choose') : has('.ml-bank') ? 'order' : has('.ml-gap') ? 'gap' : 'type',
        big: document.querySelector('.ml-word-big strong')?.textContent, native: (document.querySelector('.ml-example .ml-muted') || document.querySelector('.ml-meaning'))?.textContent, spoken: window.spoken };
    });
    seen[now.kind] = (seen[now.kind] || 0) + 1;
    if (seen[now.kind] === 1 && pictures) { await shot(page, `${pictures}-${now.kind}`, now.kind === 'gap' ? (page.viewportSize().width < 500 ? 'phone-learn' : 'learn') : null); }
    if (now.kind === 'intro') { await page.click('.ml-learn__foot .mat-btn--primary'); continue; }
    if (now.kind === 'card') { await page.keyboard.press('Enter'); await page.waitForSelector('.ml-rate'); await page.keyboard.press(String(1 + (i % 4))); continue; }
    asked++;
    const wrong = asked % wrongEvery === 0;
    const word = pack.words.find(w => (now.big ? w.term === now.big || w.meaning === now.big : now.kind === 'listen' ? w.term.startsWith(now.spoken) : w.example && (w.exampleMeaning ? now.native?.startsWith(w.exampleMeaning) : now.native?.includes(w.meaning))));
    ok(word, `the word of the exercise ${now.kind} is in the package (${now.big || now.native || now.spoken})`);
    if (['choose', 'cloze', 'listen'].includes(now.kind)) {
      const options = await page.locator('.ml-option span').allTextContents();
      const right = options.findIndex(o => o === word?.term || o === word?.meaning);
      ok(options.length === 4 && right >= 0, `four answers, one of them right (${now.kind})`);
      ok(await page.evaluate(() => document.querySelector('.ml-options').getBoundingClientRect().bottom <= document.querySelector('.ml-learn__foot').getBoundingClientRect().top + 1), `every answer is in view (${now.kind})`);
      await page.keyboard.press(String(1 + (wrong ? (right + 1) % options.length : Math.max(0, right))));
    } else if (now.kind === 'order') {
      if (wrong) { await page.click('.ml-learn__foot .mat-btn--ghost'); } else {
        for (const part of word.example.replace(/\*/g, '').trim().split(/\s+/)) { await page.locator('.ml-bank .ml-tile', { hasText: new RegExp(`^${part.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`) }).first().click(); }
        await page.click('.ml-learn__foot .mat-btn--primary');
      }
    } else {
      await page.fill('.ml-type', wrong ? 'xyz' : now.kind === 'gap' ? word.example.split('*')[1] : word.term.split(' / ')[0]);
      await page.keyboard.press('Enter');
    }
    const verdict = await page.evaluate(() => document.querySelector('.ml-learn__foot').className);
    ok(verdict.includes(wrong ? 'is-wrong' : 'is-right'), `${now.kind} of "${word?.term}" is judged ${wrong ? 'wrong' : 'right'}: ${verdict}`);
    ok(await page.locator('.ml-vine .ml-leaf').count() === i + 1, `a leaf for every step (${i + 1})`);
    if (wrong && seen.wrong !== 1 && pictures) { seen.wrong = 1; await shot(page, `${pictures}-wrong`); }
    await page.locator('.ml-learn__foot .mat-btn--primary').click();
  }
  ok(await page.locator('.ml-ex--done').count(), 'the round comes to its end');
  ok(await page.locator('.ml-wreath .ml-leaf').count() >= 16, 'the leaves of the round make a wreath');
  await page.waitForTimeout(400);
  if (pictures) { await shot(page, `${pictures}-done`); }
  await page.unroute('**/live/learn/package**');
  return seen;
}

/** Answers of the last days, so the pictures show a life with MatLan. */
async function past(page, days) {
  await page.goto(`${base}/Today`);
  await page.evaluate(async count => {
    const headers = { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('form[data-page-token] input').value };
    for (let day = count; day >= 1; day--) {
      if (day === 9 || day === 17) { continue; }
      const pack = await (await fetch('/live/learn/package?source=more')).json();
      const repeats = await (await fetch('/live/learn/package?source=today')).json();
      const words = [...pack.words, ...repeats.words.slice(0, 8 + (day * 7) % 9)];
      const results = words.map((w, i) => ({ token: crypto.randomUUID(), wordId: w.id, mistakes: (i * 3 + day) % 7 === 0 ? 2 : 0, almost: (i + day) % 6 === 0, self: null, milliseconds: 9000 + 900 * i, at: new Date(Date.now() - day * 86400000 + i * 9000).toISOString() }));
      await fetch('/live/learn/results', { method: 'POST', headers, body: JSON.stringify({ learner: pack.learner, results }) });
    }
  }, days);
}

(async () => {
  const browser = await chromium.launch({ executablePath: shell() });
  try {
    const { context, page } = await open(browser);

    step('landing page, first account, language');
    await page.goto(base);
    await shot(page, 'landing', 'landing');
    await page.goto(`${base}/Account/Register`);
    await page.fill('input[name=DisplayName]', 'Alex');
    await page.fill('input[name=Email]', 'admin@example.com');
    for (const field of await page.locator('input[type=password]').all()) { await field.fill('Start12345'); }
    await page.click('button[type=submit].mat-btn--primary');
    await page.waitForURL(/Languages\/New/);
    await page.locator('input[name=Language][value=es]').check({ force: true });
    await shot(page, 'language');
    await page.click('button[type=submit].mat-btn--primary');
    await page.waitForURL(/Today/);

    step('a round with new words');
    const first = await learn(page, { pictures: 'new' });
    ok(first.intro >= 5 && first.choose && first.type, `new words are shown, chosen and typed: ${JSON.stringify(first)}`);
    await page.goto(`${base}/Today`);
    ok(/\d/.test(await page.locator('main').innerText()), 'the day shows numbers');

    step('own list: paste, propose, save, a word, share, copy as a guest');
    await page.goto(`${base}/Decks/Edit`);
    await page.fill('input[name=Name]', 'Lektion 3');
    await page.click('button[type=submit].mat-btn--primary');
    await page.waitForURL(/Add/);
    await page.fill('textarea[name=AddList]', 'la casa – das Haus\nel perro\tder Hund\nel gato;die Katze\nbeber = trinken\nla ventana - das Fenster');
    await page.click('[data-add-go]');
    await page.waitForSelector('.ml-proposal li');
    ok(await page.locator('.ml-proposal li').count() === 5, 'five words are proposed');
    await page.locator('.ml-proposal input').nth(3).uncheck();
    await page.click('[data-add-save]');
    await page.waitForURL(/Decks\/\d+$/);
    const deck = page.url();
    await page.goto(`${deck}/Word`);
    await page.fill('input[name=Term]', 'la mesa');
    await page.click('button[type=submit].mat-btn--primary');
    ok(await page.locator('.mat-field__error, .field-validation-error, [aria-invalid=true]').count() > 0, 'a word without its meaning is refused');
    await page.fill('input[name=Meaning]', 'der Tisch');
    await page.fill('input[name=Example]', 'La mesa es grande.');
    await page.click('button[type=submit].mat-btn--primary');
    await page.goto(`${deck}/Share`);
    await page.click('button[formaction*=On]');
    const link = await page.inputValue('#share-link');
    await shot(page, 'share');
    const guest = await open(browser);
    await guest.page.goto(link);
    ok((await guest.page.locator('main').innerText()).includes('la mesa'), 'a guest sees the shared words');
    await shot(guest.page, 'link');
    await guest.context.close();

    step('the AI: a topic, a photo, fill in, explain, a failure, a conversation');
    await page.goto(`${deck}/Add`);
    await page.click('[data-add-kind=topic]');
    await page.fill('[name=AddTopic]', 'Camping mit Kindern');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.ml-proposal li');
    await shot(page, 'add', 'add');
    await page.click('[data-add-save]');
    await page.waitForURL(/Decks\/\d+$/);
    await page.goto(`${deck}/Add`);
    await page.click('[data-add-kind=photo]');
    await page.setInputFiles('[data-add-file=photo]', path.join(out, 'share.png'));
    await page.waitForSelector('.ml-proposal li');
    await page.goto(`${deck}/Add`);
    await page.click('[data-add-kind=text]');
    // an answer that is no list: MatLan asks the AI once more and gets one
    await page.fill('[name=AddText]', 'please answer garbage now');
    await page.click('[data-add-go]');
    await page.waitForSelector('.ml-proposal li');
    await page.goto(`${deck}/Add`);
    await page.click('[data-add-kind=text]');
    allowed = '/live/words/propose';
    await page.fill('[name=AddText]', 'please fail now');
    await page.click('[data-add-go]');
    await page.waitForSelector('[data-add-error]:not([hidden])', { timeout: 25000 });
    allowed = null;
    await page.goto(`${deck}/Word`);
    await page.fill('[name=Meaning]', 'der Wald');
    await page.click('[data-word-fill]');
    await page.waitForFunction(() => document.querySelector('[name=Term]').value === 'el bosque');
    await page.goto(`${base}/Words?q=hola`);
    await page.locator('.ml-word__text').first().click();
    await page.waitForURL(/Words\/\d+/);
    await page.click('[data-explain]');
    await page.waitForFunction(() => document.querySelector('[data-explain-text]').children.length === 2);
    await page.click('[data-mark=favorite]');
    await shot(page, 'word', 'word');
    await page.goto(`${base}/Talk`);
    await page.click('.ml-scene[value=cafe]');
    await page.waitForURL(/Talk\/\d+/);
    const talk = page.url();
    await page.fill('[data-talk-say] textarea', 'Yo querer un café');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.ml-msg__fix');
    await page.locator('.ml-msg__tools .ml-chip').first().click();
    await shot(page, 'talk', 'talk');

    step('all exercises, cards');
    if (docs) { await past(page, 27); }
    // which exercise a word gets is a matter of chance: rounds until each kind was there
    const all = {};
    const kinds = ['type', 'order', 'gap', 'choose', 'listen', 'cloze'];
    for (let i = 0; i < 8 && !kinds.every(k => all[k]); i++) { Object.assign(all, await learn(page, { address: '/Learn?source=more', strength: i % 2 ? 1 : 2, pictures: `round${i}` })); }
    ok(kinds.every(k => all[k]), `every kind of exercise comes: ${Object.keys(all)}`);
    await page.goto(`${base}/Account/Languages`);
    await page.locator('a[href*="Languages/Edit"]').first().click();
    await page.locator('input[name=Mode][value=Cards]').check({ force: true });
    await page.click('button[type=submit].mat-btn--primary');
    const cards = await learn(page, { address: '/Learn?source=more', pictures: 'cards' });
    ok(cards.card > 0 && !cards.type, `cards: ${JSON.stringify(cards)}`);
    await page.goto(`${base}/Account/Languages`);
    await page.locator('a[href*="Languages/Edit"]').first().click();
    await page.locator('input[name=Mode][value=Mixed]').check({ force: true });
    await page.click('button[type=submit].mat-btn--primary');

    step('every page: desktop, phone, dark');
    const state = await context.storageState();
    const pages = { today: '/Today', topics: '/Topics', topic: '/Decks/1', decks: '/Decks', words: '/Words', scenes: '/Talk', progress: '/Progress', about: '/About', account: '/Account', data: '/Account/Data', users: '/Admin/Users', ai: '/Admin/Ai', runs: '/Admin/Ai/Runs', connections: '/Admin/Connections', system: '/Admin/System' };
    const look = async (options, prefix, list, pictures) => {
      const { context: own, page: p } = await open(browser, { storageState: state, ...options });
      for (const [name, address] of Object.entries(list)) { await p.goto(base + address); await wide(p); await shot(p, `${prefix}-${name}`, pictures[name]); }
      return { own, p };
    };
    const small = { viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true, deviceScaleFactor: docs ? 2 : 1 };
    const looks = await Promise.all([
      look({}, 'd', pages, { today: 'today', topics: 'topics', progress: 'progress' }),
      look(small, 'p', { ...pages, add: `${deck.replace(base, '')}/Add`, talk: talk.replace(base, '') }, { today: 'phone-today' }),
      look({ ...small, colorScheme: 'dark' }, 'k', { today: '/Today', topics: '/Topics', progress: '/Progress', talk: talk.replace(base, '') }, { today: 'phone-dark' }),
      look({ viewport: { width: 820, height: 1100 }, colorScheme: 'dark' }, 't', { today: '/Today', topic: '/Decks/1', word: '/Words/1' }, {}),
    ]);
    await learn(looks[1].p, { address: '/Learn?source=more', strength: 2, pictures: 'phone' });
    await Promise.all(looks.map(l => l.own.close()));

    step('offline: a round without a network, sent later');
    await page.goto(`${base}/Today`);
    await page.evaluate(() => navigator.serviceWorker.ready.then(() => null));
    await page.reload();
    await page.goto(`${base}/Learn?source=more`);
    await page.waitForSelector('.ml-ex');
    await page.goto(`${base}/Today`);
    allowed = '/';
    await context.setOffline(true);
    await page.goto(`${base}/Learn?source=more`);
    await page.waitForSelector('.ml-ex');
    ok(!(await page.locator('.ml-ex--done').count()), 'the trainer has words without a network');
    for (let i = 0; i < 80 && !(await page.locator('.ml-ex--done').count()); i++) {
      if (await page.locator('.ml-ex--intro').count()) { await page.click('.ml-learn__foot .mat-btn--primary'); continue; }
      if (await page.locator('.ml-options').count()) { await page.locator('.ml-option').first().click(); } else if (await page.locator('.ml-type').count()) { await page.fill('.ml-type', 'x'); await page.keyboard.press('Enter'); } else { await page.click('.ml-learn__foot .mat-btn--ghost'); }
      const mine = page.locator('.ml-learn__foot .mat-btn--ghost', { hasText: 'War richtig gemeint' });
      if (await mine.count()) { await mine.click(); } else { await page.locator('.ml-learn__foot .mat-btn--primary').click(); }
    }
    await shot(page, 'offline-done');
    const kept = await page.evaluate(() => JSON.parse(localStorage.getItem(Object.keys(localStorage).find(k => k.endsWith(':outbox'))) || '[]').length);
    ok(kept > 0, `the answers wait on the device (${kept})`);
    await page.goto(`${base}/Admin/System`).catch(() => null);
    await shot(page, 'offline-page');
    ok(/Netz|offline/i.test(await page.locator('body').innerText()), 'the offline page answers for a page that is not kept');
    await context.setOffline(false);
    // the offline page goes on by itself once the network is back
    await page.waitForSelector('#mat-nav', { timeout: 9000 });
    allowed = null;
    await page.goto(`${base}/Today`);
    await page.waitForFunction(() => JSON.parse(localStorage.getItem(Object.keys(localStorage).find(k => k.endsWith(':outbox'))) || '[]').length === 0);

    step('English, sign out');
    const english = await open(browser, { locale: 'en-GB' });
    await english.page.goto(base);
    ok(/learn/i.test(await english.page.locator('main, body').first().innerText()), 'the landing page speaks English');
    await english.page.goto(`${base}/Today`);
    ok(/Account\/Login/.test(english.page.url()), 'a stranger is asked to sign in');
    await english.context.close();
    await context.close();
  } catch (error) {
    problems.push(`stopped: ${error.message.split('\n').slice(0, 4).join(' ')} ${(error.stack.match(/flow\.js:\d+/) || [''])[0]}`);
  } finally {
    await browser.close();
  }

  const unique = [...new Set(problems)];
  console.log(unique.length ? `\n${unique.length} problem(s):\n${unique.join('\n')}` : `\nok, ${checks} checks`);
  process.exitCode = unique.length ? 1 : 0;
})();
