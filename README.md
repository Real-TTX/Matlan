<div align="center">

<img src="branding/icon.svg" width="96" alt="Matlan" />

# Matlan

**A vocabulary trainer for the browser – short courses, focused reviews.**

Dictionaries per language pair, courses that mix new and difficult words, favorites and a
daily streak. One container, SQLite, no cloud.

</div>

![Dashboard with streak, favorites, the active course and hard words](docs/images/dashboard.png)

## At a glance

- **Courses** of a configurable size: new words plus the ones you keep getting wrong
- Wrong answers come back **once more at the end** of the same course
- **Favorites** with their own short practice set
- **Streak**, completed courses and words that need focus on the dashboard
- Several **dictionaries** (e.g. English → German, Spanish → German), one of them active
- Add single words, **import files** with a field mapping or pull a **FreeDict** source
- Users with roles (admin / learner), native and learning language per user

## Screenshots

### Learning

| Question | Answer checked |
|---|---|
| ![A word in a running course](docs/images/course.png) | ![The checked answer with the next word button](docs/images/course-feedback.png) |

Every word shows its description and when it was last practised. Star a word to add it to the
favorites.

### Dictionaries and settings

| Dictionaries | Learning settings |
|---|---|
| ![Available dictionaries and word management](docs/images/dictionaries.png) | ![Course size, new words per course and review focus](docs/images/settings.png) |

## Quick start

```bash
docker compose up -d --build
```

Matlan listens on port `8070`. On the first start it asks for an administrator account. Data
lives in `./data` (SQLite plus JSON snapshots), starter dictionaries in `./template`.
