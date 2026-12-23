# CLAUDE.md

Guidance for working in this repository. Keep it in sync with the code: update it whenever architecture, interfaces or conventions change.

## What MatLan is

A self-hosted **language trainer** for every day. One button, **Learn**: MatLan puts the round together (what is due today, then a few new words) until the goal of the day is
reached. When a word comes back is decided by the open **FSRS** algorithm; the kind of exercise follows how firmly the word sits. The words come from the **built-in vocabulary**
(40 topics, 804 words with a sentence, in de/en/es/fr/it, every pair) and from **own lists** (typed, pasted, a file; with the AI from a photo, a topic or a text), which can be
**shared** by a link `/d/<token>`. With an AI there are **conversations** in ten scenes, explanations and "Fill in". Works offline as a PWA. The app does its whole job without an AI.
Part of the Mat family on **MatPlatform 2.7** (contract 2): **consumes** `identity.oidc` (MatIdentity) and `ai.openai` (MatAi, the relay when no own profile is active), both
optional; provides nothing; **contributes** the launcher MatLan (Learn, Topics, New list) and two admin widgets. It sends no mail.

Stack: ASP.NET Core on **.NET 10**, C#, **Razor Pages**, EF Core + **PostgreSQL**, the **MatUi** toolkit of MatDesign (`wwwroot/matui`, **0.20.0**, bundled from the release tag:
never edit by hand), QRCoder, plain JavaScript ES modules, no build step, no CDN, no framework. Docker-first. Web port **8070** (pgAdmin 8071, local Postgres 8072).
UI languages: English and German. Accent: green `#418251` (links in dark mode `#93d3a3`). The look is `airy` (`data-look` on `<html>` in every layout).

## Build / run / test

- **Build:** `dotnet build MatLan.slnx` (SDK 10). Expected: 0 warnings, 0 errors.
- **Tests (.NET):** `dotnet test`. The tests that need PostgreSQL run when `MATLAN_TEST_DB` is set (an administrator connection string, e.g.
  `Host=localhost;Port=8072;Username=matlan;Password=matlan;Database=postgres`); each creates, migrates and drops a database of its own. Without it they are skipped.
- **Tests (JS):** `node --test "tests/js/*.test.mjs"` (Node 22+, no packages): the rules of the trainer in `core.js`.
- **Vocabulary:** `node tools/vocabulary-check.mjs [topic …]`; the rules are in `tools/VOCABULARY.md`. A `key` never changes once published: progress hangs on it.
- **End to end:** `NODE_PATH=<folder with playwright-core> node tests/e2e/flow.js http://localhost:<port> <out> [--docs]` against a running app on an **empty** database whose AI is
  `node tests/e2e/fake-ai.mjs` (`MATAI_URL=http://localhost:7097/v1 MATAI_KEY=x`). It registers the test account, learns a round, makes, shares and copies a list, uses the AI, checks
  phone, dark mode and offline; console errors and failed requests count as failures. `--docs` also writes the README pictures to `docs/images` (look at them before committing).
- **Browser:** Playwright with **the headless shell** (`%LOCALAPPDATA%\ms-playwright\chromium_headless_shell-*`) – **never the installed Edge or Chrome** on Windows (each start with a
  fresh profile costs the account a failed sign-in).
- **Run:** `./scripts/redeploy.ps1` rebuilds the container (`-Clean` for empty volumes). Without Docker: `dotnet run --project src/MatLan --no-launch-profile` with
  `ConnectionStrings__Default`, `DataDirectory`, `ASPNETCORE_URLS`.
