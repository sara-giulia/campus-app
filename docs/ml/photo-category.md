# Category from a photo — model card

When the seller picks the first photo in the "Publică un anunț" form, the API looks at it and suggests a
category with a confidence: "Din poză: Echipament de laborator (încredere 100%)" and a "Folosește" button.
It is only a suggestion, like the one from the title: the seller still picks the category. The photo is
not saved; it is sent once to `POST /api/v1/listings/category-suggestion/photo` and forgotten.

## What runs

- **Model:** [CLIP ViT-B/32](https://huggingface.co/openai/clip-vit-base-patch32) (OpenAI, MIT license), the
  ONNX export of [Xenova/clip-vit-base-patch32](https://huggingface.co/Xenova/clip-vit-base-patch32) at
  revision `6b7c523`, **only the image part, 8-bit weights** (`vision_model_int8.onnx`, 89 MB). It is used as
  it is: nothing is trained on our photos.
- **Zero-shot:** CLIP puts an image and a short text in the same space of 512 numbers. The 5 categories are
  described by 122 short English texts of the things sold in them, written from the item types of
  `ml/data/catalog` (`ml/data/photo-prompts.json`: "a laptop", "a lab coat", "handwritten notes", "a
  textbook", "a bicycle"...), each as `a photo of {text}.`.
- **The texts are turned into vectors once**, offline, with the text part of CLIP:
  `dotnet run --project ml/CampusMarket.ML.Training -- --photo-prompts` writes
  `ml/models/photo-category-prompts.json` (committed, 0.6 MB). So the API keeps only the image part in memory.
  The tokenizer is the `BpeTokenizer` of `Microsoft.ML.Tokenizers` with the model's `vocab.json` and
  `merges.txt`; its ids are checked against the reference tokenizer in ML.Tests, and the vectors made in
  C# are the same as the ones made in Python (largest difference 5e-7).
- **In the API** (`ClipPhotoCategorySuggester`, ONNX Runtime, one thread, one photo at a time):
  1. the photo is decoded with the same code as the uploads (`SkiaPhotoProcessor.DecodeUpright`: EXIF
     orientation applied, a JPEG opened at a fraction of its size, more than 40 MP refused);
  2. made 224 px on its shorter side, the middle 224 × 224 square kept, normalised as CLIP was trained;
  3. its vector is compared with the 122 text vectors (dot product × 100, softmax), and the probabilities of
     the texts of a category are added: that is the confidence of the category;
  4. under `Ml:PhotoCategory:MinConfidence` (**0.60**) the answer has `category: null`.

## How the model was chosen

Measured on the evaluation photos below, before anything was integrated. Image part only (the text part is
not in the API). Time: one photo, one core of a laptop, ONNX Runtime 1.31 in Python.

| Model (image part) | License | File | Extra memory | Time / photo | Accuracy dev | Accuracy test |
|---|---|---|---|---|---|---|
| **CLIP ViT-B/32 int8** | MIT | **89 MB** | **~100 MB** | **64 ms** | 0.85 | **0.96** |
| CLIP ViT-B/32 fp32 | MIT | 352 MB | ~355 MB | 84 ms | 0.85 | 0.96 |
| CLIP ViT-B/32 fp16 | MIT | 176 MB | ~360 MB | 77 ms | 0.85 | 0.96 |
| CLIP ViT-B/32 q4 | MIT | 64 MB | ~85 MB | 96 ms | 0.93 | 0.95 |
| CLIP ViT-B/16 int8 | MIT | 88 MB | ~120 MB | 181 ms | 0.90 | 0.95 |
| SigLIP base int8 | Apache 2.0 | 94 MB | ~135 MB | 138 ms | 0.93 | 0.96 |
| SigLIP base q4 | Apache 2.0 | 63 MB | ~100 MB | 309 ms | 0.93 | 0.93 |

- **CLIP ViT-B/32 int8** was chosen: the same accuracy on test as the best one, the fastest, and Render gives
  a tenth of a CPU (~10 times slower than here). fp32 and fp16 give exactly the same answers for 4 times the
  memory. SigLIP is 5 photos better on dev (out of 60) but twice as slow; with 116 photos that difference is
  within chance.
- **MobileCLIP** (Apple) was smaller and faster, but its weights have the Apple ML Research license (research
  only), so it was not measured. Larger models (ViT-L/14, 300+ MB in 8 bits) do not fit next to the rest.

## Evaluation

`ml/data/photos/` (`photos.csv`): **116 photos from Wikimedia Commons** with a free license (CC0, CC BY,
CC BY-SA, public domain; author, license and source page of each in `photos.csv`), made smaller (480 px).
They were looked at one by one and only the ones that look like a photo of an object for sale were kept
(no diagrams, no museum pieces, no people in front of the object). 17–26 per category. Split in **dev (60)**
and **test (56)** by item (the search words used to find them: "laptop computer", "lab coat"...), so no
item of the test part is in the dev part. Dev is used only to choose the minimum confidence; the texts were
written from the catalog before any photo was scored.

`PhotoCategoryEvaluationTests` (ML.Tests) scores every photo with the code of the API:

| | Dev (60) | Test (56) |
|---|---|---|
| Most frequent category (baseline) | 0.250 | 0.268 |
| **CLIP ViT-B/32 int8** | **0.850** | **0.982** |

Test, per category:

| Class | Support | Precision | Recall | F1 |
|---|---|---|---|---|
| Textbook | 9 | 1.000 | 1.000 | 1.000 |
| Notes | 13 | 1.000 | 0.923 | 0.960 |
| Electronics | 9 | 1.000 | 1.000 | 1.000 |
| LabEquipment | 15 | 1.000 | 1.000 | 1.000 |
| Other | 10 | 0.909 | 1.000 | 0.952 |

### Minimum confidence

Chosen on dev with the same rule as the text suggestion (`ThresholdSelection`): the smallest threshold
(0.30–0.95) at which the suggestions still shown are right at least 90% of the time → **0.60**
(`Ml:PhotoCategory:MinConfidence`, checked by the test against `appsettings.json`).

| Where | Photos that get a suggestion | Suggestions that are right |
|---|---|---|
| Dev | 92% | 90.9% |
| Test | 98% | 98.2% |

## What it gets wrong

All on dev (test has one mistake: a spiral notebook → Other):

- notes and textbooks are confused (an open exercise book → Textbook); a pile of books on a table → Notes;
- law books on a shelf → Other or LabEquipment (0.38 and 0.55, so not shown);
- lab things that look like electronics: a breadboard → Electronics (0.80), a dissection kit in a case →
  Electronics (0.89);
- wired earbuds → LabEquipment (0.95), a microwave oven → Electronics, an acoustic guitar → LabEquipment.

Notes vs Textbook and LabEquipment vs Electronics are close in a photo; the title suggestion and the seller
decide. The set is small (116 photos), so the numbers move by a few points with a few photos.

## Does it fit on Render?

Measured with the real Docker image, in a container limited like Render's free plan (`--memory 512m
--cpus 0.1`), with the search by meaning loaded too:

| | Before (main) | With the photo model |
|---|---|---|
| Image (`/app` layer) | 1.03 GB | 1.12 GB (+89 MB, `docker images`: 1.97 → 2.12 GB) |
| Memory after start and a few searches | ~250 MiB | ~250 MiB (the model loads on the first photo) |
| Memory after 290 photos | | **~395–400 MiB** (peak 413 MiB), stable |
| One photo, 0.1 CPU | | ~0.43 s (480 px), ~0.6 s (a 12 MP phone photo); 3.6 s for the first one after a start |

- ONNX Runtime keeps by default a second, repacked copy of the 8-bit weights: on Linux +150 MiB instead of
  +98 MiB (measured with ONNX Runtime 1.32 in a Linux container). `session.disable_prepacking` is set; it
  costs ~5 ms per photo. Without it the API went over 460 MiB.
- The same setting would save ~66 MiB on the search model, but makes a search 5 times slower (279 ms instead
  of 53 ms per text), so it is not used there.
- About 100 MiB stay free. If memory gets short on Render, `Ml:PhotoCategory:Enabled=false` turns the
  suggestion off (the form just does not show it).

## Running it

- `ml/scripts/download-photo-model.sh` (Git Bash) downloads the image part into `ml/models/photo-category/`
  (not in git), checked by SHA-256; the Dockerfile and the CI run it. `--with-text` also downloads the text
  part and the tokenizer (~255 MB), needed only for `--photo-prompts` and two ML tests.
- Without the file the API starts, and the endpoint answers 503 `PhotoCategory.Unavailable`; the form shows
  nothing.
- Settings `Ml:PhotoCategory`: `Enabled` (true), `ModelPath`, `Threads` (1), `MinConfidence` (0.6).
- After changing `ml/data/photo-prompts.json`: run `--photo-prompts` again (ML.Tests fails otherwise), then the
  evaluation, and choose the minimum confidence again if it changed.
