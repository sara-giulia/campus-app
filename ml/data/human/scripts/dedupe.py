"""Find duplicate and near-duplicate rows across one or more human-written
CSV files (listings or messages).

- Exact duplicates: full normalized text match (lower, strip, collapse
  whitespace, diacritics removed).
- Near duplicates: Jaccard similarity on 3-shingles of tokens >= 0.80.

The script picks the text column automatically:
  - listings schema: Title + "\n" + Description
  - messages schema: Text

Reports pairs across different files too, so overlapping work between
contributors is caught.

Usage: python dedupe.py <file.csv> [<file2.csv> ...]
"""
import csv
import re
import sys
import unicodedata
from collections import defaultdict
from pathlib import Path

JACCARD_THRESHOLD = 0.80
SHINGLE_SIZE = 3
LISTINGS_HEADER = ["Title", "Description", "Category", "Condition", "Price", "IsSpam", "TemplateId"]
MESSAGES_HEADER = ["Text", "IsSpam", "Note"]
DATA_ROOT = Path(__file__).resolve().parent.parent


def safe_csv_path(arg: str) -> Path:
    """Resolve a user-supplied CSV path and reject traversal outside DATA_ROOT."""
    candidate = Path(arg)
    path = (candidate if candidate.is_absolute() else DATA_ROOT / candidate).resolve()
    if path.suffix.lower() != ".csv":
        raise SystemExit(f"{arg}: only .csv files are accepted")
    try:
        path.relative_to(DATA_ROOT)
    except ValueError as exc:
        raise SystemExit(f"{arg}: path must be inside {DATA_ROOT}") from exc
    if not path.is_file():
        raise SystemExit(f"{arg}: not a regular file")
    return path


def normalize(s: str) -> str:
    s = unicodedata.normalize("NFKD", s)
    s = "".join(c for c in s if not unicodedata.combining(c))
    s = s.lower()
    s = re.sub(r"\s+", " ", s).strip()
    return s


def tokens(s: str) -> list[str]:
    return re.findall(r"\w+", s)


def shingles(toks: list[str], k: int = SHINGLE_SIZE) -> set[tuple[str, ...]]:
    if len(toks) < k:
        return {tuple(toks)} if toks else set()
    return {tuple(toks[i : i + k]) for i in range(len(toks) - k + 1)}


def jaccard(a: set, b: set) -> float:
    if not a and not b:
        return 1.0
    return len(a & b) / len(a | b)


def extract_text(row: dict, header: list[str]) -> str:
    if header == LISTINGS_HEADER:
        return (row.get("Title") or "") + "\n" + (row.get("Description") or "")
    if header == MESSAGES_HEADER:
        return row.get("Text") or ""
    return " ".join((row.get(h) or "") for h in header)


def load(path: Path) -> tuple[list[str], list[tuple[int, str]]]:
    with path.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f)
        header = reader.fieldnames or []
        rows = [
            (i, normalize(extract_text(row, header)))
            for i, row in enumerate(reader, start=2)
        ]
    return header, rows


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    corpus: list[tuple[str, int, str, set]] = []
    for arg in sys.argv[1:]:
        path = safe_csv_path(arg)
        _, rows = load(path)
        for line, text in rows:
            corpus.append((str(path), line, text, shingles(tokens(text))))

    # exact dupes
    by_text: dict[str, list[tuple[str, int]]] = defaultdict(list)
    for src, line, text, _ in corpus:
        by_text[text].append((src, line))
    exact = [v for v in by_text.values() if len(v) > 1]

    # near dupes (quadratic; fine up to ~20k rows)
    near: list[tuple[tuple, tuple, float]] = []
    n = len(corpus)
    for i in range(n):
        si = corpus[i][3]
        if not si:
            continue
        for j in range(i + 1, n):
            sj = corpus[j][3]
            if not sj:
                continue
            if corpus[i][2] == corpus[j][2]:
                continue  # already in exact
            score = jaccard(si, sj)
            if score >= JACCARD_THRESHOLD:
                near.append(
                    ((corpus[i][0], corpus[i][1]), (corpus[j][0], corpus[j][1]), score)
                )

    print(f"Rows scanned: {n}")
    print(f"Exact duplicate groups: {len(exact)}")
    for group in exact[:20]:
        locs = ", ".join(f"{s}:L{l}" for s, l in group)
        print(f"  {locs}")
    if len(exact) > 20:
        print(f"  ... and {len(exact) - 20} more groups")

    print(f"Near-duplicate pairs (Jaccard >= {JACCARD_THRESHOLD}): {len(near)}")
    for a, b, score in near[:20]:
        print(f"  {a[0]}:L{a[1]}  ~  {b[0]}:L{b[1]}  ({score:.2f})")
    if len(near) > 20:
        print(f"  ... and {len(near) - 20} more pairs")

    return 1 if exact or near else 0


if __name__ == "__main__":
    sys.exit(main())
