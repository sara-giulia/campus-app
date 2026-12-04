# AI illustration for listings without photos — model card

A listing published without any photo gets an AI illustration made from its title and description, saved
as a generated photo with the label "Ilustrație generată AI". Nothing is trained: an external image API
draws the picture, and the English prompt comes from a small LLM or, when it fails, from a word list.
How it works in the app: README, *Generated images for listings without photos*.

## What runs

| Part | What | License / terms |
|---|---|---|
| Image | FLUX.1 [schnell] (`@cf/black-forest-labs/flux-1-schnell`) on Cloudflare Workers AI, 4 steps, JPEG in base64 | model Apache-2.0, so the pictures can be used freely, also commercially |
| Prompt subject | Llama 3.1 8B Instruct (`@cf/meta/llama-3.1-8b-instruct`) on the same account, at most 30 tokens | Llama 3.1 Community License (use through the API) |
| Fallback subject | word list in `Domain/Photos/IllustrationPrompt.cs` (about 120 things, colours, kinds, subjects of books) | our code |
| Fallback picture | `SvgImageGenerator` (the category's icon and the title) | our code |

The prompt is always `simple flat cartoon illustration of <subject>, plain light background, soft colors,
centered, no text, no letters, no logos, no watermark`. A flat cartoon was chosen over a "realistic photo":
it cannot be taken for a photo of the real item, and the label says it is AI.

**What is sent out.** Only to Cloudflare, only for a listing that is Active, has no photo and was not
flagged as spam: the title and the first 300 characters of the description, after emails, links, phone
numbers and @handles are removed (`IllustrationPrompt.RemovePersonalData`), and then the English prompt.
No member data (name, email, id) is sent.

## How the API was chosen

Requirements from the plan: free on Render (no GPU there), no card, a key only in the environment, pictures
we may show, and a fallback when it fails. Three options were looked at on 2026-11-29.

| | Cloudflare Workers AI (chosen) | Pollinations (anonymous) | Hugging Face Inference Providers |
|---|---|---|---|
| Free limit | 10,000 neurons per day, reset at 00:00 UTC; one 1024×1024 FLUX schnell picture at 4 steps ≈ 58 neurons (4 tiles × 4.8 + 4 steps × 9.6) → about 170 pictures a day | one picture every 45 s per IP on the "Classic" API; the new API needs a key and a GitHub sign-in | $0.10 of credits a month for a free account, no pay-as-you-go |
| Card needed | no (free plan) | no | no |
| Key | Account ID + API token, in env | none (or a key for the new API) | HF token |
| Model | FLUX.1 [schnell], fixed by us | the service picks (it answered with `sana`, not FLUX) | depends on the provider; FLUX.1 schnell was not clearly listed for the free route |
| Picture license | Apache-2.0 model, the output is ours | not stated for the anonymous tier; a `pollinations.ai` watermark on every picture even with `nologo=true` | depends on the model |
| Also has an LLM for the prompt | yes, same token | yes | yes, from the same small credit |
| Measured on our 10 demo listings | see below (needs the account's keys) | 9 of 10 answered, 1 × 503 "The Classic API is at its limit right now"; 2.4–3.2 s, median 2.7 s; 7 of 9 recognisable | not measured: $0.10 is a few dozen pictures a month at most |

Sources: [Workers AI pricing](https://developers.cloudflare.com/workers-ai/platform/pricing/),
[Pollinations API docs](https://github.com/pollinations/pollinations/blob/master/APIDOCS.md) and
[the Classic API rate-limit issue](https://github.com/pollinations/pollinations/issues/17776),
[Hugging Face Inference Providers pricing](https://huggingface.co/docs/inference-providers/pricing).

**Why Cloudflare.** It is the only one of the three with a daily free allowance large enough for the demo
(the seed has about 50 Active listings, all published without photos) and a license that clearly allows
showing the pictures; the model is fixed, so the pictures do not change style from one day to the next;
and the same token gives the LLM for the prompt, so Render needs two variables, not four. Pollinations
was rejected because of the watermark, the 45 s gap (the start-up pass of 50 listings would take 40
minutes), the 503 seen in the test and a model that changes without notice. Hugging Face was rejected
because its free credit is too small for even one day of the demo.

### Measurements

The 10 demo listings (the prompts are what the word list makes for them, so the test does not depend on the
LLM): *Manual Chimie generala*, *Notite curs analiza matematica anul I*, *Laptop Lenovo ThinkPad T470 i5*,
*Casti wireless aproape noi*, *Tastatura mecanica Keychron K2*, *Calculator stiintific Casio FX-991*,
*Multimetru digital Uni-T*, *Bicicleta MTB rosie pentru campus*, *Scaun ergonomic pentru invatat*, and
the example of the task *Vând pisică*.

**Pollinations, anonymous** (`image.pollinations.ai`, 512×512, one request every 50 s, run on 2026-11-29):

| Listing | Subject | Status | Time | Recognisable |
|---|---|---|---|---|
| Manual Chimie generala | a chemistry textbook | 200 | 2.42 s | no (blue circles) |
| Notite curs analiza | handwritten math notes | 200 | 2.94 s | no (a circle with scribbles) |
| Laptop Lenovo | a laptop | 200 | 3.23 s | yes |
| Casti wireless | wireless headphones | 200 | 3.13 s | yes (on a person's head) |
| Tastatura mecanica | a mechanical keyboard | 200 | 2.52 s | yes |
| Calculator stiintific | a scientific calculator | 200 | 2.72 s | yes (fake digits on the screen) |
| Multimetru digital | a digital multimeter | 200 | 2.82 s | yes (fake text on the screen) |
| Bicicleta MTB rosie | a red mountain bike | 503 | 4.77 s | — |
| Scaun ergonomic | an ergonomic chair | 200 | 2.57 s | yes |
| Vând pisică | a cat | 200 | 1.95 s | yes |

Every picture had the `pollinations.ai` watermark in the corner.

**Cloudflare FLUX.1 [schnell]:** run `ml/scripts/measure-image-api.sh <folder>` with
`CLOUDFLARE_ACCOUNT_ID` and `CLOUDFLARE_API_TOKEN` of the team's account (it costs about 580 of the 10,000
free neurons) and fill in this table with the times and a look at each picture.

| Listing | Status | Time | Recognisable |
|---|---|---|---|
| (to be filled with the team's keys) | | | |

## The prompt without an LLM

`IllustrationPrompt.Simple` keeps only the words it knows: a noun (with its Romanian forms, with or without
diacritics), at most one colour, one kind and, for a book or notes, a subject; a second thing only after
"și", "plus" or "cu"; a few two-word things ("camera web", "suport telefon", "incarcator laptop"). With no
known word in the title it looks in the description, then uses the category ("a stack of textbooks", "an
electronic gadget", ...). On the demo listings every title now gives a sensible subject (the first run sent
*Set de oale* and *Umbrela de ploaie* to the category picture, so "oale" and "umbrela" were added).
Examples, also in the unit tests:

| Title | Subject |
|---|---|
| Vând pisică | a cat |
| vand pisicuta persana, sunati la 0722 123 456 | a cat |
| Bicicleta MTB rosie pentru campus | a red mountain bike |
| Manual Chimie generala | a chemistry textbook |
| Notite curs retele de calculatoare | handwritten computer networks notes |
| Calculator stiintific Casio FX-991 | a scientific calculator |
| Compas si rigla tehnica profesionala | a drawing compass and a ruler |
| Cablu HDMI 2 metri | an HDMI cable |
| Hanorac negru mărimea M, scrieți pe ana.pop@gmail.com | a black hoodie |
| Vând canapea extensibilă | a sofa |

The LLM's answer is used only when it is one line of English letters (no digits, no diacritics), at most 80
characters and 10 words, and not a refusal ("sorry", "cannot", "I ..."); everything else falls back to the
word list, so a strange answer never reaches the image model.

## What it gets wrong

- In the Pollinations test, a book and notes came out as abstract shapes; FLUX is better at objects, but a
  textbook stays a generic book: the picture shows the kind of thing, not the item.
- Image models still draw fake writing on screens (calculator, multimeter) even with "no text" in the prompt.
- The word list is small: a thing it does not know gets the category's picture, and "calculator" is always
  the pocket kind (in Romanian it can also mean a computer).
- The daily limit counts calls in memory and starts again from the database after a restart; after a
  restart, an illustration that was replaced by a real photo earlier that day is not counted again.

## Running it

- Locally the default is `Svg`. For Cloudflare: `ImageGeneration__Provider=Cloudflare`,
  `ImageGeneration__Cloudflare__AccountId`, `ImageGeneration__Cloudflare__ApiToken` in the environment.
- The tests never call a real API: the unit tests use fakes, the integration tests replace the HTTP handler
  of the Cloudflare clients.
