# The built-in vocabulary

`src/MatLan/Resources/Vocabulary/topics.json` names the topics, `<topic>.tsv` holds the words of one (UTF-8, tabs, LF). One line is one word in five languages, so every
language can be learned from every other one. Check with `node tools/vocabulary-check.mjs [topic …]`.

Columns: `key pos de en es fr it de_ex en_ex es_ex fr_ex it_ex`

- **key**: a short English id in kebab-case, unique over all topics (`bank-money`, `bank-river`). It never changes once published: the progress of the learners hangs on it.
- **pos**: `noun`, `verb`, `adj`, `adv`, `num`, `phrase` or `word` (question words, pronouns, prepositions, conjunctions).
- **The word**: what a course book would list.
  - Nouns with the definite article in de, es, fr, it (`der Hund`, `el perro`, `le chien`, `il cane`); with an elided article the gender behind it (`l'eau (f)`,
    `l'acqua (f)`). Plural-only words with the plural article. Spanish `el agua` is `el agua (f)`. English nouns without an article.
  - Verbs in the infinitive, English with `to` (`to go`). Reflexive verbs in their dictionary form (`sich freuen`, `levantarse`, `se lever`, `alzarsi`).
  - Adjectives in the masculine singular.
  - At most one alternative, behind ` / `, only when it is really as common (`die Tomate / der Paradeiser` is not). No explanations in brackets apart from the gender.
  - Neutral, current standard language: British English, European Spanish, French of France.
- **The sentence** (`*_ex`): short (4 to 10 words), natural, the same meaning in all five languages, at the level of the topic. The word stands in it in the form the sentence needs
  and is marked once with `*…*` **without its article** (`Ich trinke *Wasser*.`, `Bebo *agua*.`). The marked part must be the word itself (inflected), because the app turns it into a gap
  to fill in: the rest of the sentence should make it guessable. Separable verbs: choose a sentence where the verb stays in one piece (`Ich muss früh *aufstehen*.`), the same for
  reflexive verbs: mark only the verb. French punctuation with a normal space before `? !`.
- No word twice over all topics, nothing offensive, no brands, no real people.
