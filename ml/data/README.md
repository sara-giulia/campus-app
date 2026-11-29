# CampusMarket ML data

**Synthetic data, generated.** `listings.csv` is produced by
`ml/CampusMarket.ML.DatasetGenerator`. It contains no real users, no real
listings and no personal data: every title, description, phone number and
contact is fabricated. The dataset exists so the AI module can be trained and
evaluated reproducibly without touching real accounts.

## Files

- `catalog/*.json` — the source of truth for dataset v2: one file per category
  (`textbook.json`, `notes.json`, `electronics.json`, `labequipment.json`,
  `other.json`), with 300+ item types in total. Each item has:
  - `id` — a unique kebab-case slug the generator writes to the CSV as
    `TemplateId` (e.g. `tb-analiza-mate-y1`, `elec-laptop-thinkpad`).
  - `titles` — 8+ natural Romanian titles.
  - `descriptions` — 8+ Romanian descriptions, short and long, formal and
    casual student style.
  - `priceMin` / `priceMax` — realistic price range in lei.
- `listings.csv` — UTF-8 (no BOM), LF line endings, standard CSV quoting:
  text fields are wrapped in `"…"` and an embedded `"` is escaped as `""`.
- `messages.csv` — the chat messages of the message spam model, also generated
  (`MessageGenerator.cs` and `MessageTemplates.cs`, its own `Random(2028)`, so
  `listings.csv` does not change): 5000 rows, 750 spam, columns `Text,IsSpam,TemplateId`.
  76 templates (47 normal kinds of messages, 29 spam patterns), each with a few phrasings
  and slots (item, price, place, phone, link…), plus the noise of real chat (no
  diacritics, lower case, short forms, typos, emoji). Phone numbers, WhatsApp and
  e-mail addresses are in normal messages on purpose. See `docs/ml/message-spam.md`.
- `photos/` and `photos.csv` — 116 photos for the evaluation of the category from a photo
  (`docs/ml/photo-category.md`), from Wikimedia Commons, each with a free license (CC0, CC BY,
  CC BY-SA or public domain), made smaller to at most 480 px. `photos.csv`: `file,category,split,item,source,author,license`;
  `source` is the Commons page of the original, which keeps its author and license (the CC BY-SA
  ones stay under the same license). `split` is `dev` (60, to choose the minimum confidence) or
  `test` (56), by `item`. Real photos of objects, no people's data.
- `photo-prompts.json` — the short English texts that describe each category for CLIP
  ("a laptop", "a lab coat"...), written from `catalog/`; their vectors are in
  `ml/models/photo-category-prompts.json`.
- `messages-external.csv` — 70 chat messages written by hand (45 normal, 25 spam),
  not made by the generator, columns `Text,IsSpam,Note`; only for evaluation.
- `feedback.csv` — optional, not committed: real sales exported from `GET /api/v1/admin/ml/price-feedback` (same columns, `TemplateId = feedback`), used only to evaluate the price model; see `docs/ml/price.md`, "Feedback loop data".

## CSV columns

| # | Column | Type | Notes |
|---|---|---|---|
| 0 | `Title` | string | 3–100 chars (`Listing.MaxTitleLength`) |
| 1 | `Description` | string | empty in ~12% of rows, otherwise ≤ 1000 chars |
| 2 | `Category` | enum | `Textbook`, `Notes`, `Electronics`, `LabEquipment`, `Other` |
| 3 | `Condition` | enum | `New`, `Good`, `Worn` |
| 4 | `Price` | int | whole lei, always `> 0` |
| 5 | `IsSpam` | bool | `true` / `false` |
| 6 | `TemplateId` | string | item-type id from the catalog, or `spam-generic` for loud spam |

`TemplateId` is the **last** column so column indexes 0–5 (the ones consumed
by `ListingRow` in the trainer and by the API models) do not shift.

## How dataset v2 is generated

- About **5000 rows**, seed `new Random(2026)` (`// NOSONAR`: fixed on
  purpose, reproducible dataset, not used for security), so every run
  produces the same bytes.
- Rows are drawn from the catalog uniformly across all 300+ item types.
  Price = `priceMin..priceMax` × condition multiplier (`New` 1.0, `Good` 0.7,
  `Worn` 0.45) × ±20% noise.
- **Variation layer** (applied to titles and descriptions):
  - stripped diacritics in ~55% of rows,
  - swap-letter typos (~18%),
  - student abbreviations (~35%): `vand`, `neg.`, `pt`, `stare f buna`,
    `sem`, `ed.`, `vol.`,
  - randomized capitalization or ALL CAPS,
  - emojis occasionally pasted in the title or description (~12%),
  - empty description (~12%) or stretched to a long paragraph (~8%).
- **Label noise:** ~3% of non-spam rows carry the **wrong category** (seller
  picked the wrong dropdown).
- **Spam** (10%, `IsSpam = true`):
  - two thirds are loud and generic: ALL-CAPS titles ("CASTIGA 500 LEI PE
    ZI!!!"), WhatsApp / Telegram / link-in-bio hooks, absurd prices (1 leu
    or 50000–100000 lei); `Category = Other`, `TemplateId = spam-generic`.
  - one third are **disguised**: a normal-looking title in a real category,
    realistic price, the scam hint only in the description.
- About **6% of normal listings** carry a single spam-adjacent word
  (`urgent`, `promotie`, `rapid`, …) without being spam, so the classifier
  has to look at the whole context, not a single keyword.

All phone numbers are obviously fake and no real names, links or brands of
real people appear.

## Regenerate

From the repository root:

```
dotnet run --project ml/CampusMarket.ML.DatasetGenerator
```

The command rewrites `ml/data/listings.csv` and prints the row count, the
number of item types per `Category`, the rows per `Category` and `Condition`,
the spam percentage, the min / avg / max price per `Category`, the distinct
`TemplateId` count, and 10 sample rows. Two runs produce identical bytes;
compare the printed SHA256 hashes to check.