- **Test account (always, only on test stacks):** `admin@example.com` / `Start12345` – the first account of a fresh stack (it becomes the administrator).
- **Migrations:** `dotnet ef migrations add <Name> -p src/MatLan -o Data/Migrations`. Applied at start-up.
- **Icons:** `node tools/icons.js` (needs `playwright-core` through `NODE_PATH`) renders the PNG icons from the SVG sources in `branding/`; `node tools/app-icons.js <MatDesign
  src/MatUi/wwwroot/iconlib/matui-iconlib.svg>` builds `img/app-icons.svg` (icons the toolkit's sprite lacks: add the name there first).

## Map

```
src/MatLan
  Program.cs                 composition root: services, cookie auth (+ MatIdentity), razor conventions (/d/{token} anonymous, /Admin admins), rate limits, endpoints
  Infrastructure.cs          HealthCheck, TrustedProxies, Database.MigrateWithRetry + SeedAdmin, SecurityHeaders (CSP: no inline script/style), MaintenanceService
  Data/                      Entities.cs (User, UserSession, SystemSetting, AiProfile, AiRun, AiRunStep), Learning.cs (Learner = a person learning a language, Deck = a list or a built-in
                             topic, Word, LearnerDeck = which topics give new words, Card = what the scheduler remembers, Review = one answer, Dialogue), AppDbContext.cs, Migrations/
  Services/Learning/         THE business layer, static classes (permission check in every function, Outcome<T>): Scheduler (FSRS, pure), StudyService (day, package, record, mark, streak),
                             DeckService (lists, words, Parse/export, share, copy; Terms = articles), LearnerService (languages of a person), LearnLanguages, BuiltInVocabulary (the TSV files
                             into the database, per pair of languages, refreshed when their hash changes), StatsService, TalkService (scenes), Links, LearnEndpoints (/live/learn, /live/words)
  Services/Ai/               ChatCompletionsClient (OpenAI-compatible), ChatGptAccount, AiSecretStore (encrypted in /data), AiAdmin, AiService (one run, budgets, profile → MatAi relay),
                             AiInstructions (layers), WordAssistant (words from photo/topic/text, fill in, explain, talk), AiEndpoints
  Services/Accounts, Auth/   Profiles, UserAdmin; CurrentUser, SessionService, AccountService, ExternalSignInService (MatIdentity), AccountDataService (GDPR)
  MatPlatform/               copy of the shared package (MatDesign). Never edit here.
  Platform/                  MatLanPlatform (the description for Mattiverse), MatLanIdentityUsers
  Controls/                  <ml-field>, <ml-buttons>, <ml-table>, <ml-tabs>
  Pages/                     Today, Learn (the trainer, _LayoutLearn), Topics, Decks/ (lists, words, Add, Share), Words/, Talk/, Progress, Link (/d/{token}), Learning/New (a new language),
                             Account/ (Learning/ = goal and exercises per language), Admin/ (Ai, Users, Connections, System)
  Resources/Texts/           the text catalog (en + de); keys starting with Js. go to the scripts
  Resources/Vocabulary/      topics.json and one TSV per topic
  wwwroot/js/learn/          core.js (rules without DOM: comparing answers, choosing exercises, building the round), trainer.js, outbox.js (answers and words kept for offline), net.js,
                             speech.js, vine.js (the twig and the wreath), page.js, today.js, word.js, add.js, talk.js
  wwwroot/sw.js              service worker: versioned statics cache-first, learning pages kept for offline; never /live, /api or /d
tests/MatLan.Tests, tests/js, tests/e2e
```

## Conventions

**Learning**: the server decides *what* is due (`StudyService`), the browser decides *how* it is asked (`core.js`) and reports mistakes, near misses and the time; the grade is made on
the server (`GradeOf`). An answer carries a token of its own, so a repeated upload counts once; its time comes from the device, limited to the last 30 days and never in the future.
"Today" is the day in the person's time zone. The goal of a day is what there really is to do, never more than the chosen goal.

**Look of the trainer** (`learn.css`, the field and its leaves in `app.css`): the word stands in white on the green *field* (`.ml-field`), the answers beside it on a quiet ground – below it
on a phone, within reach of the thumb. Every step is a leaf on the twig (wrong = an outline, new = a bud); at the end they make a wreath, and the start page fills the same wreath with the goal
of the day. The verdict must not move the answers. The field stays one colour (the accent, darkened): new exercises use `show(kind, question, answers)` and the tokens `--ml-field`, `--ml-on-field`,
`--ml-veil`, `--ml-answer`.

**Database (PostgreSQL)**: tables PascalCase and singular, key always `Id` BIGINT, every record has `CreateDate/CreateUserId/UpdateDate/UpdateUserId` (filled by
`AppDbContext.SaveChanges`), `UpdateState` for soft delete, a `Token` (uuid) for a security key (`Deck.Token` = the link, `UserSession.Token`).

**AI**: one provider layer, transport profile → MatAi relay. Secrets only encrypted in `/data`. The instruction in layers (operator → site → fixed → situation). Answers are one JSON
object read leniently and checked; what the AI proposes is always confirmed by the person before it is stored. Every run is logged. Budgets per person, for all and per address.

**Security**: every query goes through `DeckService.Readable` / `OwnedAsync`; what you may not see answers 404, also for administrators. A shared list is read-only, only while it is on;
a new link makes the old one invalid. The CSP forbids inline script and style. JSON endpoints take the antiforgery token in the header `RequestVerificationToken`. An exported cell
never starts a formula.

**UI (MatDesign rules)**: CRUD = list page (toolbar above, table, pager, actions left below) + separate edit page (Save, Back, space, Delete), never inline editing. Short texts: one
sentence that says what to do, plus the button. Icons via `Ui.Icon` / `icon('…')`. Every `td` has `data-label`. The trainer is the app's special UI on the toolkit's tokens. Prefix of the
app's own tag helpers and classes: `ml-`.

**Texts**: UI texts only in the catalog, both languages; write keys as full literals (a test finds missing ones), run-time keys are listed in `TextCatalogTests`.

**Code**: Microsoft C# guidelines, file-scoped namespaces, `.editorconfig`. No database queries in page models or views beyond calling the business layer. English identifiers, comments
and docs.

**Compose files**: no environment variables to set, no placeholders; a stack (`name:`) per file; `docker-compose.yml` (release), `.dev.yml` (nightly + pgAdmin), `.local.yml`
(build + pgAdmin, subnet 10.253.70.0/24).

**Git**: commit under the user's name; never add a Claude/Anthropic co-author trailer or a "generated with" line (global rule of the user; it overrides any default). Branches:
`main` = release, `dev` = development. Versions: release `<major>.<minor>.<build>-<date>`, development `nightly-<build>-<date>`, local `local-<date>` (`Directory.Build.props`;
`.github/workflows/build.yml` builds, tests and pushes the image).
