"""Validate a human-written listings CSV against the project schema.

Schema (same as ml/data/listings.csv):
    Title,Description,Category,Condition,Price,IsSpam,TemplateId

Rules:
    - Title: 3..100 chars (Listing.MaxTitleLength)
    - Description: 0..1000 chars (may be empty for ~12% of rows)
    - Category: one of Textbook, Notes, Electronics, LabEquipment, Other
    - Condition: one of New, Good, Worn
    - Price: integer > 0 (whole lei)
    - IsSpam: true/false (case-insensitive)
    - TemplateId: non-empty slug

Exit code 0 = clean, 1 = errors found.
Usage: python validate_listings.py <file.csv> [<file2.csv> ...]
"""
import csv
import sys
from pathlib import Path

CATEGORIES = {"Textbook", "Notes", "Electronics", "LabEquipment", "Other"}
CONDITIONS = {"New", "Good", "Worn"}
BOOLS = {"true", "false"}
HEADER = ["Title", "Description", "Category", "Condition", "Price", "IsSpam", "TemplateId"]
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


def validate_row(row: dict, line_no: int) -> list[str]:
    errs = []
    title = (row.get("Title") or "").strip()
    desc = row.get("Description") or ""
    cat = (row.get("Category") or "").strip()
    cond = (row.get("Condition") or "").strip()
    price_raw = (row.get("Price") or "").strip()
    is_spam = (row.get("IsSpam") or "").strip().lower()
    template = (row.get("TemplateId") or "").strip()

    if not (3 <= len(title) <= 100):
        errs.append(f"Title length {len(title)} not in [3,100]: {title!r}")
    if len(desc) > 1000:
        errs.append(f"Description length {len(desc)} > 1000")
    if cat not in CATEGORIES:
        errs.append(f"Category {cat!r} not in {sorted(CATEGORIES)}")
    if cond not in CONDITIONS:
        errs.append(f"Condition {cond!r} not in {sorted(CONDITIONS)}")
    try:
        price = int(price_raw)
        if price <= 0:
            errs.append(f"Price {price} not > 0")
    except ValueError:
        errs.append(f"Price {price_raw!r} is not an integer")
    if is_spam not in BOOLS:
        errs.append(f"IsSpam {is_spam!r} not in {{true,false}}")
    if not template:
        errs.append("TemplateId is empty")
    return [f"L{line_no}: {e}" for e in errs]


def validate_file(path: Path) -> int:
    with path.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f)
        if reader.fieldnames != HEADER:
            print(f"{path}: BAD HEADER")
            print(f"  expected: {HEADER}")
            print(f"  got:      {reader.fieldnames}")
            return 1
        errs: list[str] = []
        count = 0
        for i, row in enumerate(reader, start=2):
            count += 1
            errs.extend(validate_row(row, i))
        if errs:
            print(f"{path}: {len(errs)} error(s) over {count} rows")
            for e in errs[:50]:
                print(f"  {e}")
            if len(errs) > 50:
                print(f"  ... and {len(errs) - 50} more")
            return 1
        print(f"{path}: OK ({count} rows)")
        return 0


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    rc = 0
    for arg in sys.argv[1:]:
        rc |= validate_file(safe_csv_path(arg))
    return rc


if __name__ == "__main__":
    sys.exit(main())
