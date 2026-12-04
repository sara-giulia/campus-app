# ML în CampusMarket — index

Pagina adună într-un singur loc modelele ML din proiect, cifrele lor și limitele lor.
Detaliile (alegerea modelului, analiza erorilor, cuvintele importante) sunt în
fișele fiecărui model din `docs/ml/`. Toate cifrele de mai jos sunt copiate din
`ml/models/*.json` (metricile pe test, scrise de programul de antrenare) și din
`docs/ml/*.md` / `README.md` (baseline-uri și setul extern). Unde o valoare nu
există în repo, scrie „lipsește”.

## Modelele

Toate patru sunt antrenate cu ML.NET pe `ml/data/listings.csv` (date sintetice,
generate, dataset v2: 5000 de rânduri, 10% spam, seed 2026) și sunt salvate ca
`.zip` în `ml/models/`, lângă un fișier `.json` cu metadatele și metricile pe test.

- **Preț** (`price-regression.zip`) — sugerează un preț în lei din titlu,
  descriere, categorie și stare. LightGbm pe `log1p(Price)` cu trăsăturile Text (marcă, stocare, procesor, nou/sigilat, din `PriceTextFeatures`), ales din 12
  candidați (2 seturi de trăsături × 3 algoritmi × 2 ținte) după MAE pe validare. Câștigul față de setul Current este mic pe test. Doar pe anunțuri care nu sunt spam. Este doar o
  sugestie, vânzătorul alege prețul. Fișa: [docs/ml/price.md](docs/ml/price.md).
- **Categorie** (`category-classification.zip`) — sugerează una din cele cinci
  categorii (`Electronics`, `LabEquipment`, `Notes`, `Other`, `Textbook`) din
  titlu și descriere, cu o încredere. SDCA maximum entropy. Sub încrederea minimă
  0.60 (aleasă pe validare) API-ul nu dă nicio sugestie. Fișa:
  [docs/ml/category.md](docs/ml/category.md).
- **Spam** (`spam-detection.zip`) — dă probabilitatea ca un anunț să fie spam din
  titlu, descriere și preț. SDCA logistic regression, prag 0.35 (ales pe
  validare). Un anunț peste prag rămâne publicat, dar primește un raport automat
  pentru Admin. În API, peste model mai sunt și reguli fixe (`SpamRules.cs`).
  Fișa: [docs/ml/spam.md](docs/ml/spam.md).
- **Spam în mesaje** (`message-spam.zip`) — dă probabilitatea ca un mesaj din chat
  să fie spam sau țeapă, doar din text. SDCA logistic regression, antrenat pe
  `ml/data/messages.csv` (5000 de mesaje generate, 15% spam, 76 de tipuri). Două
  praguri alese prin validare încrucișată pe tipuri de mesaje: 0.60 avertisment,
  0.95 blocat. Peste model, reguli fixe pentru chat (`MessageSpamRules.cs`).
  Fișa: [docs/ml/message-spam.md](docs/ml/message-spam.md).
- **Anunțuri similare** (`similar-listings.zip`) — transformă titlul și
  descrierea în vectori de text și întoarce cele 5 anunțuri active cele mai
  apropiate (similaritate cosinus). Nu prezice o etichetă; varianta „titlu și
  descriere” a fost aleasă pe validare. Fișa:
  [docs/ml/similar.md](docs/ml/similar.md).

- **Căutare după sens** (EmbeddingGemma-300m, ONNX, **preantrenat**, nu e
  antrenat de noi) — transformă titlul și descrierea fiecărui anunț și textul
  căutat în vectori de 768 de numere, salvați în PostgreSQL cu pgvector;
  `GET /listings?search=` dă întâi anunțurile cu cuvintele în titlu, apoi pe cele
  apropiate ca sens (similaritate ≥ 0.36, cel mult 0.15 sub cel mai bun, maxim 10).
  Rulat local cu ONNX Runtime și `Microsoft.ML.Tokenizers`. Ales dintre cinci
  modele multilingve (cel mai bun la Hit@3 și cel mai mic consum de memorie, ~190 MB).
  Pe căutări scrise cu alte cuvinte decât titlurile: Hit@3 0.70 pe seed-ul demo și
  0.73 pe 966 de anunțuri din `listings.csv`, față de 0.04 cu căutarea veche pe
  cuvinte. Nu e în git (~200 MB): `ml/scripts/download-search-model.sh`. Fișa:
  [docs/ml/semantic-search.md](docs/ml/semantic-search.md).

