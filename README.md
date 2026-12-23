<div align="center">

<img src="docs/logo/matlan-mark.svg" width="96" alt="MatLan" />

# MatLan

**Sprachen lernen, jeden Tag ein bisschen – im Browser und auf dem Smartphone, selbst gehostet. MatLan fragt jedes Wort dann ab, wenn du es gerade vergessen würdest.**

Ein App-Container und PostgreSQL. Port **8070**.

</div>

![Heute: das Tagesziel, die Serie und was als Nächstes kommt](docs/images/today.png)

---

## Auf einen Blick

**Lernen**
- Ein Knopf: **Lernen**. MatLan stellt die Runde zusammen – was heute fällig ist und einige neue Wörter – bis das **Tagesziel** erreicht ist
- **Wiederholung zur richtigen Zeit** mit dem offenen Verfahren FSRS: Was sitzt, kommt nach Wochen wieder; was wackelt, morgen
- Die **Übung passt zum Wort**: kennenlernen, auswählen, hören, Buchstaben ordnen, Lücke im Satz, schreiben. Oder klassische **Karteikarten** zum Umdrehen
- Verzeiht Tippfehler, fehlende Akzente und Artikel und zeigt, was genau anders war; ein vergessenes Wort kommt in derselben Runde wieder
- **Vorlesen** mit den Stimmen des Geräts, Bedienung mit Tastatur oder Daumen
- **Gezielt üben**: Schwieriges, Favoriten, ein Thema oder eine Liste

**Wortschatz**
- **40 Themen mit 804 Wörtern** von A1 bis B1, jedes mit Beispielsatz, in Deutsch, Englisch, Spanisch, Französisch und Italienisch – jede dieser Sprachen lässt sich aus jeder anderen lernen
- 20 weitere Sprachen mit eigenen Listen
- **Eigene Listen**: Wörter eintippen, aus Excel, Anki oder Quizlet einfügen oder als Datei laden; Export als CSV
- **Listen teilen** per Link oder QR-Code: Wer ihn öffnet, sieht die Wörter ohne Konto und übernimmt sie mit einem Klick

**KI** (optional)
- Eine Liste aus einem **Foto** der Buchseite, aus einem **Thema** („Camping mit Kindern“) oder aus einem **Text** – du wählst, welche Wörter bleiben
- **Ausfüllen**: Aus einem Wort werden Übersetzung und Beispielsatz
- **Erklären**: eine kurze Erklärung und eine Eselsbrücke
- **Gespräche** in zehn Szenen vom Café bis zum Vorstellungsgespräch: Fehler werden verbessert, neue Wörter wandern mit einem Klick in eine Liste

**Fortschritt**
- Serie, gelernte Wörter, Trefferquote und Lernzeit, das Jahr als Kalender, wie gut die Wörter sitzen und was in den nächsten Tagen fällig wird