- **Categoria după poză** (CLIP ViT-B/32, doar partea de imagine, ONNX 8 biți,
  **preantrenat**, zero-shot) — prima poză aleasă în formular e comparată cu 122 de
  texte scurte despre ce se vinde în fiecare categorie (vectorii lor, făcuți o dată,
  sunt în `ml/models/photo-category-prompts.json`). Ales dintre șapte variante CLIP și
  SigLIP (aceeași acuratețe, cel mai rapid, ~100 MB memorie). Pe 116 poze cu licență
  liberă de pe Wikimedia Commons: 0.98 pe test și 0.85 pe dev, față de 0.27 / 0.25 cu
  categoria cea mai frecventă; prag de încredere 0.60 ales pe dev. Pe Render (512 MB,
  0.1 CPU) API-ul rămâne la ~400 MiB. Nu e în git (89 MB):
  `ml/scripts/download-photo-model.sh`. Fișa: [docs/ml/photo-category.md](docs/ml/photo-category.md).

- **Ilustrație AI din anunț** (FLUX.1 [schnell] pe Cloudflare Workers AI, **API extern**,
  nimic antrenat) — un anunț publicat fără poze primește o ilustrație desenată după un
  prompt în engleză: subiectul îl scrie un LLM mic de pe același cont, iar dacă pică,
  o listă de cuvinte din `Domain/Photos/IllustrationPrompt.cs` („Vând pisică” → „a cat”).
  Ales față de Pollinations și Hugging Face (limită gratuită pe zi, fără card, licență
  Apache-2.0, fără watermark). Orice eroare sau limita zilnică → imaginea SVG. Fișa:
  [docs/ml/ai-illustration.md](docs/ml/ai-illustration.md).

Alte modele în repo: nu există; `ml/models/` conține cele cinci `.zip` și
`photo-category-prompts.json`, iar `ml/models/semantic-search/` și
`ml/models/photo-category/` (ignorate de git) modelele descărcate.

## Metrici

Test = partea de test (15%, grupată după `TemplateId`). Numărul de rânduri
diferă pe model, după `dataset.rowCountTest` din `ml/models/*.json`: preț,
categorie și similare au fost antrenate pe setul dinainte de cele 12 tipare noi
de spam (711 rânduri de test, din care folosesc doar cele 693 non-spam); spam a
fost reantrenat pe setul nou (780 de rânduri de test, 87 spam). Extern =
`ml/data/external.csv` (122 de rânduri, 102 non-spam, 20 spam), nefolosit
niciodată la antrenare sau la alegerea pragurilor.

| Model | Metrică | Test (model) | Test (baseline) | Extern (model) | Extern (baseline) | Baseline-ul de bătut |
|---|---|---|---|---|---|---|
| Preț | R² | 0.480 | 0.274 | 0.312 | 0.232 | media prețului pe `Category × Condition` din train |
| Preț | MAE (lei) | 267.44 | 345.44 | 159.74 | 200.77 | idem |
| Preț | RMSE (lei) | 589.85 | 697.05 | lipsește | lipsește | idem |
| Preț | MAPE | 76.4% | 176.5% | 68.7% | 132.7% | idem |
| Categorie | Micro accuracy | 0.853 | 0.281 / 0.519 | 0.618 | 0.196 / lipsește | cea mai frecventă clasă / regulă cu cuvinte cheie |
| Categorie | Macro accuracy | 0.856 | 0.200 / 0.484 | 0.616 | 0.200 / lipsește | idem |
| Categorie | Macro-F1 | 0.864 | lipsește | lipsește | lipsește | — |
| Spam (prag 0.35) | Precision | 1.000 | 0.890 | 0.680 (la 0.50) | 0.765 | regulă: telefon, link, whatsapp/telegram, `!!!`, preț ≤ 5 lei |
| Spam (prag 0.35) | Recall | 0.747 | 0.839 | 0.850 (la 0.50) | 0.650 | idem |
| Spam (prag 0.35) | F1 | 0.855 | 0.864 | 0.756 (la 0.50) | 0.703 | idem |
| Spam | PR-AUC | 0.975 | — | lipsește | — | — |
| Similare | Precision@5 | 0.668 | 0.202 | lipsește | lipsește | 5 anunțuri alese la întâmplare |

Note:

- Spam pe extern: programul de antrenare afișează precision, recall și F1 doar la
  pragul 0.50 (coloana „Extern (model)”). La pragul API-ului, 0.35, pe extern sunt
  **10 anunțuri bune semnalate** și 3 spam ratate (`docs/ml/spam.md`). Pe test, la
  0.50: precision 1.000, recall 0.701, F1 0.824.
- Baseline-ul de preț pe test apare cu valori puțin diferite în documente:
  `README.md` și tabelul extern din `docs/ml/price.md` dau MAE 345.44 / MAPE
  176.5%, iar tabelul „Final metrics” din `docs/ml/price.md` dau MAE 346.41 /
  RMSE 695.09 / MAPE 179.6%. Mai sus sunt valorile din `README.md`.
- Macro accuracy la categorie: `category-classification.json` dă 0.856, tabelul
  „Baselines” din `README.md` dă 0.858. Mai sus este valoarea din `.json`.
- Modelul de anunțuri similare nu este evaluat pe setul extern
  (`ExternalEvaluation.cs` încarcă doar modelele de preț, categorie și spam).

## Împărțirea datelor

- **70 / 15 / 15** train / validare / test, în `DatasetSplit.cs` (`ml/CampusMarket.ML.Pipelines`), comun pentru
  antrenare și pentru testele de calitate: o primă tăietură scoate 30%, a doua
  împarte acel 30% în două. Seed 2026 (a doua tăietură folosește 2027).
- **Grupat după `TemplateId`** (`samplingKeyColumnName`): toate rândurile unui tip
  de produs ajung într-o singură parte, deci testul conține doar tipuri de produs
  pe care modelul nu le-a văzut.
- **Spam grupat după tipar:** spamul „zgomotos” are `TemplateId = spam-00` …
  `spam-11`, câte unul pentru fiecare din cele 12 texte de descriere din
  `Spam.cs`, deci un tipar întreg ajunge într-o singură parte. Spamul deghizat
  (o treime) primește `TemplateId`-ul produsului imitat, nu al tiparului.
- Validarea servește doar la alegere (modelul de preț, pragul de spam, încrederea
  minimă la categorie, varianta la similare); testul se măsoară o singură dată.
  Pentru preț, câștigătorul este reantrenat pe train + validare și mai are și o
  validare încrucișată grupată în 5 fold-uri.

## Antrenare și evaluare

Din rădăcina repo-ului:

```
dotnet run --project ml/CampusMarket.ML.DatasetGenerator
dotnet run --project ml/CampusMarket.ML.Training
dotnet test tests/CampusMarket.ML.Tests
```

1. Generatorul rescrie `ml/data/listings.csv` și `ml/data/messages.csv` (aceiași
   octeți la fiecare rulare; mesajele au propriul `Random`, deci anunțurile nu se schimbă).
2. Antrenarea scrie cele cinci `.zip` și `.json` în `ml/models/` și afișează
   metricile, baseline-urile, tabelele de praguri, evaluarea pe `external.csv` și
   analiza erorilor. Modelul de spam al mesajelor e antrenat la final, pe propriul
   `MLContext`, deci nu schimbă celelalte patru; doar el:
   `dotnet run --project ml/CampusMarket.ML.Training -- --messages`.
3. Testele de calitate pică dacă modelele salvate scad sub pragurile din fișe.

În CI (`.github/workflows/ml.yml`) se rulează și `python3 ml/scripts/check_metrics.py`,
care compară `ml/models/*.json` noi cu cele de referință și pică dacă R², accuracy
sau F1 scad cu mai mult de 0.02 sau dacă MAE crește cu mai mult de 5%.

## Versiuni de model (categorie și spam)