**Oberfläche, PWA / Offline**
- **PWA**: installierbar; die nächsten Runden lernst du auch **ohne Netz**, die Antworten werden nachgereicht
- **Deutsch und Englisch**, **hell / dunkel**, Smartphone, Tablet und Desktop; Design von [MatDesign](https://github.com/Real-TTX/MatDesign) (MatUi, Optik *airy*)
- **Deine Daten (DSGVO)**: alles als JSON herunterladen, Konto endgültig löschen

## Screenshots

| Eine Übung | Die Themen |
|---|---|
| ![Ein Wort schreiben, mit Beispielsatz](docs/images/learn.png) | ![Die Themen von A1 bis B1](docs/images/topics.png) |

| Wörter hinzufügen | Ein Gespräch |
|---|---|
| ![Der Vorschlag der KI zum Thema Camping](docs/images/add.png) | ![Ein Gespräch im Café mit einer Verbesserung](docs/images/talk.png) |

| Ein Wort | Fortschritt |
|---|---|
| ![Ein Wort mit Satz, Stärke und Erklärung](docs/images/word.png) | ![Fortschritt mit Kalender und Verteilung](docs/images/progress.png) |

| Heute am Smartphone | Eine Übung am Smartphone | Dunkel |
|---|---|---|
| <img src="docs/images/phone-today.png" width="240" alt="Heute auf dem Smartphone"> | <img src="docs/images/phone-learn.png" width="240" alt="Eine Übung auf dem Smartphone"> | <img src="docs/images/phone-dark.png" width="240" alt="Heute im dunklen Design"> |

## Installation

```bash
docker compose up -d                                       # Release (Branch main, Image :latest)
docker compose -f docker-compose.dev.yml up -d             # Development (Branch dev, Image :nightly) mit pgAdmin auf 8071
docker compose -f docker-compose.local.yml up -d --build   # lokal aus dem Quellcode, mit pgAdmin (8071) und Postgres auf 8072
```

Dann **http://localhost:8070** öffnen und registrieren – das erste Konto ist Administrator. Danach ist die Registrierung **geschlossen**: weitere Konten legt ein Administrator an (*Administration → Benutzer*), oder er öffnet die Registrierung (*Administration → System*).

| Datei | Branch | Image | Dienste |
|---|---|---|---|
| `docker-compose.yml` | main | `ghcr.io/real-ttx/matlan:latest` | web, db |
| `docker-compose.dev.yml` | dev | `ghcr.io/real-ttx/matlan:nightly` | web, db, pgadmin |
| `docker-compose.local.yml` | – | lokal gebaut (`matlan:local`) | web, db, pgadmin |

Die Compose-Dateien brauchen **keine** Variablen. Volumes je Stack: `web-data` (Schlüssel der Sitzungen, verschlüsselte KI-Schlüssel) und `db-data` (PostgreSQL 17). Für den Betrieb im Internet das Datenbank-Passwort ändern und einen TLS-Proxy davorsetzen, der `X-Forwarded-For` / `-Proto` setzt. Die Installation als App und das Lernen ohne Netz brauchen **HTTPS** (oder localhost).

### KI einrichten

*Administration → KI → Profile*: beliebig viele Verbindungen, genau eine ist aktiv.

- **API (OpenAI-kompatibel)**: OpenAI, Mistral (EU), OpenRouter, DeepSeek oder ein eigener Server – Vorlage wählen, Schlüssel eintragen, „Modelle laden“. Für **Listen aus Fotos** braucht es ein Modell, das Bilder sieht.
- **ChatGPT-Konto**: Anmeldung per Code (Adresse öffnen, anmelden, Code eingeben).
- Ohne eigenes Profil nutzt MatLan **MatAi**, falls verbunden.

Schlüssel und Anmeldungen liegen nur verschlüsselt im Datenvolume. Je Person und Tag/Monat, für alle im Monat und je Adresse und Minute gelten Grenzen. Bei Anbietern außerhalb der EU gehört die Übermittlung in die Datenschutzerklärung.

### Einstellungen (Umgebung)

Keine davon ist nötig. Mattiverse setzt sie, wenn es MatLan installiert.

| Variable | Bedeutung |
|---|---|
| `ConnectionStrings__Default` | Verbindung zu PostgreSQL (Standard: `Host=db;Database=matlan;Username=matlan;Password=matlan`) |
| `MATLAN_ADMIN_PASSWORD` | Installation ohne Einrichten: legt beim ersten Start den Administrator `admin@matlan.local` mit diesem Passwort an |
| `MATLAN_AI_OPERATOR` | Vorgabe des Betreibers an die KI |
| `MATLAN_TRUSTED_PROXIES` | Adressen oder Netze des Reverse-Proxys, dessen `X-Forwarded-*` gelten (Standard: dieser Rechner und private Netze, ohne Host) |
| `MAT_API_KEY` | Schlüssel für die Plattform-API `/api/*` (Header `X-Api-Key`) |
| `MAT_PUBLIC_URL` | öffentliche Adresse für geteilte Links; solange gesetzt, steht sie auf *Administration → System* fest |
| `MAT_INTERNAL_URL`, `MAT_FRAME_ANCESTORS` | interne Adresse; Adressen, die MatLan in einem Frame zeigen dürfen (Mattiverse) |
| `MATIDENTITY_AUTHORITY`, `MATIDENTITY_CLIENT_ID`, `MATIDENTITY_CLIENT_SECRET`, `MATIDENTITY_INTERNAL_URL` | Anmeldung über MatIdentity |
| `MATAI_URL`, `MATAI_KEY`, `MATAI_MODEL` | die KI über MatAi, wenn kein eigenes Profil aktiv ist |

## Plattform (Mattiverse, MatIdentity, MatAi)

MatLan erfüllt den Plattform-Vertrag 2 der Mat-Apps ([MatDesign `docs/PLATFORM.md`](https://github.com/Real-TTX/MatDesign/blob/main/docs/PLATFORM.md)).

| Endpunkt | Inhalt | Zugriff |
|---|---|---|
| `GET /api`, `GET /api/health` | Beschreibung der App; `ok` / `degraded` / `down` | anonym |
| `GET /api/state[/{key}]` | Benutzer, in 7 Tagen gelernt, Sprachen, eigene Listen, gelernte Wörter, Antworten in 7 Tagen, KI-Läufe, Registrierung | Schlüssel oder Token |
| `GET`/`PUT /api/configure` | Registrierung offen, öffentliche Adresse | Schlüssel oder Token |
| `POST /api/actions/cleanUp` | beendete Sitzungen und Gelöschtes endgültig entfernen | Schlüssel oder Token |
| `GET /api/connections` | dasselbe wie die Seite *Verbindungen* | Schlüssel oder Token |

**Was MatLan nutzt**, beides optional: `identity.oidc` (Anmeldung über **MatIdentity**) und `ai.openai` (die KI über **MatAi**). **Was MatLan einem Home-Screen hinzufügt**: das Symbol **MatLan** mit *Lernen*, *Themen* und *Neue Liste*; für Administratoren die Widgets **Lernen** und **Aktive Benutzer**.

## Entwicklung

- .NET 10, ASP.NET Core **Razor Pages**, EF Core + **PostgreSQL**, MatUi (kopiert nach `wwwroot/matui`), eigenes JavaScript als ES-Module ohne Build-Schritt
- Der Wortschatz liegt als Text im Repo (`src/MatLan/Resources/Vocabulary/*.tsv`, eine Zeile je Wort in fünf Sprachen): Regeln in [tools/VOCABULARY.md](tools/VOCABULARY.md), Prüfung mit `node tools/vocabulary-check.mjs`. Verbesserungen erreichen beim nächsten Start alle, ohne dass jemand Fortschritt verliert
- `dotnet build MatLan.slnx`, `dotnet test` – mit `MATLAN_TEST_DB` (z. B. `Host=localhost;Port=8072;Username=matlan;Password=matlan;Database=postgres`) laufen auch die Datenbank-Tests
- `node --test "tests/js/*.test.mjs"` – die Regeln des Trainers (Node 22+, ohne Pakete)
- `node tests/e2e/flow.js <adresse> <ordner>` – der Ablauf im Browser gegen eine App mit leerer Datenbank, die KI spielt `tests/e2e/fake-ai.mjs`; mit `--docs` entstehen die Bilder dieser Seite
- `./scripts/redeploy.ps1` baut den Container neu und startet den lokalen Stack (`-Clean` = leere Datenbank)
- Mehr zur Architektur in [CLAUDE.md](CLAUDE.md)

| Branch | Version | Image-Tags |
|---|---|---|
| `main` | `0.1.<build>-<datum>` | `<version>`, `latest`, `release` |
| `dev` | `nightly-<build>-<datum>` | `<version>`, `nightly` |

## Logo

| Favicon (16–32 px) | App-Icon | Maskable (PWA) | Logo hell | Logo dunkel | Einfarbig |
|---|---|---|---|---|---|
| <img src="docs/logo/matlan-favicon.svg" width="32"> | <img src="docs/logo/matlan-mark.svg" width="64"> | <img src="docs/logo/matlan-maskable.svg" width="64"> | <img src="docs/logo/matlan-logo.svg" width="200"> | <img src="docs/logo/matlan-logo-dark.svg" width="200"> | <img src="docs/logo/matlan-mono.svg" width="64"> |

Zwei Sprechblasen im Gespräch auf **Grün #418251**; Links im dunklen Design #93D3A3.