Modelele de categorie și de spam au versiuni, păstrate în baza de date, ca un Admin
să poată trece la altă versiune sau să revină la una mai veche fără deploy. Detalii,
endpoint-uri și coduri de eroare: secțiunea „Model versions” din [README.md](README.md#model-versions).

- **v0 la pornire.** La pornirea API-ului (după migrări, înainte de primele cereri),
  fișierele livrate cu el (`category-classification.zip`, `spam-detection.zip`) devin
  **v0**, `BuiltIn` și activă, identificată prin SHA-256. Un deploy cu alt fișier adaugă
  o nouă versiune `BuiltIn`, activată doar dacă cea activă era tot `BuiltIn`; o versiune
  aleasă de un Admin rămâne. Aceleași fișiere la o nouă pornire nu adaugă nimic.
- **În baza de date.** `ModelVersions`: o versiune pe rând (număr unic pe model, stare
  `BuiltIn` / `Accepted` / `Rejected`, algoritm, praguri, metrici JSON, motivele porții
  de calitate, numărul de rânduri, SHA-256 al datelor și al modelului, ultima activare);
  cel mult o versiune activă pe model (index unic parțial). `.zip`-ul unei versiuni
  `Accepted` e în `ModelArtifacts`; o versiune `Rejected` nu are fișier. Migrarea
  `AddModelVersions` adaugă și `RetrainingRuns` (cel mult o rulare `Queued` sau
  `Running`) și `TrainingExamples.Price`, pentru reantrenare.
- **Activare și revenire manuale.** Doar un Admin activează o versiune; revenirea e
  același apel pe o versiune mai veche. Schimbarea se face într-o tranzacție, cu o
  intrare în jurnalul de audit (`ModelVersionActivated`, „v1 -> v2”). O versiune
  `Rejected` sau una `BuiltIn` al cărei fișier nu mai e livrat nu poate fi activată.
- **Reîncărcare la cald, fără repornire.** După commit modelul e încărcat, verificat cu
  o predicție și schimbat în memorie; cererile în curs se termină pe modelul vechi.
  Dacă nu se poate încărca, versiunea anterioară redevine activă în baza de date (a doua
  intrare de audit), API-ul păstrează modelul vechi și Admin-ul primește 500.
- **Pragurile vin din versiunea activă.** O versiune antrenată are pragurile alese pe
  validarea ei (`minConfidence` la categorie, `threshold` la spam), care înlocuiesc
  `Ml:Category:MinConfidence` (0.60) și `Ml:Spam:Threshold` (0.35) cât timp e activă.
  Versiunile `BuiltIn` nu au praguri proprii, deci se folosesc cele din `appsettings.json`.
- **Endpoint-uri (doar Admin):** `GET /api/v1/admin/ml/models/{model}/versions`
  (`Category` sau `Spam`): 200 cu istoricul, cea mai nouă versiune prima, versiunea
  activă și cea încărcată; 401, 403, 404 `ModelVersion.UnknownModel`.
  `POST /api/v1/admin/ml/models/{model}/versions/{versionId}/activate`: 204; 404
  `ModelVersion.NotFound`, 400 `ModelVersion.Rejected` / `ModelVersion.Unavailable`,
  409 `ModelVersion.AlreadyActive`, 500 dacă modelul nu se poate încărca; 401, 403.
- Versiunile noi `Accepted` și `Rejected` vin din reantrenare, secțiunea următoare.

## Reantrenare (categorie și spam)

Un Admin reantrenează modelele de categorie și de spam pe setul de date plus deciziile
moderatorilor și ale vânzătorilor (`TrainingExamples`). Rularea produce **versiuni noi**,
nu schimbă modelul folosit de API. Detalii, setări, endpoint-uri și coduri: secțiunea
„Model retraining” din [README.md](README.md#model-retraining).

- **Ce și din ce.** Exact codul programului de antrenare (`ml/CampusMarket.ML.Pipelines`:
  aceeași împărțire, aceleași pipeline-uri, aceeași alegere a pragurilor), pe
  `listings.csv` împărțit ca de obicei, plus exemplele modelului adăugate **doar în
  partea de antrenare**, de `FeedbackWeight` ori (5). 20% din exemple
  (`FeedbackHoldoutPercent`, după un hash stabil al id-ului anunțului) nu intră în
  antrenare și sunt doar măsurate. Exemplele de spam au eticheta deciziei Admin-ului
  (`spam` / `not spam`), cele de categorie categoria aleasă de vânzător.
- **Minime și modele sărite.** Un model e antrenat doar cu cel puțin 20 de exemple noi
  (`MinNewExamples`) de la ultima lui reantrenare; spam-ul mai cere 5 din fiecare
  etichetă (`MinSpamPerLabel`), categoria 10 în total (`MinCategoryExamples`). Un model
  care nu le are e **sărit** (motivul rămâne pe rulare, nicio versiune). Dacă niciunul nu
  le are, pornirea răspunde 400 `Retraining.NotEnoughExamples`.
- **Verificarea datelor.** Înainte de orice antrenare: categoria are nevoie de cel puțin
  2 categorii în partea de antrenare și de un anunț care nu e spam în validare; spam-ul
  de cel puțin un rând `spam` și unul `not spam` în ambele. Altfel modelul e sărit cu
  motivul (o antrenare pe o singură categorie nu se termină niciodată); dacă nu rămâne
  niciun model, rularea e `Failed`.
- **Poarta de calitate.** Versiunea activă și candidatul sunt măsurate în aceeași rulare,
  cu același cod, fiecare la pragul lui, pe validarea din `listings.csv` (V) și pe
  `external.csv` (E). Candidatul e `Accepted` doar dacă trec toate regulile, altfel
  `Rejected`, cu câte un motiv pe regulă:
  - categorie: acuratețea pe V cel mult 0.005 sub cea activă și cel puțin 0.80; macro-F1
    pe V cel mult 0.01 sub; sugestiile afișate corecte în cel puțin 90% din cazuri pe V;
    acuratețea pe E cel mult 0.01 sub;
  - spam: AUC pe V cel mult 0.005 sub și cel puțin 0.95; F1 la prag pe V cel mult 0.01
    sub și cel puțin 0.84; pe E nu mai multe anunțuri bune marcate, cel mult un spam
    ratat în plus, F1 cel mult 0.02 sub.

  Toleranțele sunt setări (`Ml:Retraining:Gate`). Holdout-ul de exemple și partea de
  test sunt măsurate și păstrate în metricile versiunii, dar nu decid.
- **Nu se activează nimic automat.** O versiune `Accepted` (cu `.zip`-ul ei) sau
  `Rejected` (cu motivele) e salvată; Admin-ul o activează din pagina `/admin/models`
  („Modele ML”), unde vede rularea în curs, rulările recente, versiunile cu metricile și
  motivele porții și butonul „Activează” (și pentru revenire).
- **Unde rulează.** `InProcess` (local și în teste): un serviciu din API, pe un fir cu
  prioritate mică, cu datele din `ml-data/`. `GitHubActions` (producție): API-ul pornește
  workflow-ul `.github/workflows/retrain.yml`, care rulează
  `ml/CampusMarket.ML.Retrainer` pe baza de date de producție, cu același cod
  (Render-ul gratuit nu are destulă memorie și CPU pentru antrenare). Trebuie
  `Ml__Retraining__GitHub__Token` pe Render și secretul `NEON_DATABASE_URL` (cu drept
  de scriere) în repository.
- **O singură rulare deschisă**, iar un watchdog marchează `Failed` o rulare rămasă
  `Queued` peste 15 minute sau, cu GitHub Actions, `Running` peste 90 de minute.
- Toate acțiunile intră în jurnalul de audit: `ModelRetrainingStarted` (Admin-ul),
  `ModelVersionAccepted` / `ModelVersionRejected` (sistemul).

## Limite

- **Toate:** sunt antrenate pe date generate dintr-un catalog scris de mână
  (~300 de tipuri de produs), doar în română. Pe setul extern, categoria și spamul scad
  mult față de test, iar la preț R² scade (MAE e mai mic, MAPE puțin mai mare). Sunt
  sugestii sau semnale pentru un om, nu decizii automate.
- **Preț:** pe extern R² (0.239) e aproape de baseline (0.232); subestimează
  produsele scumpe din coada Electronics (MAE pe Electronics pe test: 718.14 lei).
  Un produs departe de catalog poate primi un preț foarte greșit.
- **Categorie:** citește aproape numai titlul. Pe extern greșește la materiale de
  pregătire pentru examene („grile”, „materie”, „sinteze”, cuvinte care nu apar în
  date) și trimite spre `Textbook` orice titlu cu cratimă („X - Y”). Chiar peste
  0.60, cam 1 sugestie din 10 e greșită pe test și 1 din 5 pe extern.
- **Spam:** pe extern, la pragul 0.35, semnalează **10 din cele 102 anunțuri bune**
  (bocanci și un stetoscop la 0.91) și ratează 3 spam. Cele mai puternice 10 cuvinte
  spre spam sunt generice („pe”, „in”, „e”, „pret”, „lei”, „raspund”, „doar”), deci
  modelul învață și stilul datelor generate, nu doar semnalele de contact.
- **Anunțuri similare:** compară cuvinte, nu sens; ignoră prețul și starea; cam o
  sugestie din trei e din altă categorie; calculează vectorii pentru toate anunțurile
  active la fiecare cerere. Nu are evaluare pe setul extern.
- **Căutare după sens:** „calculator portabil” găsește calculatorul științific, nu
  laptopurile (în română „calculator” înseamnă ambele; „computer portabil” le
  găsește); câteva obiecte de casă rămân sub prag („veioză”, „vase de gătit”); o
  căutare pentru ceva ce nu se vinde poate arăta 2–4 anunțuri apropiate, marcate
  „Găsit după sens”. Pragurile au fost alese pe aceleași două seturi pe care e
  raportat (nu există un al treilea set), deci cifrele sunt puțin optimiste.

## De ce spam avea 1.0 pe test și ce s-a schimbat

- **Înainte, testul nu avea un tipar cu adevărat nou.** Tot spamul era ales din doar
  12 texte de descriere (`spam-00` … `spam-11`). Spamul zgomotos era grupat după
  tipar, dar spamul deghizat era grupat după produsul imitat, așa că aceleași texte
  ajungeau și în train, și în test. Pe test erau 18 rânduri spam, toate prinse
  (TP 18, FP 0, FN 0), iar validarea era saturată (orice prag între 0.15 și 0.65 dădea
  F1 1.000). 1.0 arăta doar că modelul recunoaște textele pe care le văzuse deja.
- **Acum:** `Spam.cs` are **12 tipare noi** (`spam-12` … `spam-23`: giveaway fals,
  giveaway cu taxă, dublare crypto, semnale forex, telefon ascuns, cont pe altă
  aplicație, preț prea bun, link scurt, ofertă și job în română amestecată cu engleză,
  recrutare falsă, schemă piramidală), folosite de cam jumătate din rândurile de spam.
  Fiecare rând de spam, zgomotos sau deghizat, are tiparul ca `TemplateId`, iar
  `DatasetSplit` amestecă cele 24 de tipare și le taie 70 / 15 / 15 după număr, deci
  validarea și testul au doar tipare întregi pe care modelul nu le-a văzut. Rândurile
  non-spam au rămas identice.
- **Cifrele cinstite:** pe test (780 de rânduri, 87 spam), la pragul 0.35: precision
  1.000, recall 0.747, F1 0.855 (FP 0, FN 22); AUC 0.996. Pragul 0.35 e mijlocul
  pragurilor 0.25 … 0.50, care au toate cel mai bun F1 pe validare (0.959). Pe extern
  recall-ul a urcat de la 0.500 la 0.850 (la 0.50), dar anunțurile bune semnalate au
  crescut de la 1 la 10 (la pragul API-ului).
- **Concluzie:** spamul nou e prins mai bine, dar modelul semnalează prea multe
  anunțuri bune pe text real și se bazează pe cuvinte generice. Pentru a-l folosi pe
  trafic real trebuie adăugate anunțuri reale (bune și raportate) și ales din nou
  pragul pe ele. Până atunci, regulile din `SpamRules.cs` rămân lângă model în API.
